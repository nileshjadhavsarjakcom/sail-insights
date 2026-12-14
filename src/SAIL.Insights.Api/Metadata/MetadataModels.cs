using System.Text.Json;

namespace SAIL.Insights.Api.Metadata;

public sealed record BiUser(int UserId, string UserPrincipalName, string DisplayName, string RoleCode, string? Department);

public sealed record BiApplication(int ApplicationId, string ApplicationKey, string Name, string? Description, string? Icon, int SortOrder);

public sealed record FieldMetadata(
    string FieldKey,
    string DisplayName,
    string SourceColumn,
    string DataType,
    string FieldKind,
    string? Synonyms,
    string? Description)
{
    public bool IsDimension => FieldKind == "Dimension";
}

public sealed record MeasureMetadata(
    string MeasureKey,
    string DisplayName,
    string Expression,
    string? RequiredFieldKeys,
    string Format,
    string BusinessDefinition,
    string? Synonyms,
    string? ApprovedBy)
{
    public IEnumerable<string> RequiredFields =>
        (RequiredFieldKeys ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

public sealed record DatasetMetadata
{
    public required int DatasetId { get; init; }
    public required int ApplicationId { get; init; }
    public required string ApplicationKey { get; init; }
    public required string DatasetKey { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required string SourceSchema { get; init; }
    public required string SourceObject { get; init; }
    public string? DefaultDateFieldKey { get; init; }
    public int MaxRows { get; init; } = 10000;
    public required IReadOnlyDictionary<string, FieldMetadata> Fields { get; init; }
    public required IReadOnlyDictionary<string, MeasureMetadata> Measures { get; init; }
}

public sealed record UserAccessRow(
    string UserPrincipalName,
    int ApplicationId,
    string ApplicationKey,
    int? DatasetId,
    bool UnrestrictedRows,
    bool CanExport,
    bool CanShare,
    string ShareScope,
    bool CanUseAI);

public sealed record RowSecurityRule(string FieldKey, IReadOnlyList<string> Values, string? Description);

public sealed record ReportSummary(int ReportId, string ApplicationKey, string DatasetKey, string Name, string? Description, string OwnerUpn, bool IsStandard, DateTime ModifiedOn);

public sealed record ReportDetail(int ReportId, string ApplicationKey, string DatasetKey, string Name, string? Description, string OwnerUpn, bool IsStandard, JsonElement Definition);

public sealed record DashboardSummary(int DashboardId, string ApplicationKey, string Name, string? Description, string OwnerUpn, bool IsStandard);

public sealed record WidgetLayout(int X, int Y, int W, int H);

public sealed record WidgetDetail(int WidgetId, string WidgetType, string Title, JsonElement Config, WidgetLayout Layout);

public sealed record DashboardDetail(
    int DashboardId,
    string ApplicationKey,
    string Name,
    string? Description,
    string OwnerUpn,
    bool IsStandard,
    JsonElement Filters,
    IReadOnlyList<WidgetDetail> Widgets);

public sealed record SubscriptionRow(int SubscriptionId, int ReportId, string OwnerUpn, string CronExpression, string Format, string RecipientsJson, DateTime? LastRunOn);
