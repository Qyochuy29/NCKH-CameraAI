namespace AiCameraSystem.Domain.Common;

// =============================================================================
// Base Entity — DDD foundation with protected setters for EF Core
// =============================================================================

public abstract class BaseEntity
{
    public Guid     Id        { get; protected set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; protected set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; protected set; } = DateTime.UtcNow;

    protected void SetUpdated() => UpdatedAt = DateTime.UtcNow;
}

// Marker interface for aggregate roots (DDD)
public interface IAggregateRoot { }

// Result pattern to avoid exceptions in service layer
public class Result<T>
{
    public bool    IsSuccess { get; private init; }
    public T?      Value     { get; private init; }
    public string? Error     { get; private init; }

    private Result() { }

    public static Result<T> Success(T value)     => new() { IsSuccess = true,  Value = value };
    public static Result<T> Failure(string error) => new() { IsSuccess = false, Error = error };
}

public class Result
{
    public bool    IsSuccess { get; private init; }
    public string? Error     { get; private init; }

    private Result() { }

    public static Result Success()              => new() { IsSuccess = true  };
    public static Result Failure(string error)  => new() { IsSuccess = false, Error = error };
}
