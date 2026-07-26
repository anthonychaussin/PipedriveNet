namespace PipedriveNet.Configuration;

/// <summary>
/// Resolves Pipedrive API base URLs for company domain vs public API hosts.
/// </summary>
public static class PipedriveBaseUrls
{
    public const string PublicV1 = "https://api.pipedrive.com/v1";
    public const string PublicV2 = "https://api.pipedrive.com/api/v2";
    public const string OAuthAuthorize = "https://oauth.pipedrive.com/oauth/authorize";
    public const string OAuthToken = "https://oauth.pipedrive.com/oauth/token";

    /// <summary>
    /// Builds the v1 base URL. Company domains use <c>/api/v1</c>; the public host uses <c>/v1</c>.
    /// </summary>
    public static string ForV1(string? companyDomainOrApiDomain)
    {
        var root = NormalizeRoot(companyDomainOrApiDomain);
        return root is null ? PublicV1 : $"{root}/api/v1";
    }

    /// <summary>
    /// Builds the v2 base URL (<c>/api/v2</c> on company domain or public host).
    /// </summary>
    public static string ForV2(string? companyDomainOrApiDomain)
    {
        var root = NormalizeRoot(companyDomainOrApiDomain);
        return root is null ? PublicV2 : $"{root}/api/v2";
    }

    /// <summary>
    /// Normalizes a subdomain or <c>api_domain</c> URL to <c>https://{host}</c> without a trailing slash.
    /// </summary>
    public static string? NormalizeRoot(string? companyDomainOrApiDomain)
    {
        if (string.IsNullOrWhiteSpace(companyDomainOrApiDomain))
        {
            return null;
        }

        var value = companyDomainOrApiDomain.Trim().TrimEnd('/');

        if (value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri))
            {
                throw new ArgumentException($"Invalid Pipedrive domain URL: '{companyDomainOrApiDomain}'.", nameof(companyDomainOrApiDomain));
            }

            return $"{uri.Scheme}://{uri.Authority}";
        }

        // Subdomain only, e.g. "mycompany"
        if (value.Contains('.', StringComparison.Ordinal))
        {
            return $"https://{value}";
        }

        return $"https://{value}.pipedrive.com";
    }
}
