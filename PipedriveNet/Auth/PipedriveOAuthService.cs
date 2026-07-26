using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using PipedriveNet.Configuration;
using PipedriveNet.Exceptions;

namespace PipedriveNet.Auth;

/// <summary>
/// Builds authorize URLs and exchanges / refreshes OAuth tokens against oauth.pipedrive.com.
/// </summary>
public sealed class PipedriveOAuthService
{
    private readonly HttpClient _httpClient;
    private readonly string _clientId;
    private readonly string _clientSecret;
    private readonly string? _redirectUri;

    public PipedriveOAuthService(
        HttpClient httpClient,
        string clientId,
        string clientSecret,
        string? redirectUri = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _clientId = string.IsNullOrWhiteSpace(clientId)
            ? throw new ArgumentException("Client id is required.", nameof(clientId))
            : clientId;
        _clientSecret = string.IsNullOrWhiteSpace(clientSecret)
            ? throw new ArgumentException("Client secret is required.", nameof(clientSecret))
            : clientSecret;
        _redirectUri = redirectUri;
    }

    public PipedriveOAuthService(HttpClient httpClient, PipedriveClientOptions options)
        : this(
            httpClient,
            options.ClientId ?? throw new ArgumentException($"{nameof(options.ClientId)} is required."),
            options.ClientSecret ?? throw new ArgumentException($"{nameof(options.ClientSecret)} is required."),
            options.RedirectUri)
    {
    }

    /// <summary>
    /// Builds the Marketplace authorization URL.
    /// </summary>
    public Uri BuildAuthorizeUrl(string? redirectUri = null, string? state = null, string? scopes = null)
    {
        var redirect = redirectUri ?? _redirectUri
            ?? throw new InvalidOperationException("Redirect URI is required to build the authorize URL.");

        var query = new List<string>
        {
            $"client_id={Uri.EscapeDataString(_clientId)}",
            $"redirect_uri={Uri.EscapeDataString(redirect)}",
            "response_type=code",
        };

        if (!string.IsNullOrWhiteSpace(state))
        {
            query.Add($"state={Uri.EscapeDataString(state)}");
        }

        if (!string.IsNullOrWhiteSpace(scopes))
        {
            query.Add($"scopes={Uri.EscapeDataString(scopes)}");
        }

        return new Uri($"{PipedriveBaseUrls.OAuthAuthorize}?{string.Join('&', query)}");
    }

    /// <summary>
    /// Exchanges an authorization code for access and refresh tokens.
    /// </summary>
    public Task<PipedriveTokenResponse> ExchangeAuthorizationCodeAsync(
        string code,
        string? redirectUri = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        var redirect = redirectUri ?? _redirectUri
            ?? throw new InvalidOperationException("Redirect URI is required to exchange an authorization code.");

        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["redirect_uri"] = redirect,
        };

        return RequestTokenAsync(form, cancellationToken);
    }

    /// <summary>
    /// Refreshes the access token using a refresh token.
    /// </summary>
    public Task<PipedriveTokenResponse> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refreshToken);

        var form = new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
        };

        return RequestTokenAsync(form, cancellationToken);
    }

    private async Task<PipedriveTokenResponse> RequestTokenAsync(
        IReadOnlyDictionary<string, string> form,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, PipedriveBaseUrls.OAuthToken)
        {
            Content = new FormUrlEncodedContent(form),
        };

        var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_clientId}:{_clientSecret}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);

        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            throw new PipedriveApiException(
                $"Pipedrive OAuth token request failed with status {(int)response.StatusCode}.",
                (int)response.StatusCode,
                body);
        }

        using var document = JsonDocument.Parse(body);
        var root = document.RootElement;

        var accessToken = root.GetProperty("access_token").GetString()
            ?? throw new PipedriveApiException("OAuth response missing access_token.", (int)response.StatusCode, body);
        var refreshToken = root.GetProperty("refresh_token").GetString()
            ?? throw new PipedriveApiException("OAuth response missing refresh_token.", (int)response.StatusCode, body);
        var expiresIn = root.TryGetProperty("expires_in", out var expiresEl) && expiresEl.TryGetInt32(out var seconds)
            ? seconds
            : 3600;
        var scope = root.TryGetProperty("scope", out var scopeEl) ? scopeEl.GetString() : null;
        var apiDomain = root.TryGetProperty("api_domain", out var domainEl) ? domainEl.GetString() : null;
        var tokenType = root.TryGetProperty("token_type", out var typeEl) ? typeEl.GetString() : "Bearer";

        return PipedriveTokenResponse.FromTokenEndpoint(
            accessToken,
            refreshToken,
            expiresIn,
            scope,
            apiDomain,
            tokenType);
    }
}
