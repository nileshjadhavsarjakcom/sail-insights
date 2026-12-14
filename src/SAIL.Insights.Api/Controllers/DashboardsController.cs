using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SAIL.Insights.Api.Domain;
using SAIL.Insights.Api.Metadata;
using SAIL.Insights.Api.Security;
using SAIL.Insights.Api.Semantic;
using SAIL.Insights.Api.Services;

namespace SAIL.Insights.Api.Controllers;

public sealed class DashboardsController(ISecurityService security, IMetadataRepository metadata, QueryService queries)
    : ApiControllerBase(security)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly HashSet<string> WidgetTypes = ["kpi", "bar", "line", "pie", "grid", "heatmap", "pivot", "aiInsights", "text"];

    [HttpGet("api/applications/{applicationKey}/dashboards")]
    public async Task<IActionResult> List(string applicationKey, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        await EnsureAppAsync(user, applicationKey, ct);
        return Ok(await metadata.GetDashboardsAsync(applicationKey, user.UserPrincipalName, ct));
    }

    /// <summary>Dashboard JSON (filters, widgets, layout). Widget data is fetched per widget via /api/query.</summary>
    [HttpGet("api/dashboards/{dashboardId:int}")]
    public async Task<IActionResult> Get(int dashboardId, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        var dashboard = await LoadVisibleAsync(user, dashboardId, ct);
        return Ok(dashboard);
    }

    public sealed record CreateDashboardRequest(string ApplicationKey, string Name, string? Description);

    [HttpPost("api/dashboards")]
    public async Task<IActionResult> Create([FromBody] CreateDashboardRequest request, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        await EnsureAppAsync(user, request.ApplicationKey, ct);
        if (string.IsNullOrWhiteSpace(request.Name)) throw new QueryValidationException("Dashboard name is required.");
        var app = (await metadata.GetApplicationsAsync(ct)).Single(a => a.ApplicationKey == request.ApplicationKey);
        var id = await metadata.CreateDashboardAsync(app.ApplicationId, request.Name.Trim(), request.Description, user.UserPrincipalName, ct);
        return CreatedAtAction(nameof(Get), new { dashboardId = id }, new { dashboardId = id });
    }

    public sealed record AddWidgetRequest(string WidgetType, string Title, JsonElement Config, WidgetLayout? Layout);

    /// <summary>Adds a widget (from the widget designer or a Jennifer suggestion) to a dashboard the user owns.</summary>
    [HttpPost("api/dashboards/{dashboardId:int}/widgets")]
    public async Task<IActionResult> AddWidget(int dashboardId, [FromBody] AddWidgetRequest request, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        var dashboard = await LoadVisibleAsync(user, dashboardId, ct);
        if (dashboard.OwnerUpn != user.UserPrincipalName)
            throw new AccessDeniedException("Only the owner can change this dashboard. Save a copy to personalise it.");
        if (!WidgetTypes.Contains(request.WidgetType)) throw new QueryValidationException($"Unknown widget type '{request.WidgetType}'.");

        if (request.Config.TryGetProperty("query", out var q) && q.Deserialize<QueryRequest>(Json) is { } query)
        {
            var (dataset, sec) = await queries.ResolveAsync(user, query.DatasetKey, ct);
            SemanticQueryCompiler.Compile(dataset, sec, query);
        }

        var nextY = dashboard.Widgets.Count == 0 ? 0 : dashboard.Widgets.Max(w => w.Layout.Y + w.Layout.H);
        var layout = request.Layout ?? new WidgetLayout(0, nextY, 6, 4);
        var id = await metadata.AddWidgetAsync(dashboardId, request.WidgetType, request.Title, request.Config.GetRawText(), layout, ct);
        await metadata.WriteAuditAsync(user.UserPrincipalName, "DashboardSave", null, $"{{\"dashboardId\":{dashboardId},\"widgetId\":{id}}}", ct);
        return Ok(new { widgetId = id });
    }

    public sealed record LayoutItem(int WidgetId, int X, int Y, int W, int H);

    [HttpPut("api/dashboards/{dashboardId:int}/layout")]
    public async Task<IActionResult> UpdateLayout(int dashboardId, [FromBody] IReadOnlyList<LayoutItem> items, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        var dashboard = await LoadVisibleAsync(user, dashboardId, ct);
        if (dashboard.OwnerUpn != user.UserPrincipalName)
            throw new AccessDeniedException("Only the owner can change this dashboard.");
        await metadata.UpdateLayoutAsync(dashboardId,
            items.ToDictionary(i => i.WidgetId, i => new WidgetLayout(Math.Max(0, i.X), Math.Max(0, i.Y), Math.Clamp(i.W, 1, 12), Math.Clamp(i.H, 1, 20))), ct);
        return NoContent();
    }

    private async Task<DashboardDetail> LoadVisibleAsync(UserContext user, int dashboardId, CancellationToken ct)
    {
        var dashboard = await metadata.GetDashboardAsync(dashboardId, ct) ?? throw new QueryValidationException("Dashboard not found.");
        await EnsureAppAsync(user, dashboard.ApplicationKey, ct);
        if (!dashboard.IsStandard && dashboard.OwnerUpn != user.UserPrincipalName)
            throw new AccessDeniedException("This dashboard has not been shared with you.");
        return dashboard;
    }

    private async Task EnsureAppAsync(UserContext user, string applicationKey, CancellationToken ct)
    {
        if (!await Security.HasApplicationAccessAsync(user, applicationKey, ct))
            throw new AccessDeniedException("You do not have access to this application.");
    }
}
