using Microsoft.AspNetCore.Mvc;
using SAIL.Insights.Api.Metadata;
using SAIL.Insights.Api.Security;

namespace SAIL.Insights.Api.Controllers;

[Route("api/me")]
public sealed class MeController(ISecurityService security, IMetadataRepository metadata) : ApiControllerBase(security)
{
    /// <summary>The signed-in user and the applications assigned to them (landing page).</summary>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var user = await CurrentUserAsync(ct);
        var access = await Security.GetApplicationAccessAsync(user, ct);
        var applications = await metadata.GetApplicationsAsync(ct);

        var assigned = applications
            .Where(a => access.Any(x => x.ApplicationId == a.ApplicationId))
            .Select(a =>
            {
                var rows = access.Where(x => x.ApplicationId == a.ApplicationId).ToList();
                return new
                {
                    a.ApplicationKey,
                    a.Name,
                    a.Description,
                    a.Icon,
                    CanExport = rows.Any(r => r.CanExport),
                    CanShare = rows.Any(r => r.CanShare),
                    CanUseAI = rows.Any(r => r.CanUseAI),
                };
            });

        return Ok(new { user, applications = assigned });
    }
}
