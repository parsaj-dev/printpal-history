using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace PrintHistory.Api.Auth;

public sealed class ApiKeyOptions : AuthenticationSchemeOptions
{
    public const string Scheme = "ApiKey";
    public const string Header = "X-Api-Key";

    /// <summary>The key writers must send. Empty means nobody can write.</summary>
    public string? Key { get; set; }
}

/// <summary>
/// Reading is public; writing needs the ingest key in the X-Api-Key header.
/// The key comes from configuration (Ingest:ApiKey), never from the repository.
/// </summary>
public sealed class ApiKeyAuthenticationHandler(
    IOptionsMonitor<ApiKeyOptions> options, ILoggerFactory logger, UrlEncoder encoder)
    : AuthenticationHandler<ApiKeyOptions>(options, logger, encoder)
{
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(ApiKeyOptions.Header, out var sent) || sent.Count != 1)
            return Task.FromResult(AuthenticateResult.NoResult());

        var expected = Options.Key;
        if (string.IsNullOrEmpty(expected))
            return Task.FromResult(AuthenticateResult.Fail("Ingest is not configured on this server."));

        // Hash both sides so the comparison takes the same time whatever was sent.
        var a = SHA256.HashData(Encoding.UTF8.GetBytes(sent.ToString()));
        var b = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        if (!CryptographicOperations.FixedTimeEquals(a, b))
            return Task.FromResult(AuthenticateResult.Fail("Wrong API key."));

        var identity = new ClaimsIdentity([new Claim(ClaimTypes.Name, "ingest")], Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }
}
