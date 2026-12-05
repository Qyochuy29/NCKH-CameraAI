using AiCameraSystem.Application.Common.Interfaces;
using AiCameraSystem.Domain.Common;
using AiCameraSystem.Domain.Entities;
using AiCameraSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AiCameraSystem.Infrastructure.Repositories;

// =============================================================================
// Generic Repository Base
// =============================================================================

public abstract class Repository<T> : IRepository<T> where T : class
{
    protected readonly ApplicationDbContext _db;
    protected readonly DbSet<T> _set;

    protected Repository(ApplicationDbContext db)
    {
        _db  = db;
        _set = db.Set<T>();
    }

    public virtual async Task<T?> GetByIdAsync(Guid id, CancellationToken ct = default) =>
        await _set.FindAsync([id], ct);

    public virtual async Task<IReadOnlyList<T>> GetAllAsync(CancellationToken ct = default) =>
        await _set.AsNoTracking().ToListAsync(ct);

    public virtual async Task AddAsync(T entity, CancellationToken ct = default) =>
        await _set.AddAsync(entity, ct);

    public virtual void Update(T entity) => _set.Update(entity);
    public virtual void Remove(T entity) => _set.Remove(entity);
}

// =============================================================================
// Unit of Work
// =============================================================================

public class UnitOfWork : IUnitOfWork
{
    private readonly ApplicationDbContext _db;
    private IDbContextTransaction?       _transaction;

    public IUserRepository      Users      { get; }
    public ICameraRepository    Cameras    { get; }
    public IDetectionRepository Detections { get; }
    public IAlertRepository     Alerts     { get; }
    public IAuditLogRepository  AuditLogs  { get; }

    public UnitOfWork(ApplicationDbContext db,
        IUserRepository      users,
        ICameraRepository    cameras,
        IDetectionRepository detections,
        IAlertRepository     alerts,
        IAuditLogRepository  auditLogs)
    {
        _db        = db;
        Users      = users;
        Cameras    = cameras;
        Detections = detections;
        Alerts     = alerts;
        AuditLogs  = auditLogs;
    }

    public Task<int> SaveChangesAsync(CancellationToken ct = default) =>
        _db.SaveChangesAsync(ct);

    public async Task BeginTransactionAsync(CancellationToken ct = default) =>
        _transaction = await _db.Database.BeginTransactionAsync(ct);

    public async Task CommitTransactionAsync(CancellationToken ct = default)
    {
        if (_transaction is not null)
            await _transaction.CommitAsync(ct);
    }

    public async Task RollbackTransactionAsync(CancellationToken ct = default)
    {
        if (_transaction is not null)
            await _transaction.RollbackAsync(ct);
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction is not null)
            await _transaction.DisposeAsync();
        await _db.DisposeAsync();
    }
}

// =============================================================================
// User Repository
// =============================================================================

public class UserRepository : Repository<User>, IUserRepository
{
    public UserRepository(ApplicationDbContext db) : base(db) { }

    public async Task<User?> GetByUsernameAsync(string username, CancellationToken ct = default) =>
        await _set.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Username == username.ToLowerInvariant(), ct);

    public async Task<bool> ExistsByUsernameAsync(string username, CancellationToken ct = default) =>
        await _set.AnyAsync(u => u.Username == username.ToLowerInvariant(), ct);

    public async Task<RefreshToken?> GetRefreshTokenAsync(string tokenHash, CancellationToken ct = default) =>
        await _db.RefreshTokens
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.TokenHash == tokenHash, ct);

    public async Task AddRefreshTokenAsync(RefreshToken token, CancellationToken ct = default) =>
        await _db.RefreshTokens.AddAsync(token, ct);

    public async Task RevokeAllUserTokensAsync(Guid userId, CancellationToken ct = default)
    {
        var tokens = await _db.RefreshTokens
            .Where(r => r.UserId == userId && r.RevokedAt == null)
            .ToListAsync(ct);
        foreach (var t in tokens) t.Revoke();
    }
}

// =============================================================================
// Camera Repository
// =============================================================================

public class CameraRepository : Repository<Camera>, ICameraRepository
{
    public CameraRepository(ApplicationDbContext db) : base(db) { }

    public async Task<(IReadOnlyList<Camera> Items, int Total)> GetPagedAsync(
        string? search, string? status, int page, int pageSize, CancellationToken ct = default, bool includeExamRooms = true)
    {
        var query = _set.AsNoTracking().AsQueryable();
        if (!includeExamRooms) query = query.Where(c => c.ExamRoomId == null);

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(c => c.Name.Contains(search) || c.Location.Contains(search));

        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<CameraStatus>(status, true, out var cameraStatus))
            query = query.Where(c => c.Status == cameraStatus);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(c => c.Name)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public async Task<bool> ExistsByRtspUrlAsync(string rtspUrl, Guid? excludeId = null, CancellationToken ct = default)
    {
        var query = _set.Where(c => c.RtspUrl == rtspUrl);
        if (excludeId.HasValue) query = query.Where(c => c.Id != excludeId);
        return await query.AnyAsync(ct);
    }

    public Task<int> CountByStatusAsync(CameraStatus status, CancellationToken ct = default) =>
        _set.CountAsync(c => c.Status == status, ct);

    public Task<int> CountTotalAsync(CancellationToken ct = default) =>
        _set.CountAsync(ct);
}

// =============================================================================
// Detection Repository
// =============================================================================

public class DetectionRepository : Repository<Detection>, IDetectionRepository
{
    public DetectionRepository(ApplicationDbContext db) : base(db) { }

    public async Task<(IReadOnlyList<Detection> Items, int Total)> GetPagedAsync(
        Guid? cameraId, string? objectType, decimal? minConf,
        DateTime? from, DateTime? to, int page, int pageSize, CancellationToken ct = default)
    {
        var query = _set.AsNoTracking().Include(d => d.Camera).AsQueryable();

        if (cameraId.HasValue)
            query = query.Where(d => d.CameraId == cameraId);

        if (!string.IsNullOrWhiteSpace(objectType) &&
            Enum.TryParse<ObjectType>(objectType, true, out var ot))
            query = query.Where(d => d.ObjectType == ot);

        if (minConf.HasValue)
            query = query.Where(d => d.Confidence >= minConf);

        if (from.HasValue)
            query = query.Where(d => d.AiDetectedAt >= from);

        if (to.HasValue)
            query = query.Where(d => d.AiDetectedAt <= to);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(d => d.AiDetectedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public Task<Detection?> GetByIdWithCameraAsync(Guid id, CancellationToken ct = default) =>
        _set.Include(d => d.Camera)
            .FirstOrDefaultAsync(d => d.Id == id, ct);

    public Task<int> CountTodayAsync(CancellationToken ct = default)
    {
        var todayStart = DateTime.UtcNow.Date;
        return _set.CountAsync(d => d.AiDetectedAt >= todayStart, ct);
    }

    public Task<int>    CountTotalAsync(CancellationToken ct = default) => _set.CountAsync(ct);
    public Task<double> GetAverageConfidenceAsync(CancellationToken ct = default) =>
        _set.AnyAsync(ct).ContinueWith(t => t.Result
            ? _set.AverageAsync(d => (double)d.Confidence, ct).Result
            : 0.0, ct);

    public async Task<IReadOnlyList<Detection>> GetRecentAsync(int count, CancellationToken ct = default) =>
        await _set.AsNoTracking()
            .Include(d => d.Camera)
            .OrderByDescending(d => d.AiDetectedAt)
            .Take(count)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<(DateOnly Date, int Count, double AvgConf)>> GetDailyTrendAsync(
        int days, CancellationToken ct = default)
    {
        var since = DateTime.UtcNow.AddDays(-days).Date;
        var grouped = await _set.AsNoTracking()
            .Where(d => d.AiDetectedAt >= since)
            .GroupBy(d => d.AiDetectedAt.Date)
            .Select(g => new
            {
                Date    = g.Key,
                Count   = g.Count(),
                AvgConf = g.Average(d => (double)d.Confidence)
            })
            .OrderBy(g => g.Date)
            .ToListAsync(ct);

        return grouped
            .Select(g => (DateOnly.FromDateTime(g.Date), g.Count, g.AvgConf))
            .ToList();
    }
}

// =============================================================================
// Alert Repository
// =============================================================================

public class AlertRepository : Repository<Alert>, IAlertRepository
{
    public AlertRepository(ApplicationDbContext db) : base(db) { }

    public async Task<(IReadOnlyList<Alert> Items, int Total)> GetPagedAsync(
        string? status, string? severity, Guid? cameraId,
        int page, int pageSize, CancellationToken ct = default)
    {
        var query = _set.AsNoTracking()
            .Include(a => a.Detection).ThenInclude(d => d!.Camera)
            .Include(a => a.AcknowledgedByUser)
            .Include(a => a.ResolvedByUser)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<AlertStatus>(status, true, out var alertStatus))
            query = query.Where(a => a.Status == alertStatus);

        if (!string.IsNullOrWhiteSpace(severity) &&
            Enum.TryParse<AlertSeverity>(severity, true, out var alertSeverity))
            query = query.Where(a => a.Severity == alertSeverity);

        if (cameraId.HasValue)
            query = query.Where(a => a.Detection != null && a.Detection.CameraId == cameraId);

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, total);
    }

    public Task<Alert?> GetByIdWithDetailsAsync(Guid id, CancellationToken ct = default) =>
        _set.Include(a => a.Detection).ThenInclude(d => d!.Camera)
            .Include(a => a.AcknowledgedByUser)
            .Include(a => a.ResolvedByUser)
            .FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<int> CountActiveAsync(CancellationToken ct = default) =>
        _set.CountAsync(a => a.Status == AlertStatus.Open || a.Status == AlertStatus.Acknowledged, ct);

    public Task<int> CountBySeverityAsync(AlertSeverity severity, CancellationToken ct = default) =>
        _set.CountAsync(a => a.Severity == severity &&
            (a.Status == AlertStatus.Open || a.Status == AlertStatus.Acknowledged), ct);

    public Task<int> CountResolvedTodayAsync(CancellationToken ct = default)
    {
        var todayStart = DateTime.UtcNow.Date;
        return _set.CountAsync(a => a.Status == AlertStatus.Resolved && a.ResolvedAt >= todayStart, ct);
    }

    public async Task<IReadOnlyList<Alert>> GetRecentAsync(int count, CancellationToken ct = default) =>
        await _set.AsNoTracking()
            .Include(a => a.Detection)
            .OrderByDescending(a => a.CreatedAt)
            .Take(count)
            .ToListAsync(ct);
}

// =============================================================================
// Audit Log Repository
// =============================================================================

public class AuditLogRepository : IAuditLogRepository
{
    private readonly ApplicationDbContext _db;
    public AuditLogRepository(ApplicationDbContext db) => _db = db;

    public async Task AddAsync(AuditLog log, CancellationToken ct = default) =>
        await _db.AuditLogs.AddAsync(log, ct);
}
