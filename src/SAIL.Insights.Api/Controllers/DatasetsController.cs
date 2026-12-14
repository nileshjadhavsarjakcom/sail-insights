using Microsoft.AspNetCore.Mvc;
using SAIL.Insights.Api.Domain;
using SAIL.Insights.Api.Metadata;
using SAIL.Insights.Api.Security;
using SAIL.Insights.Api.Services;

namespace SAIL.Insights.Api.Controllers;

public sealed class DatasetsController(ISecurityService security, IMetadataRepository metadata, QueryService queries)
    : ApiControllerBase(security)
{
    /// <summary>Datasets of an application the user can access.</summary>
    [HttpGet("api/applications/{applicationKey}/datasets")]
    public async Task<IActionResult> List(string applicationKey, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        var result = new List<object>();
        foreach (var dataset in await metadata.GetDatasetsForApplicationAsync(applicationKey, ct))
        {
            var sec = await Security.GetDatasetSecurityAsync(user, dataset, ct);
            if (sec.HasAccess) result.Add(new { dataset.DatasetKey, dataset.Name, dataset.Description });
        }
        return Ok(result);
    }

    /// <summary>
    /// The user's catalogue of a dataset: only fields and measures they are allowed to use.
    /// The React report builder and Jennifer both plan queries from this catalogue.
    /// </summary>
    [HttpGet("api/datasets/{datasetKey}")]
    public async Task<IActionResult> Get(string datasetKey, CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        var (dataset, sec) = await queries.ResolveAsync(user, datasetKey, ct);
        return Ok(BuildCatalogue(dataset, sec));
    }

    internal static object BuildCatalogue(DatasetMetadata dataset, DatasetSecurity sec) => new
    {
        dataset.DatasetKey,
        dataset.Name,
        dataset.Description,
        dataset.ApplicationKey,
        dataset.DefaultDateFieldKey,
        Fields = dataset.Fields.Values
            .Where(f => f.IsDimension && !sec.IsRestricted(f.FieldKey))
            .Select(f => new { key = f.FieldKey, label = f.DisplayName, f.DataType, synonyms = Split(f.Synonyms), f.Description }),
        Measures = dataset.Measures.Values
            .Where(m => !sec.IsRestricted(m.MeasureKey))
            .Select(m => new { key = m.MeasureKey, label = m.DisplayName, m.Format, definition = m.BusinessDefinition, synonyms = Split(m.Synonyms), m.ApprovedBy }),
        // Labels only, so the UI can explain why something is missing. Never sent to the LLM.
        Restricted = sec.RestrictedKeys
            .Select(k => dataset.Measures.TryGetValue(k, out var m) ? m.DisplayName
                       : dataset.Fields.TryGetValue(k, out var f) && f.IsDimension ? f.DisplayName : null)
            .Where(l => l is not null),
        Permissions = new { sec.CanExport, sec.CanShare, sec.CanUseAI, RowFilters = sec.UnrestrictedRows ? [] : sec.RowRules.Select(r => r.Description ?? r.FieldKey) },
    };

    private static string[] Split(string? csv) =>
        (csv ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
