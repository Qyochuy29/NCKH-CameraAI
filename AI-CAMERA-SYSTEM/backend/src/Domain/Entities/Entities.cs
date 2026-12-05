using AiCameraSystem.Domain.Common;

namespace AiCameraSystem.Domain.Entities;

// =============================================================================
// Domain Entities — Full implementation with factory methods and domain logic
// =============================================================================

// ── Enumerations ──────────────────────────────────────────────────────────────
public enum UserRole        { Admin, Manager, Viewer, Invigilator }
public enum UserStatus      { Active, Inactive, Suspended }
public enum CameraStatus    { Online, Offline, Error, Maintenance }
public enum AlertSeverity   { Low, Medium, High, Critical }
public enum AlertStatus     { Open, Acknowledged, Resolved, Dismissed }
public enum ObjectType      { CellPhone, Person, Unknown }
public enum AuditAction
{
    Login, Logout, Create, Update, Delete,
    View, Export, AcknowledgeAlert, ResolveAlert,
    StartStream, StopStream
}

// =============================================================================
// User
// =============================================================================
public class User : BaseEntity, IAggregateRoot
{
    public string Username     { get; protected set; } = default!;
    public string PasswordHash { get; protected set; } = default!;
    public string FullName     { get; protected set; } = default!;
    public UserRole   Role     { get; protected set; } = UserRole.Viewer;
    public UserStatus Status   { get; protected set; } = UserStatus.Active;
    public DateTime?  LastLoginAt { get; protected set; }

    // Navigation
    public ICollection<Alert>        AcknowledgedAlerts { get; protected set; } = [];
    public ICollection<Alert>        ResolvedAlerts     { get; protected set; } = [];
    public ICollection<AuditLog>     AuditLogs          { get; protected set; } = [];
    public ICollection<RefreshToken> RefreshTokens      { get; protected set; } = [];

    protected User() { }

    public static User Create(string username, string passwordHash, string fullName, UserRole role = UserRole.Viewer)
    {
        if (string.IsNullOrWhiteSpace(username))    throw new ArgumentException("Username is required");
        if (string.IsNullOrWhiteSpace(passwordHash)) throw new ArgumentException("Password hash is required");
        if (string.IsNullOrWhiteSpace(fullName))    throw new ArgumentException("Full name is required");

        return new User
        {
            Id           = Guid.NewGuid(),
            Username     = username.ToLowerInvariant().Trim(),
            PasswordHash = passwordHash,
            FullName     = fullName.Trim(),
            Role         = role,
            Status       = UserStatus.Active,
            CreatedAt    = DateTime.UtcNow,
            UpdatedAt    = DateTime.UtcNow
        };
    }

    public void UpdateProfile(string fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName)) throw new ArgumentException("Full name is required");
        FullName = fullName.Trim();
        SetUpdated();
    }

    public void UpdatePassword(string newPasswordHash)
    {
        if (string.IsNullOrWhiteSpace(newPasswordHash)) throw new ArgumentException("Password hash is required");
        PasswordHash = newPasswordHash;
        SetUpdated();
    }
    
    public void UpdateRole(UserRole newRole)
    {
        Role = newRole;
        SetUpdated();
    }

    public void RecordLogin()
    {
        LastLoginAt = DateTime.UtcNow;
        SetUpdated();
    }

    public void Suspend()
    {
        Status = UserStatus.Suspended;
        SetUpdated();
    }

    public void Activate()
    {
        Status = UserStatus.Active;
        SetUpdated();
    }

    public bool IsActive => Status == UserStatus.Active;
}

// =============================================================================
// RefreshToken
// =============================================================================
public class RefreshToken : BaseEntity
{
    public Guid      UserId       { get; protected set; }
    public string    TokenHash    { get; protected set; } = default!;
    public DateTime  ExpiresAt    { get; protected set; }
    public DateTime? RevokedAt    { get; protected set; }
    public string?   CreatedByIp  { get; protected set; }

    public User User { get; protected set; } = default!;

    protected RefreshToken() { }

    public static RefreshToken Create(Guid userId, string tokenHash, DateTime expiresAt, string? ip = null) =>
        new()
        {
            Id          = Guid.NewGuid(),
            UserId      = userId,
            TokenHash   = tokenHash,
            ExpiresAt   = expiresAt,
            CreatedByIp = ip,
            CreatedAt   = DateTime.UtcNow,
            UpdatedAt   = DateTime.UtcNow
        };

    public void Revoke() { RevokedAt = DateTime.UtcNow; SetUpdated(); }

    public bool IsExpired  => DateTime.UtcNow >= ExpiresAt;
    public bool IsRevoked  => RevokedAt.HasValue;
    public bool IsActive   => !IsRevoked && !IsExpired;
}

// =============================================================================
// Camera
// =============================================================================
public class Camera : BaseEntity, IAggregateRoot
{
    public string       Name              { get; protected set; } = default!;
    public string       Location          { get; protected set; } = default!;
    public string?      RtspUrl           { get; protected set; }
    public string       SourceType        { get; protected set; } = "Rtsp";
    public Guid?        OwnerUserId       { get; protected set; }
    public Guid?        SourceKey         { get; protected set; }
    public CameraStatus Status            { get; protected set; } = CameraStatus.Offline;
    public int          Fps               { get; protected set; } = 25;
    public int?         ResolutionWidth   { get; protected set; }
    public int?         ResolutionHeight  { get; protected set; }
    public string?      Description       { get; protected set; }
    public DateTime?    LastSeenAt        { get; protected set; }
    public Guid?        ExamRoomId        { get; set; }

    // Navigation
    public ICollection<Detection> Detections { get; protected set; } = [];

    protected Camera() { }

    public static Camera Create(string name, string location, string rtspUrl, int fps = 25)
    {
        if (string.IsNullOrWhiteSpace(name))     throw new ArgumentException("Camera name is required");
        if (string.IsNullOrWhiteSpace(location)) throw new ArgumentException("Location is required");
        if (string.IsNullOrWhiteSpace(rtspUrl))  throw new ArgumentException("RTSP URL is required");
        if (fps is < 1 or > 120)                 throw new ArgumentException("FPS must be between 1 and 120");

        return new Camera
        {
            Id        = Guid.NewGuid(),
            Name      = name.Trim(),
            Location  = location.Trim(),
            RtspUrl   = rtspUrl.Trim(),
            Fps       = fps,
            Status    = CameraStatus.Offline,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }

    public static Camera CreateWebcam(string name, Guid ownerUserId, Guid sourceKey)
    {
        if (ownerUserId == Guid.Empty || sourceKey == Guid.Empty) throw new ArgumentException("Webcam identity is required");
        return new Camera { Id = Guid.NewGuid(), Name = name.Trim(), Location = "Webcam trình duyệt",
            SourceType = "Webcam", OwnerUserId = ownerUserId, SourceKey = sourceKey,
            Fps = 10, Status = CameraStatus.Online, LastSeenAt = DateTime.UtcNow,
            CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
    }

    public void Update(string name, string location, string rtspUrl, int fps, string? description,
                       int? resWidth, int? resHeight)
    {
        if (SourceType == "Webcam") throw new InvalidOperationException("Webcam sources are managed from the browser");
        Name             = name.Trim();
        Location         = location.Trim();
        RtspUrl          = rtspUrl.Trim();
        Fps              = fps;
        Description      = description?.Trim();
        ResolutionWidth  = resWidth;
        ResolutionHeight = resHeight;
        SetUpdated();
    }

    public void SetStatus(CameraStatus status)  { Status = status;          SetUpdated(); }
    public void RecordHeartbeat()               { LastSeenAt = DateTime.UtcNow; SetUpdated(); }
}

// =============================================================================
// Detection
// =============================================================================
public class Detection : BaseEntity
{
    public Guid        EventId      { get; protected set; }
    public Guid        CameraId     { get; protected set; }
    public ObjectType  ObjectType   { get; protected set; } = ObjectType.CellPhone;
    public decimal     Confidence   { get; protected set; }
    public string      BoundingBox  { get; protected set; } = "{}"; // JSON string
    public string?     ImageUrl     { get; protected set; }
    public DateTime    AiDetectedAt { get; protected set; }
    public DateTime    ReceivedAt   { get; protected set; }
    public DateTime    SavedAt      { get; set; } // Settable because it's populated after save
    public long?       FrameNumber  { get; protected set; }
    public int?        TrackId      { get; protected set; }
    public string?     RawFrameUrl  { get; protected set; }
    public DateTime?   StartedAt    { get; protected set; }
    public DateTime?   LastSeenAt   { get; protected set; }
    public DateTime?   EndedAt      { get; protected set; }

    public void UpdateIncident(DateTime startedAt, DateTime lastSeenAt, DateTime? endedAt = null)
    {
        StartedAt ??= startedAt;
        if (LastSeenAt is null || lastSeenAt > LastSeenAt) LastSeenAt = lastSeenAt;
        if (endedAt.HasValue && (EndedAt is null || endedAt > EndedAt)) EndedAt = endedAt;
        SetUpdated();
    }

    // Navigation
    public Camera  Camera { get; protected set; } = default!;
    public Alert?  Alert  { get; protected set; }

    protected Detection() { }

    public static Detection Create(
        Guid eventId, Guid cameraId, decimal confidence, string boundingBox,
        DateTime aiDetectedAt, DateTime receivedAt,
        string? imageUrl = null, long? frameNumber = null,
        int? trackId = null, ObjectType objectType = ObjectType.CellPhone)
    {
        if (confidence is < 0 or > 1) throw new ArgumentException("Confidence must be 0–1");

        return new Detection
        {
            Id           = Guid.NewGuid(),
            EventId      = eventId,
            CameraId     = cameraId,
            ObjectType   = objectType,
            Confidence   = confidence,
            BoundingBox  = boundingBox,
            ImageUrl     = imageUrl,
            AiDetectedAt = aiDetectedAt,
            ReceivedAt   = receivedAt,
            SavedAt      = DateTime.UtcNow, // Will be updated after SaveChanges
            FrameNumber  = frameNumber,
            TrackId      = trackId,
            CreatedAt    = DateTime.UtcNow,
            UpdatedAt    = DateTime.UtcNow
        };
    }
}

// =============================================================================
// Alert
// =============================================================================
public class Alert : BaseEntity, IAggregateRoot
{
    public Guid?         DetectionId    { get; protected set; }
    public AlertSeverity Severity       { get; protected set; } = AlertSeverity.Medium;
    public string        Message        { get; protected set; } = default!;
    public AlertStatus   Status         { get; protected set; } = AlertStatus.Open;
    public Guid?         AcknowledgedBy { get; protected set; }
    public DateTime?     AcknowledgedAt { get; protected set; }
    public Guid?         ResolvedBy     { get; protected set; }
    public DateTime?     ResolvedAt     { get; protected set; }
    public string?       ResolutionNote { get; protected set; }
    public Guid? ExamSessionId { get; set; }
    public Guid? ExamRoomId { get; set; }
    public string? ExamRoomName { get; set; }
    public ICollection<ExamAlertReview> ExamReviews { get; } = [];

    // Navigation
    public Detection? Detection            { get; protected set; }
    public User?      AcknowledgedByUser   { get; protected set; }
    public User?      ResolvedByUser       { get; protected set; }

    protected Alert() { }

    public static Alert Create(Guid? detectionId, AlertSeverity severity, string message)
    {
        if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("Alert message is required");

        return new Alert
        {
            Id          = Guid.NewGuid(),
            DetectionId = detectionId,
            Severity    = severity,
            Message     = message.Trim(),
            Status      = AlertStatus.Open,
            CreatedAt   = DateTime.UtcNow,
            UpdatedAt   = DateTime.UtcNow
        };
    }

    public void Acknowledge(Guid userId)
    {
        if (Status != AlertStatus.Open) throw new InvalidOperationException("Only open alerts can be acknowledged");
        Status         = AlertStatus.Acknowledged;
        AcknowledgedBy = userId;
        AcknowledgedAt = DateTime.UtcNow;
        SetUpdated();
    }

    public void Resolve(Guid userId, string? note = null)
    {
        if (Status is AlertStatus.Resolved or AlertStatus.Dismissed) throw new InvalidOperationException("Alert is already closed");
        Status         = AlertStatus.Resolved;
        ResolvedBy     = userId;
        ResolvedAt     = DateTime.UtcNow;
        ResolutionNote = note?.Trim();
        SetUpdated();
    }

    public void Dismiss(Guid? userId = null)
    {
        if (Status is not (AlertStatus.Open or AlertStatus.Acknowledged))
            throw new InvalidOperationException("Only active alerts can be marked as a false detection");
        Status = AlertStatus.Dismissed;
        ResolvedBy = userId;
        ResolvedAt = DateTime.UtcNow;
        ResolutionNote = "Người vận hành xác nhận nhận diện nhầm";
        SetUpdated();
    }
}

// =============================================================================
// AuditLog
// =============================================================================
public class AuditLog
{
    public long         Id           { get; protected set; }
    public Guid?        UserId       { get; protected set; }
    public AuditAction  Action       { get; protected set; }
    public string?      ResourceType { get; protected set; }
    public Guid?        ResourceId   { get; protected set; }
    public string?      OldValues    { get; protected set; }
    public string?      NewValues    { get; protected set; }
    public string?      IpAddress    { get; protected set; }
    public string?      UserAgent    { get; protected set; }
    public DateTime     Timestamp    { get; protected set; }

    public User? User { get; protected set; }

    protected AuditLog() { }

    public static AuditLog Create(Guid? userId, AuditAction action,
        string? resourceType = null, Guid? resourceId = null,
        string? newValues = null, string? oldValues = null,
        string? ip = null, string? userAgent = null) =>
        new()
        {
            UserId       = userId,
            Action       = action,
            ResourceType = resourceType,
            ResourceId   = resourceId,
            OldValues    = oldValues,
            NewValues    = newValues,
            IpAddress    = ip,
            UserAgent    = userAgent,
            Timestamp    = DateTime.UtcNow
        };
}
