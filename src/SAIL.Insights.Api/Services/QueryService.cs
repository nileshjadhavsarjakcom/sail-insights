using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using SAIL.Insights.Api.Domain;
using SAIL.Insights.Api.Metadata;
using SAIL.Insights.Api.Security;
using SAIL.Insights.Api.Semantic;

namespace SAIL.Insights.Api.Services;

/// <summary>
/// The single entry point for reading business data. Reports, dashboards, exports,
/// subscriptions and Jennifer all go through here, so the same security applies everywhere.
/// </summary>
public sealed class QueryService(
    IMetadataRepository metadata,
    ISecurityService security,
    IQueryExecutor executor,
    IDistributedCache cache,
    IConfiguration configuration,
    ILogger<QueryService> logger)
{
    private static readonly JsonSerializerOptions CacheJson = new(JsonSerializerDefaults.Web);
    private readonly TimeSpan _cacheDuration = TimeSpan.FromSeconds(configuration.GetValue("Query:CacheSeconds", 300));

    public async Task<(DatasetMetadata Dataset, DatasetSecurity Security)> ResolveAsync(UserContext user, string datasetKey, CancellationToken ct)
    {
        var dataset = await metadata.GetDatasetAsync(datasetKey, ct)
                      ?? throw new QueryValidationException($"Unknown dataset '{datasetKey}'.");
        var datasetSecurity = await security.GetDatasetSecurityAsync(user, dataset, ct);
        if (!datasetSecurity.HasAccess)
            throw new AccessDeniedException($"You do not have access to the dataset '{dataset.Name}'.");
        return (dataset, datasetSecurity);
    }

    public async Task<QueryResult> ExecuteAsync(UserContext user, QueryRequest request, string origin, CancellationToken ct)
    {
        DatasetMetadata dataset;
        DatasetSecurity datasetSecurity;
        CompiledQuery compiled;
        try
        {
            (dataset, datasetSecurity) = await ResolveAsync(user, request.DatasetKey, ct);
            compiled = SemanticQueryCompiler.Compile(dataset, datasetSecurity, request);
        }
        catch (AccessDeniedException ex)
        {
            await AuditAsync(user, "AccessDenied", request.DatasetKey, new { origin, request, reason = ex.Message }, ct);
            throw;
        }

        // Row security is part of the SQL parameters, so users with different rights never share a cache entry.
        var cacheKey = CacheKey(compiled);
        var cached = await cache.GetStringAsync(cacheKey, ct);
        List<Dictionary<string, object?>> rows;
        var fromCache = cached is not null;
        if (cached is not null)
        {
            rows = JsonSerializer.Deserialize<List<Dictionary<string, object?>>>(cached, CacheJson) ?? [];
        }
        else
        {
            rows = (await executor.ExecuteAsync(compiled, ct)).ToList();
            await cache.SetStringAsync(cacheKey, JsonSerializer.Serialize(rows, CacheJson),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = _cacheDuration }, ct);
        }

        var truncated = rows.Count > compiled.Limit;
        if (truncated) rows = rows.Take(compiled.Limit).ToList();

        await AuditAsync(user, "Query", dataset.DatasetKey,
            new { origin, request.Dimensions, request.Measures, request.Filters, rows = rows.Count, fromCache }, ct);

        return new QueryResult
        {
            Columns = compiled.Columns,
            Rows = rows,
            RowCount = rows.Count,
            Truncated = truncated,
            Security = compiled.Security,
            AppliedFilters = request.Filters,
            MeasureDefinitions = compiled.MeasureDefinitions,
            FromCache = fromCache,
        };
    }

    private async Task AuditAsync(UserContext user, string action, string datasetKey, object detail, CancellationToken ct)
    {
        try
        {
            await metadata.WriteAuditAsync(user.UserPrincipalName, action, datasetKey, JsonSerializer.Serialize(detail, CacheJson), ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to write audit log for {User}", user.UserPrincipalName);
        }
    }

    private static string CacheKey(CompiledQuery compiled)
    {
        var material = compiled.Sql + "|" + JsonSerializer.Serialize(compiled.Parameters.OrderBy(p => p.Key, StringComparer.Ordinal), CacheJson);
        return "sail:q:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(material)));
    }
}
