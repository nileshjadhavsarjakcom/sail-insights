using SAIL.Insights.Api.Metadata;

namespace SAIL.Insights.Api.Metadata;

/// <summary>Reads and writes the BI_* metadata schema.</summary>
public interface IMetadataRepository
{
    Task<BiUser?> GetUserAsync(string upn, CancellationToken ct);
    Task<IReadOnlyList<BiApplication>> GetApplicationsAsync(CancellationToken ct);
    Task<IReadOnlyList<UserAccessRow>> GetUserAccessAsync(string upn, CancellationToken ct);

    Task<DatasetMetadata?> GetDatasetAsync(string datasetKey, CancellationToken ct);
    Task<IReadOnlyList<DatasetMetadata>> GetDatasetsForApplicationAsync(string applicationKey, CancellationToken ct);

    Task<IReadOnlyList<RowSecurityRule>> GetRowSecurityAsync(string upn, int datasetId, CancellationToken ct);
    Task<IReadOnlyList<string>> GetDeniedKeysAsync(string upn, string roleCode, int datasetId, CancellationToken ct);

    Task<IReadOnlyList<ReportSummary>> GetReportsAsync(string applicationKey, string upn, CancellationToken ct);
    Task<ReportDetail?> GetReportAsync(int reportId, CancellationToken ct);
    Task<bool> IsReportSharedWithAsync(int reportId, string upn, CancellationToken ct);
    Task<int> CreateReportAsync(int applicationId, int datasetId, string name, string? description, string ownerUpn, string definitionJson, CancellationToken ct);

    Task<IReadOnlyList<DashboardSummary>> GetDashboardsAsync(string applicationKey, string upn, CancellationToken ct);
    Task<DashboardDetail?> GetDashboardAsync(int dashboardId, CancellationToken ct);
    Task<int> CreateDashboardAsync(int applicationId, string name, string? description, string ownerUpn, CancellationToken ct);
    Task<int> AddWidgetAsync(int dashboardId, string widgetType, string title, string configJson, WidgetLayout layout, CancellationToken ct);
    Task UpdateLayoutAsync(int dashboardId, IReadOnlyDictionary<int, WidgetLayout> layouts, CancellationToken ct);

    Task<IReadOnlyList<SubscriptionRow>> GetActiveSubscriptionsAsync(CancellationToken ct);
    Task MarkSubscriptionRunAsync(int subscriptionId, DateTime runOnUtc, CancellationToken ct);

    Task WriteAuditAsync(string upn, string action, string? datasetKey, string? detail, CancellationToken ct);
    Task<long> WriteAiQueryLogAsync(Guid? conversationId, string upn, string question, string? structuredQuery, string outcome, string? detail, int? rowCount, CancellationToken ct);
}
