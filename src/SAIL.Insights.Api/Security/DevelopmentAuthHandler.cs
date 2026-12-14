using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace SAIL.Insights.Api.Security;

/// <summary>
/// Local development only: authenticates the persona named in the X-Dev-User header so the
/// security matrix can be exercised without an Entra ID tenant. Program.cs refuses to start
/// with this handler outside the Development environment.
/// </summary>
public sealed class DevelopmentAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Development";
    public const string HeaderName = "X-Dev-User";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var upn = Request.Headers[HeaderName].ToString();
        if (string.IsNullOrWhiteSpace(upn)) return Task.FromResult(AuthenticateResult.NoResult());

        var identity = new ClaimsIdentity([new Claim("preferred_username", upn), new Claim(ClaimTypes.Name, upn)], SchemeName);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }
}
