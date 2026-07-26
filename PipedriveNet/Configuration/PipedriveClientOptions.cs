namespace PipedriveNet.Configuration;

/// <summary>
/// Configuration for <see cref="PipedriveClient"/>.
/// </summary>
public sealed class PipedriveClientOptions
{
    public const string SectionName = "Pipedrive";

    /// <summary>
    /// Company subdomain (e.g. <c>mycompany</c>) or full API root from OAuth <c>api_domain</c>
    /// (e.g. <c>https://mycompany.pipedrive.com</c>).
    /// When null, the public hosts from the OpenAPI specs are used.
    /// </summary>
    public string? CompanyDomain { get; set; }

    /// <summary>Personal API token (Settings → API). Mutually exclusive with OAuth for API calls.</summary>
    public string? ApiToken { get; set; }

    /// <summary>OAuth app client id (Marketplace).</summary>
    public string? ClientId { get; set; }

    /// <summary>OAuth app client secret (Marketplace).</summary>
    public string? ClientSecret { get; set; }

    /// <summary>OAuth redirect URI registered with the app.</summary>
    public string? RedirectUri { get; set; }

    /// <summary>Optional HTTP timeout for API and token requests.</summary>
    public TimeSpan? Timeout { get; set; }

    /// <summary>Skew applied before access-token expiry when deciding to refresh.</summary>
    public TimeSpan AccessTokenRefreshSkew { get; set; } = TimeSpan.FromMinutes(1);
}
