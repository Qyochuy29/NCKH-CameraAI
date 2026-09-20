namespace AiCameraSystem.Application.DTOs.Common;

// =============================================================================
// Common Response Wrappers — Consistent API response envelope
// =============================================================================

/// <summary>Standard API response envelope for all endpoints.</summary>
public record ApiResponse<T>(
    bool   Success,
    string Message,
    T?     Data,
    object? Errors = null
)
{
    public static ApiResponse<T> Ok(T data, string message = "Success") =>
        new(true, message, data);

    public static ApiResponse<T> Fail(string message, object? errors = null) =>
        new(false, message, default, errors);
}

public record ApiResponse(bool Success, string Message, object? Errors = null)
{
    public static ApiResponse Ok(string message = "Success") =>
        new(true, message);

    public static ApiResponse Fail(string message, object? errors = null) =>
        new(false, message, errors);
}

/// <summary>Paginated list wrapper for collection endpoints.</summary>
public record PagedResult<T>(
    IReadOnlyList<T> Items,
    int              Total,
    int              Page,
    int              PageSize
)
{
    public int TotalPages => (int)Math.Ceiling((double)Total / PageSize);
    public bool HasNext   => Page < TotalPages;
    public bool HasPrev   => Page > 1;
}

/// <summary>Query parameters for paginated + filterable endpoints.</summary>
public record PaginationParams
{
    public int    Page     { get; init; } = 1;
    public int    PageSize { get; init; } = 20;
    public string? Search  { get; init; }
    public string? SortBy  { get; init; }
    public bool   SortDesc { get; init; } = false;
}
