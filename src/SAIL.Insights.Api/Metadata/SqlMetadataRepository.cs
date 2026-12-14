using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Memory;

namespace SAIL.Insights.Api.Metadata;

public sealed partial class SqlMetadataRepository(IConfiguration configuration, IMemoryCache cache) : IMetadataRepository
{
    private static readonly TimeSpan DatasetCacheDuration = TimeSpan.FromMinutes(5);

    private readonly string _connectionString = configuration.GetConnectionString("Metadata")
        ?? throw new InvalidOperationException("ConnectionStrings:Metadata is not configured.");

    private SqlConnection Open() => new(_connectionString);

    public async Task<BiUser?> GetUserAsync(string upn, CancellationToken ct)
    {
        await using var db = Open();
        return await db.QuerySingleOrDefaultAsync<BiUser>(new CommandDefinition(
            """
            SELECT UserId, UserPrincipalName, DisplayName, RoleCode, Department
            FROM bi.BI_User WHERE UserPrincipalName = @upn AND IsActive = 1
            """, new { upn }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<BiApplication>> GetApplicationsAsync(CancellationToken ct)
    {
        await using var db = Open();
        var rows = await db.QueryAsync<BiApplication>(new CommandDefinition(
            """
            SELECT ApplicationId, ApplicationKey, Name, Description, Icon, SortOrder
            FROM bi.BI_Application WHERE IsActive = 1 ORDER BY SortOrder
            """, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<UserAccessRow>> GetUserAccessAsync(string upn, CancellationToken ct)
    {
        await using var db = Open();
        var rows = await db.QueryAsync<UserAccessRow>(new CommandDefinition(
            """
            SELECT ua.UserPrincipalName, ua.ApplicationId, a.ApplicationKey, ua.DatasetId,
                   ua.UnrestrictedRows, ua.CanExport, ua.CanShare, ua.ShareScope, ua.CanUseAI
            FROM bi.BI_UserAccess ua
            JOIN bi.BI_Application a ON a.ApplicationId = ua.ApplicationId AND a.IsActive = 1
            WHERE ua.UserPrincipalName = @upn
            """, new { upn }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<DatasetMetadata?> GetDatasetAsync(string datasetKey, CancellationToken ct)
    {
        var cacheKey = $"dataset:{datasetKey}";
        if (cache.TryGetValue(cacheKey, out DatasetMetadata? cached)) return cached;

        await using var db = Open();
        var header = await db.QuerySingleOrDefaultAsync<DatasetHeader>(new CommandDefinition(
            """
            SELECT d.DatasetId, d.ApplicationId, a.ApplicationKey, d.DatasetKey, d.Name, d.Description,
                   d.SourceSchema, d.SourceObject, d.DefaultDateFieldKey, d.MaxRows
            FROM bi.BI_Dataset d JOIN bi.BI_Application a ON a.ApplicationId = d.ApplicationId
            WHERE d.DatasetKey = @datasetKey AND d.IsActive = 1
            """, new { datasetKey }, cancellationToken: ct));
        if (header is null) return null;

        var dataset = await LoadDatasetAsync(db, header, ct);
        cache.Set(cacheKey, dataset, DatasetCacheDuration);
        return dataset;
    }

    public async Task<IReadOnlyList<DatasetMetadata>> GetDatasetsForApplicationAsync(string applicationKey, CancellationToken ct)
    {
        await using var db = Open();
        var keys = await db.QueryAsync<string>(new CommandDefinition(
            """
            SELECT d.DatasetKey FROM bi.BI_Dataset d
            JOIN bi.BI_Application a ON a.ApplicationId = d.ApplicationId
            WHERE a.ApplicationKey = @applicationKey AND d.IsActive = 1
            ORDER BY d.Name
            """, new { applicationKey }, cancellationToken: ct));

        var result = new List<DatasetMetadata>();
        foreach (var key in keys)
        {
            var ds = await GetDatasetAsync(key, ct);
            if (ds is not null) result.Add(ds);
        }
        return result;
    }

    private static async Task<DatasetMetadata> LoadDatasetAsync(SqlConnection db, DatasetHeader h, CancellationToken ct)
    {
        var fields = (await db.QueryAsync<FieldMetadata>(new CommandDefinition(
            """
            SELECT FieldKey, DisplayName, SourceColumn, DataType, FieldKind, Synonyms, Description
            FROM bi.BI_DatasetField WHERE DatasetId = @id ORDER BY SortOrder
            """, new { id = h.DatasetId }, cancellationToken: ct))).AsList();

        var measures = (await db.QueryAsync<MeasureMetadata>(new CommandDefinition(
            """
            SELECT MeasureKey, DisplayName, Expression, RequiredFieldKeys, Format, BusinessDefinition, Synonyms, ApprovedBy
            FROM bi.BI_Measure WHERE DatasetId = @id ORDER BY SortOrder
            """, new { id = h.DatasetId }, cancellationToken: ct))).AsList();

        // Defence in depth: metadata identifiers must be plain identifiers even though only
        // administrators can author them. The compiler quotes them as well.
        EnsureIdentifier(h.SourceSchema);
        EnsureIdentifier(h.SourceObject);
        foreach (var f in fields) { EnsureIdentifier(f.SourceColumn); EnsureKey(f.FieldKey); }
        foreach (var m in measures)
        {
            EnsureKey(m.MeasureKey);
            if (m.Expression.Contains(';') || m.Expression.Contains("--") || m.Expression.Contains("/*"))
                throw new InvalidOperationException($"Measure '{m.MeasureKey}' has an invalid expression.");
        }

        // Keys are compared case-sensitively everywhere; the ordered list preserves SortOrder.
        return new DatasetMetadata
        {
            DatasetId = h.DatasetId,
            ApplicationId = h.ApplicationId,
            ApplicationKey = h.ApplicationKey,
            DatasetKey = h.DatasetKey,
            Name = h.Name,
            Description = h.Description,
            SourceSchema = h.SourceSchema,
            SourceObject = h.SourceObject,
            DefaultDateFieldKey = h.DefaultDateFieldKey,
            MaxRows = h.MaxRows,
            Fields = fields.ToOrderedDictionary(f => f.FieldKey),
            Measures = measures.ToOrderedDictionary(m => m.MeasureKey),
        };
    }

    public async Task<IReadOnlyList<RowSecurityRule>> GetRowSecurityAsync(string upn, int datasetId, CancellationToken ct)
    {
        await using var db = Open();
        var rows = await db.QueryAsync<(string FieldKey, string ValuesJson, string? Description)>(new CommandDefinition(
            """
            SELECT FieldKey, ValuesJson, Description FROM bi.BI_RowSecurity
            WHERE UserPrincipalName = @upn AND DatasetId = @datasetId
            """, new { upn, datasetId }, cancellationToken: ct));
        return rows.Select(r => new RowSecurityRule(
            r.FieldKey,
            JsonSerializer.Deserialize<List<string>>(r.ValuesJson) ?? [],
            r.Description)).ToList();
    }

    public async Task<IReadOnlyList<string>> GetDeniedKeysAsync(string upn, string roleCode, int datasetId, CancellationToken ct)
    {
        await using var db = Open();
        var rows = await db.QueryAsync<string>(new CommandDefinition(
            """
            SELECT DISTINCT TargetKey FROM bi.BI_FieldSecurity
            WHERE DatasetId = @datasetId AND Access = 'Deny'
              AND ((PrincipalType = 'User' AND PrincipalId = @upn) OR (PrincipalType = 'Role' AND PrincipalId = @roleCode))
            """, new { upn, roleCode, datasetId }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<IReadOnlyList<ReportSummary>> GetReportsAsync(string applicationKey, string upn, CancellationToken ct)
    {
        await using var db = Open();
        var rows = await db.QueryAsync<ReportSummary>(new CommandDefinition(
            """
            SELECT r.ReportId, a.ApplicationKey, d.DatasetKey, r.Name, r.Description, r.OwnerUpn, r.IsStandard, r.ModifiedOn
            FROM bi.BI_Report r
            JOIN bi.BI_Application a ON a.ApplicationId = r.ApplicationId
            JOIN bi.BI_Dataset d ON d.DatasetId = r.DatasetId
            WHERE a.ApplicationKey = @applicationKey
              AND (r.IsStandard = 1 OR r.OwnerUpn = @upn
                   OR EXISTS (SELECT 1 FROM bi.BI_ReportShare s WHERE s.ReportId = r.ReportId AND s.SharedWithUpn = @upn))
            ORDER BY r.IsStandard DESC, r.Name
            """, new { applicationKey, upn }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<ReportDetail?> GetReportAsync(int reportId, CancellationToken ct)
    {
        await using var db = Open();
        var row = await db.QuerySingleOrDefaultAsync<ReportRow>(new CommandDefinition(
            """
            SELECT r.ReportId, a.ApplicationKey, d.DatasetKey, r.Name, r.Description, r.OwnerUpn, r.IsStandard, r.Definition
            FROM bi.BI_Report r
            JOIN bi.BI_Application a ON a.ApplicationId = r.ApplicationId
            JOIN bi.BI_Dataset d ON d.DatasetId = r.DatasetId
            WHERE r.ReportId = @reportId
            """, new { reportId }, cancellationToken: ct));
        return row is null ? null : new ReportDetail(row.ReportId, row.ApplicationKey, row.DatasetKey, row.Name, row.Description,
            row.OwnerUpn, row.IsStandard, ParseJson(row.Definition));
    }

    public async Task<bool> IsReportSharedWithAsync(int reportId, string upn, CancellationToken ct)
    {
        await using var db = Open();
        return await db.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(1) FROM bi.BI_ReportShare WHERE ReportId = @reportId AND SharedWithUpn = @upn",
            new { reportId, upn }, cancellationToken: ct)) > 0;
    }

    public async Task<int> CreateReportAsync(int applicationId, int datasetId, string name, string? description, string ownerUpn, string definitionJson, CancellationToken ct)
    {
        await using var db = Open();
        return await db.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT bi.BI_Report (ApplicationId, DatasetId, Name, Description, OwnerUpn, IsStandard, Definition)
            OUTPUT INSERTED.ReportId
            VALUES (@applicationId, @datasetId, @name, @description, @ownerUpn, 0, @definitionJson)
            """, new { applicationId, datasetId, name, description, ownerUpn, definitionJson }, cancellationToken: ct));
    }

    public async Task<IReadOnlyList<DashboardSummary>> GetDashboardsAsync(string applicationKey, string upn, CancellationToken ct)
    {
        await using var db = Open();
        var rows = await db.QueryAsync<DashboardSummary>(new CommandDefinition(
            """
            SELECT d.DashboardId, a.ApplicationKey, d.Name, d.Description, d.OwnerUpn, d.IsStandard
            FROM bi.BI_Dashboard d JOIN bi.BI_Application a ON a.ApplicationId = d.ApplicationId
            WHERE a.ApplicationKey = @applicationKey AND (d.IsStandard = 1 OR d.OwnerUpn = @upn)
            ORDER BY d.IsStandard DESC, d.Name
            """, new { applicationKey, upn }, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task<DashboardDetail?> GetDashboardAsync(int dashboardId, CancellationToken ct)
    {
        await using var db = Open();
        var d = await db.QuerySingleOrDefaultAsync<DashboardRow>(new CommandDefinition(
            """
            SELECT d.DashboardId, a.ApplicationKey, d.Name, d.Description, d.OwnerUpn, d.IsStandard, d.FiltersJson
            FROM bi.BI_Dashboard d JOIN bi.BI_Application a ON a.ApplicationId = d.ApplicationId
            WHERE d.DashboardId = @dashboardId
            """, new { dashboardId }, cancellationToken: ct));
        if (d is null) return null;

        var widgets = await db.QueryAsync<WidgetRow>(new CommandDefinition(
            """
            SELECT w.WidgetId, w.WidgetType, w.Title, w.Config,
                   COALESCE(l.X, 0) AS X, COALESCE(l.Y, 0) AS Y, COALESCE(l.W, 4) AS W, COALESCE(l.H, 4) AS H
            FROM bi.BI_Widget w
            LEFT JOIN bi.BI_WidgetLayout l ON l.WidgetId = w.WidgetId AND l.Breakpoint = 'lg'
            WHERE w.DashboardId = @dashboardId
            ORDER BY l.Y, l.X
            """, new { dashboardId }, cancellationToken: ct));

        return new DashboardDetail(d.DashboardId, d.ApplicationKey, d.Name, d.Description, d.OwnerUpn, d.IsStandard,
            ParseJson(d.FiltersJson),
            widgets.Select(w => new WidgetDetail(w.WidgetId, w.WidgetType, w.Title, ParseJson(w.Config), new WidgetLayout(w.X, w.Y, w.W, w.H))).ToList());
    }

    public async Task<int> CreateDashboardAsync(int applicationId, string name, string? description, string ownerUpn, CancellationToken ct)
    {
        await using var db = Open();
        return await db.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT bi.BI_Dashboard (ApplicationId, Name, Description, OwnerUpn, IsStandard)
            OUTPUT INSERTED.DashboardId VALUES (@applicationId, @name, @description, @ownerUpn, 0)
            """, new { applicationId, name, description, ownerUpn }, cancellationToken: ct));
    }

    public async Task<int> AddWidgetAsync(int dashboardId, string widgetType, string title, string configJson, WidgetLayout layout, CancellationToken ct)
    {
        await using var db = Open();
        await db.OpenAsync(ct);
        await using var tx = db.BeginTransaction();
        var widgetId = await db.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            INSERT bi.BI_Widget (DashboardId, WidgetType, Title, Config)
            OUTPUT INSERTED.WidgetId VALUES (@dashboardId, @widgetType, @title, @configJson)
            """, new { dashboardId, widgetType, title, configJson }, tx, cancellationToken: ct));
        await db.ExecuteAsync(new CommandDefinition(
            "INSERT bi.BI_WidgetLayout (WidgetId, Breakpoint, X, Y, W, H) VALUES (@widgetId, 'lg', @X, @Y, @W, @H)",
            new { widgetId, layout.X, layout.Y, layout.W, layout.H }, tx, cancellationToken: ct));
        await db.ExecuteAsync(new CommandDefinition(
            "UPDATE bi.BI_Dashboard SET ModifiedOn = SYSUTCDATETIME() WHERE DashboardId = @dashboardId",
            new { dashboardId }, tx, cancellationToken: ct));
        await tx.CommitAsync(ct);
        return widgetId;
    }

    public async Task UpdateLayoutAsync(int dashboardId, IReadOnlyDictionary<int, WidgetLayout> layouts, CancellationToken ct)
    {
        await using var db = Open();
        await db.OpenAsync(ct);
        await using var tx = db.BeginTransaction();
        foreach (var (widgetId, l) in layouts)
        {
            // The join to BI_Widget guarantees a caller can only move widgets of this dashboard.
            await db.ExecuteAsync(new CommandDefinition(
                """
                UPDATE l SET X = @X, Y = @Y, W = @W, H = @H
                FROM bi.BI_WidgetLayout l JOIN bi.BI_Widget w ON w.WidgetId = l.WidgetId
                WHERE l.WidgetId = @widgetId AND l.Breakpoint = 'lg' AND w.DashboardId = @dashboardId
                """, new { widgetId, dashboardId, l.X, l.Y, l.W, l.H }, tx, cancellationToken: ct));
        }
        await db.ExecuteAsync(new CommandDefinition(
            "UPDATE bi.BI_Dashboard SET ModifiedOn = SYSUTCDATETIME() WHERE DashboardId = @dashboardId",
            new { dashboardId }, tx, cancellationToken: ct));
        await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<SubscriptionRow>> GetActiveSubscriptionsAsync(CancellationToken ct)
    {
        await using var db = Open();
        var rows = await db.QueryAsync<SubscriptionRow>(new CommandDefinition(
            """
            SELECT SubscriptionId, ReportId, OwnerUpn, CronExpression, Format, RecipientsJson, LastRunOn
            FROM bi.BI_Subscription WHERE IsActive = 1
            """, cancellationToken: ct));
        return rows.AsList();
    }

    public async Task MarkSubscriptionRunAsync(int subscriptionId, DateTime runOnUtc, CancellationToken ct)
    {
        await using var db = Open();
        await db.ExecuteAsync(new CommandDefinition(
            "UPDATE bi.BI_Subscription SET LastRunOn = @runOnUtc WHERE SubscriptionId = @subscriptionId",
            new { subscriptionId, runOnUtc }, cancellationToken: ct));
    }

    public async Task WriteAuditAsync(string upn, string action, string? datasetKey, string? detail, CancellationToken ct)
    {
        await using var db = Open();
        await db.ExecuteAsync(new CommandDefinition(
            "INSERT bi.BI_AuditLog (UserPrincipalName, Action, DatasetKey, Detail) VALUES (@upn, @action, @datasetKey, @detail)",
            new { upn, action, datasetKey, detail }, cancellationToken: ct));
    }

    public async Task<long> WriteAiQueryLogAsync(Guid? conversationId, string upn, string question, string? structuredQuery, string outcome, string? detail, int? rowCount, CancellationToken ct)
    {
        await using var db = Open();
        return await db.ExecuteScalarAsync<long>(new CommandDefinition(
            """
            INSERT bi.BI_AIQueryLog (ConversationId, UserPrincipalName, Question, StructuredQuery, Outcome, Detail, ResultRowCount)
            OUTPUT INSERTED.AIQueryLogId
            VALUES (@conversationId, @upn, @question, @structuredQuery, @outcome, @detail, @rowCount)
            """, new { conversationId, upn, question, structuredQuery, outcome, detail, rowCount }, cancellationToken: ct));
    }

    private static JsonElement ParseJson(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static void EnsureIdentifier(string value)
    {
        if (!IdentifierRegex().IsMatch(value)) throw new InvalidOperationException($"Invalid SQL identifier in metadata: '{value}'.");
    }

    private static void EnsureKey(string value)
    {
        if (!KeyRegex().IsMatch(value)) throw new InvalidOperationException($"Invalid metadata key: '{value}'.");
    }

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]{0,127}$")]
    private static partial Regex IdentifierRegex();

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9_]{0,99}$")]
    private static partial Regex KeyRegex();

    private sealed record DatasetHeader(int DatasetId, int ApplicationId, string ApplicationKey, string DatasetKey, string Name,
        string? Description, string SourceSchema, string SourceObject, string? DefaultDateFieldKey, int MaxRows);

    private sealed record ReportRow(int ReportId, string ApplicationKey, string DatasetKey, string Name, string? Description,
        string OwnerUpn, bool IsStandard, string Definition);

    private sealed record DashboardRow(int DashboardId, string ApplicationKey, string Name, string? Description,
        string OwnerUpn, bool IsStandard, string FiltersJson);

    private sealed record WidgetRow(int WidgetId, string WidgetType, string Title, string Config, int X, int Y, int W, int H);
}

internal static class OrderedDictionaryExtensions
{
    public static IReadOnlyDictionary<string, T> ToOrderedDictionary<T>(this IEnumerable<T> items, Func<T, string> key)
    {
        var dict = new OrderedDictionary<string, T>(StringComparer.Ordinal);
        foreach (var item in items) dict.Add(key(item), item);
        return dict;
    }
}
