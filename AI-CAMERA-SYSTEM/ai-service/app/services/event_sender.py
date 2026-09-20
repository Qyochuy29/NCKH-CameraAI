import json
import asyncio
import aio_pika
from typing import Dict, Any
from structlog import get_logger

log = get_logger()

class EventSender:
    """
    Publishes generated detection events to RabbitMQ.
    """
    def __init__(self, rabbitmq_url: str, exchange_name: str = "ai.results"):
        self.rabbitmq_url = rabbitmq_url
        self.exchange_name = exchange_name
        self.connection = None
        self.channel = None
        self.exchange = None

    async def connect(self):
        """Establish connection to RabbitMQ."""
        try:
            log.info("Connecting to RabbitMQ...")
            self.connection = await aio_pika.connect_robust(self.rabbitmq_url)
            self.channel = await self.connection.channel()
            self.exchange = await self.channel.declare_exchange(
                self.exchange_name, aio_pika.ExchangeType.TOPIC, durable=True
            )
            log.info("Connected to RabbitMQ successfully")
        except Exception as e:
            log.error("Failed to connect to RabbitMQ", error=str(e))
            raise

    async def send_event(self, event: Dict[str, Any]):
        """Publish a detection event to the exchange."""
        if not self.exchange:
            log.error("Cannot send event: Not connected to RabbitMQ")
            return

        try:
            message_body = json.dumps(event).encode("utf-8")
            message = aio_pika.Message(
                body=message_body,
                content_type="application/json",
                delivery_mode=aio_pika.DeliveryMode.PERSISTENT
            )
            
            # Routing key based on camera id
            routing_key = f"detection.{event.get('camera_id', 'unknown')}"
            
            await self.exchange.publish(message, routing_key=routing_key)
            log.debug("Event published to RabbitMQ", routing_key=routing_key)
        except Exception as e:
            log.error("Failed to publish event to RabbitMQ", error=str(e))

    async def close(self):
        """Close RabbitMQ connection."""
        if self.connection:
            await self.connection.close()
            log.info("RabbitMQ connection closed")
