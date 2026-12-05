using AiCameraSystem.Domain.Entities;

namespace AiCameraSystem.Application.Common.Interfaces;

// =============================================================================
// Repository Interfaces — Data access contracts
// =============================================================================

public interface IRepository<T> where T : class
{
    Task<T?>              GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default);
    Task                  AddAsync(T entity, CancellationToken ct = default);
    void                  Update(T entity);
    void                  Remove(T entity);
}

public interface IUnitOfWork : IAsyncDisposable
{
    IUserRepository      Users      { get; }
    ICameraRepository    Cameras    { get; }
    IDetectionRepository Detections { get; }
    IAlertRepository     Alerts     { get; }
    IAuditLogRepository  AuditLogs  { get; }

    Task<int> SaveChangesAsync(CancellationToken ct = default);
    Task      BeginTransactionAsync(CancellationToken ct = default);
    Task      CommitTransactionAsync(CancellationToken ct = default);
    Task      RollbackTransactionAsync(CancellationToken ct = default);
}

// ── User Repository ───────────────────────────────────────────────────────────
public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default);
    Task<bool>  ExistsByUsernameAsync(string username, CancellationToken ct = default);
    Task<RefreshToken?> GetRefreshTokenAsync(string tokenHash, CancellationToken ct = default);
    Task        AddRefreshTokenAsync(RefreshToken token, CancellationToken ct = default);
    Task        RevokeAllUserTokensAsync(Guid userId, CancellationToken ct = default);
}

// ── Camera Repository ─────────────────────────────────────────────────────────
public interface ICameraRepository : IRepository<Camera>
{
    Task<(IReadOnlyList<Camera> Items, int Total)> GetPagedAsync(
        string? search, string? status, int page, int pageSize,
        CancellationToken ct = default, bool includeExamRooms = true);
    Task<bool> ExistsByRtspUrlAsync(string rtspUrl, Guid? excludeId = null, CancellationToken ct = default);
    Task<int>  CountByStatusAsync(CameraStatus status, CancellationToken ct = default);
    Task<int>  CountTotalAsync(CancellationToken ct = default);
}

// ── Detection Repository ──────────────────────────────────────────────────────
public interface IDetectionRepository : IRepository<Detection>
{
    Task<(IReadOnlyList<Detection> Items, int Total)> GetPagedAsync(
        Guid? cameraId, string? objectType, decimal? minConf,
        DateTime? from, DateTime? to,
        int page, int pageSize, CancellationToken ct = default);

    Task<Detection?> GetByIdWithCameraAsync(Guid id, CancellationToken ct = default);
    Task<int>        CountTodayAsync(CancellationToken ct = default);
    Task<int>        CountTotalAsync(CancellationToken ct = default);
    Task<double>     GetAverageConfidenceAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Detection>> GetRecentAsync(int count, CancellationToken ct = default);
    Task<IReadOnlyList<(DateOnly Date, int Count, double AvgConf)>> GetDailyTrendAsync(int days, CancellationToken ct = default);
}

// ── Alert Repository ──────────────────────────────────────────────────────────
public interface IAlertRepository : IRepository<Alert>
{
    Task<(IReadOnlyList<Alert> Items, int Total)> GetPagedAsync(
        string? status, string? severity, Guid? cameraId,
        int page, int pageSize, CancellationToken ct = default);

    Task<Alert?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default);
    Task<int>    CountActiveAsync(CancellationToken ct = default);
    Task<int>    CountBySeverityAsync(AlertSeverity severity, CancellationToken ct = default);
    Task<int>    CountResolvedTodayAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Alert>> GetRecentAsync(int count, CancellationToken ct = default);
}

// ── Audit Log Repository ──────────────────────────────────────────────────────
public interface IAuditLogRepository
{
    Task AddAsync(AuditLog log, CancellationToken ct = default);
}
