using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SAIL.Insights.Api.Domain;
using SAIL.Insights.Api.Metadata;
using SAIL.Insights.Api.Security;

namespace SAIL.Insights.Api.Controllers;

/// <summary>
/// Gateway to Jennifer (Python AI service).
///
/// The caller's identity is forwarded so that the AI service calls back into this API
/// (/api/datasets, /api/query) as the user. The AI service holds no database credentials
/// and cannot see anything the user could not see in a report.
/// </summary>
[Route("api/ai")]
public sealed class AiController(
    ISecurityService security,
    IMetadataRepository metadata,
    IHttpClientFactory httpClientFactory,
    IWebHostEnvironment environment,
    ILogger<AiController> logger) : ApiControllerBase(security)
{
    public sealed record AskRequest(string Question, string ApplicationKey, string? DatasetKey, Guid? ConversationId);

    [HttpPost("ask")]
    public async Task<IActionResult> Ask([FromBody] AskRequest request, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        if (string.IsNullOrWhiteSpace(request.Question) || request.Question.Length > 2000)
            throw new QueryValidationException("Please ask a question (max 2000 characters).");

        var access = (await Security.GetApplicationAccessAsync(user, ct)).Where(a => a.ApplicationKey == request.ApplicationKey).ToList();
        if (access.Count == 0) throw new AccessDeniedException("You do not have access to this application.");
        if (!access.Any(a => a.CanUseAI)) throw new AccessDeniedException("Jennifer is not enabled for you in this application.");

        var client = httpClientFactory.CreateClient("jennifer");
        using var message = new HttpRequestMessage(HttpMethod.Post, "v1/ask")
        {
            Content = JsonContent.Create(new
            {
                question = request.Question,
                applicationKey = request.ApplicationKey,
                datasetKey = request.DatasetKey,
                conversationId = request.ConversationId,
            }),
        };
        ForwardIdentity(message);

        JsonElement body;
        try
        {
            using var response = await client.SendAsync(message, ct);
            body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            if (!response.IsSuccessStatusCode)
            {
                await LogAsync(user, request, null, "Error", body.ToString(), null, ct);
                return StatusCode(StatusCodes.Status502BadGateway, new { title = "Jennifer is unavailable right now." });
            }
        }
        catch (HttpRequestException ex)
        {
            logger.LogError(ex, "Jennifer AI service call failed");
            await LogAsync(user, request, null, "Error", ex.Message, null, ct);
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { title = "Jennifer is unavailable right now." });
        }

        var outcome = body.TryGetProperty("outcome", out var o) ? o.GetString() ?? "answered" : "answered";
        var plan = body.TryGetProperty("plan", out var p) && p.ValueKind == JsonValueKind.Object ? p.GetRawText() : null;
        int? rows = body.TryGetProperty("result", out var r) && r.ValueKind == JsonValueKind.Object && r.TryGetProperty("rowCount", out var rc)
            ? rc.GetInt32() : null;
        var logId = await LogAsync(user, request, plan, Capitalise(outcome), null, rows, ct);

        return Ok(new { logId, response = body });
    }

    private void ForwardIdentity(HttpRequestMessage message)
    {
        if (AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var auth))
            message.Headers.Authorization = auth;
        if (environment.IsDevelopment() && Request.Headers.TryGetValue(DevelopmentAuthHandler.HeaderName, out var devUser))
            message.Headers.TryAddWithoutValidation(DevelopmentAuthHandler.HeaderName, devUser.ToString());
    }

    private async Task<long?> LogAsync(UserContext user, AskRequest request, string? plan, string outcome, string? detail, int? rows, CancellationToken ct)
    {
        try
        {
            return await metadata.WriteAiQueryLogAsync(request.ConversationId, user.UserPrincipalName, request.Question, plan, outcome,
                detail is { Length: > 2000 } ? detail[..2000] : detail, rows, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to write AI query log");
            return null;
        }
    }

    private static string Capitalise(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
