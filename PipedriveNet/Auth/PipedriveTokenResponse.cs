namespace PipedriveNet.Auth;

/// <summary>
/// OAuth tokens returned by Pipedrive's token endpoint.
/// </summary>
public sealed class PipedriveTokenResponse
{
    public required string AccessToken { get; init; }

    public required string RefreshToken { get; init; }

    public string TokenType { get; init; } = "Bearer";

    public string? Scope { get; init; }

    /// <summary>Seconds until the access token expires.</summary>
    public int ExpiresIn { get; init; }

    /// <summary>Company API root, e.g. <c>https://mycompany.pipedrive.com</c>.</summary>
    public string? ApiDomain { get; init; }

    /// <summary>UTC expiry of the access token.</summary>
    public DateTimeOffset ExpiresAt { get; init; }

    public static PipedriveTokenResponse FromTokenEndpoint(
        string accessToken,
        string refreshToken,
        int expiresIn,
        string? scope,
        string? apiDomain,
        string? tokenType = null,
        DateTimeOffset? issuedAt = null)
    {
        var issued = issuedAt ?? DateTimeOffset.UtcNow;
        return new PipedriveTokenResponse
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            TokenType = tokenType ?? "Bearer",
            Scope = scope,
            ExpiresIn = expiresIn,
            ApiDomain = apiDomain,
            ExpiresAt = issued.AddSeconds(expiresIn),
        };
    }
}
