namespace AiCameraSystem.Domain.Entities;

public class ExamRoom
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public ICollection<Camera> Cameras { get; } = [];
}

public class ExamSession
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid RoomId { get; set; }
    public ExamRoom Room { get; set; } = null!;
    public string Subject { get; set; } = "";
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public ICollection<ExamAssignment> Assignments { get; } = [];
}

public class ExamAssignment
{
    public Guid SessionId { get; init; }
    public Guid UserId { get; init; }
    public User User { get; init; } = null!;
}

public class ExamCameraAssignment
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid CameraId { get; init; }
    public Guid RoomId { get; init; }
    public ExamRoom Room { get; init; } = null!;
    public DateTime LinkedAt { get; init; }
    public DateTime? UnlinkedAt { get; set; }
}

public class ExamAlertReview
{
    public Guid AlertId { get; init; }
    public Guid ReviewerId { get; init; }
    public string ReviewerName { get; set; } = "";
    public string Verdict { get; set; } = "";
    public string? Note { get; set; }
    public DateTime ReviewedAt { get; set; }
}
