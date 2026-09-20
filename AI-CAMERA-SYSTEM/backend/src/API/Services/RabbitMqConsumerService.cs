using System.Text;
using System.Text.Json;
using AiCameraSystem.Application.Common.Interfaces;
using AiCameraSystem.Application.DTOs.Alerts;
using AiCameraSystem.Application.DTOs.Detections;
using AiCameraSystem.Domain.Entities;
using AiCameraSystem.API.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace AiCameraSystem.API.Services;

// =============================================================================
// RabbitMQ Consumer Service — Ingest AI events, persist to DB, broadcast via SignalR
// =============================================================================

public class RabbitMqConsumerService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IHubContext<AlertHub, IAlertHubClient> _hubContext;
    private readonly ILogger<RabbitMqConsumerService> _logger;
    private readonly string _rabbitmqUrl;
    
    private IConnection? _connection;
    private IModel? _channel;
    
    private const string ExchangeName = "ai.results";
    private const string QueueName = "backend.detection.queue";
    private const string DlxName = "ai.results.dlx";
    private const string DlqName = "backend.detection.dlq";

    public RabbitMqConsumerService(
        IServiceProvider serviceProvider,
        IHubContext<AlertHub, IAlertHubClient> hubContext,
        IConfiguration configuration,
        ILogger<RabbitMqConsumerService> logger)
    {
        _serviceProvider = serviceProvider;
        _hubContext = hubContext;
        _logger = logger;
        
        // Default to localhost if not found in env
        _rabbitmqUrl = configuration.GetConnectionString("RabbitMQ") 
                       ?? configuration.GetValue<string>("RABBITMQ_URL") 
                       ?? "amqp://guest:guest@localhost:5672/";
    }

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            var factory = new ConnectionFactory { Uri = new Uri(_rabbitmqUrl) };
            _connection = factory.CreateConnection();
            _channel = _connection.CreateModel();

            // Declare DLX and DLQ
            _channel.ExchangeDeclare(exchange: DlxName, type: ExchangeType.Direct, durable: true);
            _channel.QueueDeclare(queue: DlqName, durable: true, exclusive: false, autoDelete: false);
            _channel.QueueBind(queue: DlqName, exchange: DlxName, routingKey: DlqName);

            // Delete old queue if it exists (so we can recreate it with new args without PRECONDITION_FAILED)
            try { _channel.QueueDelete(queue: QueueName, ifUnused: false, ifEmpty: false); } catch { /* Ignore if not exists */ }

            _channel.ExchangeDeclare(exchange: ExchangeName, type: ExchangeType.Topic, durable: true);
            
            // Declare main queue with DLX arguments
            var queueArgs = new Dictionary<string, object>
            {
                { "x-dead-letter-exchange", DlxName },
                { "x-dead-letter-routing-key", DlqName }
            };
            _channel.QueueDeclare(queue: QueueName, durable: true, exclusive: false, autoDelete: false, arguments: queueArgs);
            
            // Listen to all detection events
            _channel.QueueBind(queue: QueueName, exchange: ExchangeName, routingKey: "detection.#");

            _logger.LogInformation("RabbitMQ Consumer connected and bound to {ExchangeName}", ExchangeName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect to RabbitMQ at {Url}", _rabbitmqUrl);
        }

        return base.StartAsync(cancellationToken);
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_channel is null) return Task.CompletedTask;

        var consumer = new EventingBasicConsumer(_channel);
        
        consumer.Received += async (model, ea) =>
        {
            var body = ea.Body.ToArray();
            var message = Encoding.UTF8.GetString(body);
            var retryCount = 0;

            if (ea.BasicProperties.Headers != null && ea.BasicProperties.Headers.TryGetValue("x-retry-count", out var countObj))
            {
                retryCount = countObj is int count ? count : Convert.ToInt32(countObj);
            }

            try
            {
                await using var scope = _serviceProvider.CreateAsyncScope();
                var uow = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
                
                await ProcessEventAsync(message, uow, stoppingToken);
                
                _channel.BasicAck(deliveryTag: ea.DeliveryTag, multiple: false);
            }
            catch (InvalidDataException ex)
            {
                _logger.LogError(ex, "Data error processing RabbitMQ message. Moving to DLQ.");
                _channel.BasicNack(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
            }
            catch (Exception ex)
            {
                if (retryCount >= 3)
                {
                    _logger.LogError(ex, "Max retries (3) exceeded for RabbitMQ message. Moving to DLQ.");
                    _channel.BasicNack(deliveryTag: ea.DeliveryTag, multiple: false, requeue: false);
                }
                else
                {
                    _logger.LogWarning(ex, "Temporary error processing RabbitMQ message. Retrying {RetryCount}/3", retryCount + 1);
                    
                    // Republish with incremented retry count
                    var properties = _channel.CreateBasicProperties();
                    properties.Headers = ea.BasicProperties.Headers ?? new Dictionary<string, object>();
                    properties.Headers["x-retry-count"] = retryCount + 1;
                    
                    _channel.BasicPublish(
                        exchange: ea.Exchange,
                        routingKey: ea.RoutingKey,
                        basicProperties: properties,
                        body: ea.Body);

                    // Ack original message
                    _channel.BasicAck(deliveryTag: ea.DeliveryTag, multiple: false);
                }
            }
        };

        // Set QoS: process up to 10 unacknowledged messages at a time
        _channel.BasicQos(prefetchSize: 0, prefetchCount: 10, global: false);
        _channel.BasicConsume(queue: QueueName, autoAck: false, consumer: consumer);
        
        return Task.CompletedTask;
    }

    private async Task ProcessEventAsync(string jsonMessage, IUnitOfWork uow, CancellationToken ct)
    {
        var backendReceivedAt = DateTime.UtcNow;

        // 1. Deserialize AI Event payload
        // Expected format: { event_id, camera_id, object, confidence, bounding_box, track_id, ai_detected_at, rabbit_published_at }
        using var doc = JsonDocument.Parse(jsonMessage);
        var root = doc.RootElement;

        if (!root.TryGetProperty("camera_id", out var camIdProp) || !Guid.TryParse(camIdProp.GetString(), out var cameraId))
        {
            throw new InvalidDataException("Invalid or missing camera_id in message");
        }

        // 2. Validate Camera exists
        var camera = await uow.Cameras.GetByIdAsync(cameraId, ct);
        if (camera == null)
        {
            throw new InvalidDataException($"Camera {cameraId} not found in database");
        }

        // 3. Extract properties
        var confidence = root.GetProperty("confidence").GetDecimal();
        var bbox = root.GetProperty("bounding_box").GetRawText();
        var trackId = root.TryGetProperty("track_id", out var tidProp) && tidProp.ValueKind != JsonValueKind.Null ? tidProp.GetInt32() : (int?)null;
        
        var eventId = root.TryGetProperty("event_id", out var eidProp) && Guid.TryParse(eidProp.GetString(), out var eid) ? eid : Guid.NewGuid();
        var aiDetectedAt = root.TryGetProperty("ai_detected_at", out var aiProp) && DateTime.TryParse(aiProp.GetString(), out var aid) ? aid : DateTime.UtcNow;
        var rabbitPublishedAt = root.TryGetProperty("rabbit_published_at", out var rpProp) && DateTime.TryParse(rpProp.GetString(), out var rpd) ? rpd : DateTime.UtcNow;

        // 4. Persist Detection
        var detection = Detection.Create(
            eventId: eventId,
            cameraId: cameraId,
            confidence: confidence,
            boundingBox: bbox,
            aiDetectedAt: aiDetectedAt,
            receivedAt: backendReceivedAt,
            trackId: trackId,
            objectType: ObjectType.CellPhone // Only tracking phones right now based on event generator
        );
        
        await uow.Detections.AddAsync(detection, ct);

        // 5. Generate Alert (Business Logic: confidence > 0.8 => High, else Medium)
        var severity = confidence >= 0.85m ? AlertSeverity.Critical 
                       : confidence >= 0.70m ? AlertSeverity.High 
                       : AlertSeverity.Medium;
                       
        var alertMessage = $"Phone usage detected with {Math.Round(confidence * 100, 1)}% confidence";
        var alert = Alert.Create(detection.Id, severity, alertMessage);
        
        await uow.Alerts.AddAsync(alert, ct);
        await uow.SaveChangesAsync(ct);
        
        // Capture DbSavedAt
        var dbSavedAt = DateTime.UtcNow;
        detection.SavedAt = dbSavedAt;

        // Required for DTO mapping: reload with navigation properties included
        var fullDetection = await uow.Detections.GetByIdWithCameraAsync(detection.Id, ct);
        var fullAlert = await uow.Alerts.GetByIdWithDetailsAsync(alert.Id, ct);

        // 6. Broadcast via SignalR
        if (fullDetection != null)
        {
            var dto = fullDetection.ToDto() with 
            { 
                RabbitPublishedAt = rabbitPublishedAt,
                SignalRSentAt = DateTime.UtcNow 
            };
            await _hubContext.Clients.All.ReceiveDetection(dto);
        }
        if (fullAlert != null)
        {
            await _hubContext.Clients.All.ReceiveAlert(fullAlert.ToDto());
        }

        _logger.LogInformation("Processed detection from Camera {CameraId} and broadcasted alert", cameraId);
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _channel?.Close();
        _connection?.Close();
        await base.StopAsync(cancellationToken);
    }
}
