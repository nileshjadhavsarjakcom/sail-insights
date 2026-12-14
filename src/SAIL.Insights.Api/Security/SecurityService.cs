using System.Security.Claims;
using SAIL.Insights.Api.Metadata;

namespace SAIL.Insights.Api.Security;

public interface ISecurityService
{
    Task<UserContext> GetCurrentUserAsync(ClaimsPrincipal principal, CancellationToken ct);
    Task<UserContext> GetUserAsync(string upn, CancellationToken ct);
    Task<IReadOnlyList<UserAccessRow>> GetApplicationAccessAsync(UserContext user, CancellationToken ct);
    Task<bool> HasApplicationAccessAsync(UserContext user, string applicationKey, CancellationToken ct);
    Task<DatasetSecurity> GetDatasetSecurityAsync(UserContext user, DatasetMetadata dataset, CancellationToken ct);
}

public sealed class SecurityService(IMetadataRepository repository) : ISecurityService
{
    public Task<UserContext> GetCurrentUserAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var upn = principal.FindFirstValue("preferred_username")
                  ?? principal.FindFirstValue(ClaimTypes.Upn)
                  ?? principal.FindFirstValue("upn")
                  ?? principal.FindFirstValue(ClaimTypes.Email)
                  ?? throw new UnauthorizedAccessException("The token has no user principal name.");
        return GetUserAsync(upn, ct);
    }

    public async Task<UserContext> GetUserAsync(string upn, CancellationToken ct)
    {
        var user = await repository.GetUserAsync(upn, ct)
                   ?? throw new UnauthorizedAccessException($"User '{upn}' is not registered for SAIL Insights.");
        return new UserContext(user.UserPrincipalName, user.DisplayName, user.RoleCode, user.Department);
    }

    public Task<IReadOnlyList<UserAccessRow>> GetApplicationAccessAsync(UserContext user, CancellationToken ct)
        => repository.GetUserAccessAsync(user.UserPrincipalName, ct);

    public async Task<bool> HasApplicationAccessAsync(UserContext user, string applicationKey, CancellationToken ct)
    {
        var access = await repository.GetUserAccessAsync(user.UserPrincipalName, ct);
        return access.Any(a => a.ApplicationKey == applicationKey);
    }

    public async Task<DatasetSecurity> GetDatasetSecurityAsync(UserContext user, DatasetMetadata dataset, CancellationToken ct)
    {
        var access = (await repository.GetUserAccessAsync(user.UserPrincipalName, ct))
            .Where(a => a.ApplicationId == dataset.ApplicationId && (a.DatasetId is null || a.DatasetId == dataset.DatasetId))
            .ToList();
        if (access.Count == 0) return DatasetSecurity.NoAccess;

        var rowRules = await repository.GetRowSecurityAsync(user.UserPrincipalName, dataset.DatasetId, ct);
        var denied = await repository.GetDeniedKeysAsync(user.UserPrincipalName, user.RoleCode, dataset.DatasetId, ct);

        return new DatasetSecurity
        {
            HasAccess = true,
            UnrestrictedRows = access.Any(a => a.UnrestrictedRows),
            CanExport = access.Any(a => a.CanExport),
            CanShare = access.Any(a => a.CanShare),
            CanUseAI = access.Any(a => a.CanUseAI),
            RowRules = rowRules,
            RestrictedKeys = DatasetSecurity.ExpandRestrictions(dataset, denied),
        };
    }
}
