using Microsoft.Kiota.Abstractions.Authentication;
using Microsoft.Kiota.Http.HttpClientLibrary;
using PipedriveNet.Auth;
using PipedriveNet.Configuration;
using V1Client = PipedriveNet.Generated.V1.PipedriveApiClient;
using V2Client = PipedriveNet.Generated.V2.PipedriveApiClient;

namespace PipedriveNet;

/// <summary>
/// Facade over Pipedrive API v1 and v2 clients generated from the official OpenAPI specs.
/// </summary>
public sealed class PipedriveClient : IDisposable
{
    private readonly HttpClient? _ownedHttpClient;
    private readonly bool _disposeHttpClient;

    private PipedriveClient(
        V1Client v1,
        V2Client v2,
        PipedriveOAuthService? oauth,
        IPipedriveTokenStore? tokenStore,
        HttpClient? ownedHttpClient,
        bool disposeHttpClient)
    {
        V1 = v1;
        V2 = v2;
        OAuth = oauth;
        TokenStore = tokenStore;
        _ownedHttpClient = ownedHttpClient;
        _disposeHttpClient = disposeHttpClient;
    }

    /// <summary>Generated Pipedrive API v1 client.</summary>
    public V1Client V1 { get; }

    /// <summary>Generated Pipedrive API v2 client.</summary>
    public V2Client V2 { get; }

    /// <summary>OAuth helper when the client was configured with OAuth credentials.</summary>
    public PipedriveOAuthService? OAuth { get; }

    /// <summary>Token store used for OAuth refresh, if any.</summary>
    public IPipedriveTokenStore? TokenStore { get; }

    /// <summary>
    /// Creates a client authenticated with a personal API token (<c>x-api-token</c>).
    /// </summary>
    public static PipedriveClient CreateWithApiToken(
        string apiToken,
        string? companyDomain = null,
        HttpClient? httpClient = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiToken);

        var options = new PipedriveClientOptions
        {
            ApiToken = apiToken,
            CompanyDomain = companyDomain,
        };

        return Create(options, tokenStore: null, httpClient);
    }

    /// <summary>
    /// Creates a client authenticated with OAuth bearer tokens (with transparent refresh).
    /// </summary>
    public static PipedriveClient CreateWithOAuth(
        string clientId,
        string clientSecret,
        IPipedriveTokenStore tokenStore,
        string? redirectUri = null,
        string? companyDomain = null,
        HttpClient? httpClient = null)
    {
        ArgumentNullException.ThrowIfNull(tokenStore);

        var options = new PipedriveClientOptions
        {
            ClientId = clientId,
            ClientSecret = clientSecret,
            RedirectUri = redirectUri,
            CompanyDomain = companyDomain,
        };

        return Create(options, tokenStore, httpClient);
    }

    /// <summary>
    /// Creates a client from <see cref="PipedriveClientOptions"/>.
    /// Provide <paramref name="tokenStore"/> when using OAuth.
    /// </summary>
    public static PipedriveClient Create(
        PipedriveClientOptions options,
        IPipedriveTokenStore? tokenStore = null,
        HttpClient? httpClient = null)
    {
        ArgumentNullException.ThrowIfNull(options);

        var ownsHttpClient = httpClient is null;
        httpClient ??= CreateDefaultHttpClient(options.Timeout);

        if (options.Timeout is { } timeout)
        {
            httpClient.Timeout = timeout;
        }

        var auth = CreateAuthenticationProvider(options, tokenStore, httpClient, out var oauth);
        var domain = ResolveDomain(options, tokenStore);

        var v1Adapter = CreateAdapter(httpClient, auth, PipedriveBaseUrls.ForV1(domain));
        var v2Adapter = CreateAdapter(httpClient, auth, PipedriveBaseUrls.ForV2(domain));

        return new PipedriveClient(
            new V1Client(v1Adapter),
            new V2Client(v2Adapter),
            oauth,
            tokenStore,
            ownsHttpClient ? httpClient : null,
            ownsHttpClient);
    }

    public void Dispose()
    {
        if (_disposeHttpClient)
        {
            _ownedHttpClient?.Dispose();
        }
    }

    private static HttpClient CreateDefaultHttpClient(TimeSpan? timeout)
    {
        var client = new HttpClient();
        if (timeout is { } t)
        {
            client.Timeout = t;
        }

        return client;
    }

    private static IAuthenticationProvider CreateAuthenticationProvider(
        PipedriveClientOptions options,
        IPipedriveTokenStore? tokenStore,
        HttpClient httpClient,
        out PipedriveOAuthService? oauth)
    {
        oauth = null;

        if (!string.IsNullOrWhiteSpace(options.ApiToken))
        {
            return new PipedriveApiTokenAuthenticationProvider(options.ApiToken);
        }

        if (string.IsNullOrWhiteSpace(options.ClientId) || string.IsNullOrWhiteSpace(options.ClientSecret))
        {
            throw new InvalidOperationException(
                "Configure either ApiToken or ClientId/ClientSecret for authentication.");
        }

        if (tokenStore is null)
        {
            throw new InvalidOperationException(
                "An IPipedriveTokenStore is required when using OAuth authentication.");
        }

        oauth = new PipedriveOAuthService(httpClient, options);
        var accessTokenProvider = new PipedriveOAuthAccessTokenProvider(
            oauth,
            tokenStore,
            options.AccessTokenRefreshSkew);

        return new BaseBearerTokenAuthenticationProvider(accessTokenProvider);
    }

    private static string? ResolveDomain(PipedriveClientOptions options, IPipedriveTokenStore? tokenStore)
    {
        if (!string.IsNullOrWhiteSpace(options.CompanyDomain))
        {
            return options.CompanyDomain;
        }

        if (tokenStore is null)
        {
            return null;
        }

        // Best-effort sync read of api_domain for base URL when CompanyDomain was not set.
        var tokens = tokenStore.GetAsync().GetAwaiter().GetResult();
        return tokens?.ApiDomain;
    }

    private static HttpClientRequestAdapter CreateAdapter(
        HttpClient httpClient,
        IAuthenticationProvider auth,
        string baseUrl)
    {
        var adapter = new HttpClientRequestAdapter(auth, httpClient: httpClient)
        {
            BaseUrl = baseUrl,
        };
        return adapter;
    }
}
