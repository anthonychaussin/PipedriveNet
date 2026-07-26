using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Abstractions.Authentication;
using PipedriveNet.Auth;
using PipedriveNet.Configuration;
using PipedriveNet.Exceptions;

namespace PipedriveNet.Tests;

public class PipedriveBaseUrlsTests
{
    [Fact]
    public void ForV1_WithNull_UsesPublicHost()
    {
        Assert.Equal(PipedriveBaseUrls.PublicV1, PipedriveBaseUrls.ForV1(null));
    }

    [Fact]
    public void ForV1_WithSubdomain_UsesCompanyApiPath()
    {
        Assert.Equal("https://acme.pipedrive.com/api/v1", PipedriveBaseUrls.ForV1("acme"));
    }

    [Fact]
    public void ForV2_WithApiDomain_UsesCompanyApiPath()
    {
        Assert.Equal(
            "https://acme.pipedrive.com/api/v2",
            PipedriveBaseUrls.ForV2("https://acme.pipedrive.com"));
    }
}

public class PipedriveOAuthServiceTests
{
    [Fact]
    public void BuildAuthorizeUrl_IncludesClientIdRedirectAndState()
    {
        using var http = new HttpClient(new StubHandler());
        var oauth = new PipedriveOAuthService(http, "client-id", "client-secret", "https://app.test/callback");

        var uri = oauth.BuildAuthorizeUrl(state: "xyz", scopes: "deals:read");

        Assert.StartsWith(PipedriveBaseUrls.OAuthAuthorize, uri.AbsoluteUri, StringComparison.Ordinal);
        Assert.Contains("client_id=client-id", uri.Query, StringComparison.Ordinal);
        Assert.Contains("redirect_uri=https%3A%2F%2Fapp.test%2Fcallback", uri.Query, StringComparison.Ordinal);
        Assert.Contains("response_type=code", uri.Query, StringComparison.Ordinal);
        Assert.Contains("state=xyz", uri.Query, StringComparison.Ordinal);
        Assert.Contains("scopes=deals%3Aread", uri.Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExchangeAuthorizationCodeAsync_ParsesTokenResponse()
    {
        var handler = new StubHandler(_ =>
        {
            var json = JsonSerializer.Serialize(new
            {
                access_token = "access-1",
                refresh_token = "refresh-1",
                token_type = "Bearer",
                expires_in = 3600,
                scope = "base",
                api_domain = "https://acme.pipedrive.com",
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
        });

        using var http = new HttpClient(handler);
        var oauth = new PipedriveOAuthService(http, "id", "secret", "https://app.test/callback");

        var tokens = await oauth.ExchangeAuthorizationCodeAsync("auth-code");

        Assert.Equal("access-1", tokens.AccessToken);
        Assert.Equal("refresh-1", tokens.RefreshToken);
        Assert.Equal("https://acme.pipedrive.com", tokens.ApiDomain);
        Assert.Equal(3600, tokens.ExpiresIn);
        Assert.NotNull(handler.LastRequest);
        Assert.Equal(HttpMethod.Post, handler.LastRequest!.Method);
        Assert.Equal(PipedriveBaseUrls.OAuthToken, handler.LastRequest.RequestUri!.AbsoluteUri);
        Assert.Equal("Basic", handler.LastRequest.Headers.Authorization!.Scheme);
        Assert.Equal(
            Convert.ToBase64String(Encoding.UTF8.GetBytes("id:secret")),
            handler.LastRequest.Headers.Authorization.Parameter);
    }

    [Fact]
    public async Task RefreshAsync_OnError_ThrowsPipedriveApiException()
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            Content = new StringContent("""{"error":"invalid_grant"}""", Encoding.UTF8, "application/json"),
        });

        using var http = new HttpClient(handler);
        var oauth = new PipedriveOAuthService(http, "id", "secret");

        var ex = await Assert.ThrowsAsync<PipedriveApiException>(() => oauth.RefreshAsync("bad-refresh"));
        Assert.Equal(401, ex.StatusCode);
        Assert.Contains("invalid_grant", ex.ResponseBody, StringComparison.Ordinal);
    }
}

public class PipedriveOAuthAccessTokenProviderTests
{
    [Fact]
    public async Task GetAuthorizationTokenAsync_RefreshesWhenExpired()
    {
        var store = new InMemoryPipedriveTokenStore(
            PipedriveTokenResponse.FromTokenEndpoint(
                "old-access",
                "refresh-1",
                expiresIn: 1,
                scope: null,
                apiDomain: "https://acme.pipedrive.com",
                issuedAt: DateTimeOffset.UtcNow.AddHours(-2)));

        var handler = new StubHandler(_ =>
        {
            var json = JsonSerializer.Serialize(new
            {
                access_token = "new-access",
                refresh_token = "refresh-2",
                expires_in = 3600,
                api_domain = "https://acme.pipedrive.com",
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
        });

        using var http = new HttpClient(handler);
        var oauth = new PipedriveOAuthService(http, "id", "secret");
        var provider = new PipedriveOAuthAccessTokenProvider(oauth, store, TimeSpan.FromMinutes(1));

        var token = await provider.GetAuthorizationTokenAsync(new Uri("https://acme.pipedrive.com/api/v1/deals"));

        Assert.Equal("new-access", token);
        var saved = await store.GetAsync();
        Assert.Equal("new-access", saved!.AccessToken);
        Assert.Equal("refresh-2", saved.RefreshToken);
    }
}

public class PipedriveApiTokenAuthenticationProviderTests
{
    [Fact]
    public async Task AuthenticateRequestAsync_SetsXApiTokenHeader()
    {
        var provider = new PipedriveApiTokenAuthenticationProvider("my-token");
        var request = new RequestInformation
        {
            HttpMethod = Method.GET,
            UrlTemplate = "https://api.pipedrive.com/v1/deals",
        };

        await provider.AuthenticateRequestAsync(request);

        Assert.True(request.Headers.TryGetValue("x-api-token", out var values));
        Assert.Equal("my-token", Assert.Single(values));
    }
}

public class PipedriveClientFactoryTests
{
    [Fact]
    public void CreateWithApiToken_SetsV1AndV2Clients()
    {
        using var client = PipedriveClient.CreateWithApiToken("token", "acme");
        Assert.NotNull(client.V1);
        Assert.NotNull(client.V2);
        Assert.Null(client.OAuth);
    }

    [Fact]
    public void CreateWithOAuth_ExposesOAuthService()
    {
        var store = new InMemoryPipedriveTokenStore();
        using var client = PipedriveClient.CreateWithOAuth(
            "id",
            "secret",
            store,
            redirectUri: "https://app.test/callback",
            companyDomain: "acme");

        Assert.NotNull(client.OAuth);
        Assert.Same(store, client.TokenStore);
        var authorize = client.OAuth!.BuildAuthorizeUrl(state: "s1");
        Assert.Contains("client_id=id", authorize.Query, StringComparison.Ordinal);
    }
}

file sealed class StubHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

    public StubHandler(Func<HttpRequestMessage, HttpResponseMessage>? responder = null)
    {
        _responder = responder ?? (_ => new HttpResponseMessage(HttpStatusCode.OK));
    }

    public HttpRequestMessage? LastRequest { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        LastRequest = request;
        return Task.FromResult(_responder(request));
    }
}
