namespace SAIL.Insights.Api.Domain;

/// <summary>
/// A structured, semantic query. This is the only query shape the platform accepts from the
/// React app, saved reports, dashboards, subscriptions and the Jennifer AI service.
/// It references fields and measures by key; it never contains SQL.
/// </summary>
public sealed record QueryRequest
{
    public required string DatasetKey { get; init; }
    public IReadOnlyList<string> Dimensions { get; init; } = [];
    public IReadOnlyList<string> Measures { get; init; } = [];
    public IReadOnlyList<QueryFilter> Filters { get; init; } = [];
    public IReadOnlyList<QuerySort> Sort { get; init; } = [];
    public int? Limit { get; init; }
}

public sealed record QueryFilter
{
    public required string Field { get; init; }
    /// <summary>eq, neq, in, notIn, gt, gte, lt, lte, between, contains</summary>
    public required string Operator { get; init; }
    public IReadOnlyList<string> Values { get; init; } = [];
}

public sealed record QuerySort
{
    public required string Key { get; init; }
    public string Direction { get; init; } = "asc";
}

public sealed record ResultColumn(string Key, string Label, string Kind, string DataType, string? Format);

public sealed record AppliedSecurity(IReadOnlyList<string> RowFilters, IReadOnlyList<string> RestrictedKeys);

public sealed record QueryResult
{
    public required IReadOnlyList<ResultColumn> Columns { get; init; }
    public required IReadOnlyList<Dictionary<string, object?>> Rows { get; init; }
    public required int RowCount { get; init; }
    public required bool Truncated { get; init; }
    public required AppliedSecurity Security { get; init; }
    public required IReadOnlyList<QueryFilter> AppliedFilters { get; init; }
    public required IReadOnlyList<MeasureReference> MeasureDefinitions { get; init; }
    public DateTimeOffset ExecutedAt { get; init; } = DateTimeOffset.UtcNow;
    public bool FromCache { get; init; }
}

/// <summary>Calculation basis returned with every result, so users and Jennifer can cite it.</summary>
public sealed record MeasureReference(string Key, string Label, string Definition, string? ApprovedBy);

public sealed class QueryValidationException(string message) : Exception(message);

public sealed class AccessDeniedException(string message, IReadOnlyList<string>? restrictedKeys = null) : Exception(message)
{
    public IReadOnlyList<string> RestrictedKeys { get; } = restrictedKeys ?? [];
}
