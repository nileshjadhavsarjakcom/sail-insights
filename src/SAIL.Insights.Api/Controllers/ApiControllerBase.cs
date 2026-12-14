using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SAIL.Insights.Api.Security;

namespace SAIL.Insights.Api.Controllers;

[ApiController]
[Authorize]
public abstract class ApiControllerBase(ISecurityService security) : ControllerBase
{
    protected ISecurityService Security { get; } = security;

    protected Task<UserContext> CurrentUserAsync(CancellationToken ct) => Security.GetCurrentUserAsync(User, ct);
}
