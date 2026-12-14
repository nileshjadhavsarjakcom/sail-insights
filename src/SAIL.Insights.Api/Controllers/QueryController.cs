using Microsoft.AspNetCore.Mvc;
using SAIL.Insights.Api.Domain;
using SAIL.Insights.Api.Security;
using SAIL.Insights.Api.Services;

namespace SAIL.Insights.Api.Controllers;

[Route("api/query")]
public sealed class QueryController(ISecurityService security, QueryService queries) : ApiControllerBase(security)
{
    /// <summary>Runs a semantic query under the caller's row, column and measure security.</summary>
    [HttpPost]
    public async Task<ActionResult<QueryResult>> Run([FromBody] QueryRequest request,
        [FromHeader(Name = "X-SAIL-Origin")] string? origin, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        return await queries.ExecuteAsync(user, request, origin is "ai" ? "ai" : "ui", ct);
    }

    public sealed record ExportRequest(string Title, QueryRequest Query);

    /// <summary>Exports to Excel (ClosedXML). Requires export permission on the application.</summary>
    [HttpPost("export")]
    public async Task<IActionResult> Export([FromBody] ExportRequest request, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        var (_, sec) = await queries.ResolveAsync(user, request.Query.DatasetKey, ct);
        if (!sec.CanExport) throw new AccessDeniedException("You can view this data but are not permitted to download it.");

        var result = await queries.ExecuteAsync(user, request.Query with { Limit = request.Query.Limit ?? 10000 }, "export", ct);
        var bytes = ExcelExportService.Build(request.Title, result, user.DisplayName);
        var fileName = $"{string.Concat(request.Title.Split(Path.GetInvalidFileNameChars()))}-{DateTime.UtcNow:yyyyMMdd}.xlsx";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", fileName);
    }
}
