using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SAIL.Insights.Api.Domain;
using SAIL.Insights.Api.Metadata;
using SAIL.Insights.Api.Security;
using SAIL.Insights.Api.Semantic;
using SAIL.Insights.Api.Services;

namespace SAIL.Insights.Api.Controllers;

public sealed class ReportsController(ISecurityService security, IMetadataRepository metadata, QueryService queries)
    : ApiControllerBase(security)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Standard reports, the user's own reports and reports shared with them.</summary>
    [HttpGet("api/applications/{applicationKey}/reports")]
    public async Task<IActionResult> List(string applicationKey, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        if (!await Security.HasApplicationAccessAsync(user, applicationKey, ct))
            throw new AccessDeniedException("You do not have access to this application.");
        return Ok(await metadata.GetReportsAsync(applicationKey, user.UserPrincipalName, ct));
    }

    [HttpGet("api/reports/{reportId:int}")]
    public async Task<IActionResult> Get(int reportId, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        var report = await metadata.GetReportAsync(reportId, ct);
        if (report is null) return NotFound();
        await EnsureCanOpenAsync(user, report, ct);
        return Ok(report);
    }

    public sealed record SaveReportRequest(string Name, string? Description, JsonElement Definition);

    /// <summary>Saves a personal report. The definition is validated against the owner's security before saving.</summary>
    [HttpPost("api/reports")]
    public async Task<IActionResult> Create([FromBody] SaveReportRequest request, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Length > 200)
            throw new QueryValidationException("Report name is required (max 200 characters).");

        var query = request.Definition.TryGetProperty("query", out var q)
            ? q.Deserialize<QueryRequest>(Json)
            : null;
        if (query is null) throw new QueryValidationException("Report definition must contain a query.");

        var (dataset, sec) = await queries.ResolveAsync(user, query.DatasetKey, ct);
        SemanticQueryCompiler.Compile(dataset, sec, query); // throws if invalid or not permitted

        var id = await metadata.CreateReportAsync(dataset.ApplicationId, dataset.DatasetId, request.Name.Trim(),
            request.Description, user.UserPrincipalName, request.Definition.GetRawText(), ct);
        await metadata.WriteAuditAsync(user.UserPrincipalName, "ReportSave", dataset.DatasetKey, $"{{\"reportId\":{id}}}", ct);
        return CreatedAtAction(nameof(Get), new { reportId = id }, new { reportId = id });
    }

    private async Task EnsureCanOpenAsync(UserContext user, ReportDetail report, CancellationToken ct)
    {
        if (!await Security.HasApplicationAccessAsync(user, report.ApplicationKey, ct))
            throw new AccessDeniedException("You do not have access to this application.");
        var visible = report.IsStandard
                      || report.OwnerUpn == user.UserPrincipalName
                      || await metadata.IsReportSharedWithAsync(report.ReportId, user.UserPrincipalName, ct);
        if (!visible) throw new AccessDeniedException("This report has not been shared with you.");
        // Data inside the report is still filtered by the viewer's own security when it is run.
    }
}
