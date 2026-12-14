using SAIL.Insights.Api.Metadata;

namespace SAIL.Insights.Api.Security;

/// <summary>The authenticated user, resolved from Entra ID claims and BI_User.</summary>
public sealed record UserContext(string UserPrincipalName, string DisplayName, string RoleCode, string? Department);

/// <summary>
/// Effective permissions of one user on one dataset. Built server-side for every request and
/// consumed by the semantic compiler; nothing here can be supplied by the client.
/// </summary>
public sealed record DatasetSecurity
{
    public required bool HasAccess { get; init; }
    public bool UnrestrictedRows { get; init; }
    public bool CanExport { get; init; }
    public bool CanShare { get; init; }
    public bool CanUseAI { get; init; }
    public IReadOnlyList<RowSecurityRule> RowRules { get; init; } = [];

    /// <summary>Field and measure keys the user may not see, after expanding measure dependencies.</summary>
    public IReadOnlySet<string> RestrictedKeys { get; init; } = new HashSet<string>();

    public static DatasetSecurity NoAccess { get; } = new() { HasAccess = false };

    public bool IsRestricted(string key) => RestrictedKeys.Contains(key);

    /// <summary>
    /// Expands directly denied keys: denying a source field also denies every measure that reads it,
    /// so "cannot view cost" automatically removes Total Cost, Gross Profit, Margin and Profit/TEU.
    /// </summary>
    public static IReadOnlySet<string> ExpandRestrictions(DatasetMetadata dataset, IEnumerable<string> deniedKeys)
    {
        var restricted = new HashSet<string>(deniedKeys, StringComparer.Ordinal);
        foreach (var measure in dataset.Measures.Values)
        {
            if (measure.RequiredFields.Any(restricted.Contains)) restricted.Add(measure.MeasureKey);
        }
        return restricted;
    }
}
