using System.Text.Json;
using Quartz;
using SAIL.Insights.Api.Domain;
using SAIL.Insights.Api.Metadata;
using SAIL.Insights.Api.Security;
using SAIL.Insights.Api.Services;

namespace SAIL.Insights.Api.Jobs;

/// <summary>
/// Runs due report subscriptions. Each report is executed under the subscription OWNER's
/// security, exactly as if they opened it, so scheduled delivery can never leak data.
/// Email delivery is a placeholder (logged) in this starter.
/// </summary>
[DisallowConcurrentExecution]
public sealed class SubscriptionDispatchJob(
    IMetadataRepository metadata,
    ISecurityService security,
    QueryService queries,
    ILogger<SubscriptionDispatchJob> logger) : IJob
{
    public static readonly JobKey Key = new("subscription-dispatch");
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async ValueTask Execute(IJobExecutionContext context, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;

        foreach (var sub in await metadata.GetActiveSubscriptionsAsync(ct))
        {
            try
            {
                if (!IsDue(sub, now)) continue;

                var report = await metadata.GetReportAsync(sub.ReportId, ct);
                var query = report?.Definition.GetProperty("query").Deserialize<QueryRequest>(Json);
                if (report is null || query is null) continue;

                var owner = await security.GetUserAsync(sub.OwnerUpn, ct);
                var (_, sec) = await queries.ResolveAsync(owner, query.DatasetKey, ct);
                if (!sec.CanExport)
                {
                    logger.LogWarning("Subscription {Id} skipped: {Owner} lacks export permission", sub.SubscriptionId, sub.OwnerUpn);
                    continue;
                }

                var result = await queries.ExecuteAsync(owner, query, "subscription", ct);
                var file = ExcelExportService.Build(report.Name, result, owner.DisplayName);

                // TODO: deliver via Microsoft Graph / SMTP to RecipientsJson (restricted to the owner's sharing scope).
                logger.LogInformation("Subscription {Id}: built {Bytes} bytes for report {Report} ({Rows} rows)",
                    sub.SubscriptionId, file.Length, report.Name, result.RowCount);

                await metadata.MarkSubscriptionRunAsync(sub.SubscriptionId, now.UtcDateTime, ct);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Subscription {Id} failed", sub.SubscriptionId);
            }
        }
    }

    private static bool IsDue(SubscriptionRow sub, DateTimeOffset now)
    {
        if (!CronExpression.TryParse(sub.CronExpression, out var parsed) || parsed is null) return false;
        var cron = parsed.WithTimeZone(TimeZoneInfo.Utc);
        var from = sub.LastRunOn is { } last ? new DateTimeOffset(DateTime.SpecifyKind(last, DateTimeKind.Utc)) : now.AddDays(-1);
        var next = cron.GetNextValidTimeAfter(from);
        return next is not null && next <= now;
    }
}
