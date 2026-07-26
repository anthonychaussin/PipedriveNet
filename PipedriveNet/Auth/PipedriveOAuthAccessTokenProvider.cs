using Microsoft.Kiota.Abstractions.Authentication;
using PipedriveNet.Configuration;
using PipedriveNet.Exceptions;

namespace PipedriveNet.Auth;

/// <summary>
/// Kiota access-token provider that refreshes Pipedrive OAuth tokens when expired.
/// </summary>
public sealed class PipedriveOAuthAccessTokenProvider : IAccessTokenProvider
{
    private readonly PipedriveOAuthService _oauth;
    private readonly IPipedriveTokenStore _tokenStore;
    private readonly TimeSpan _refreshSkew;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    public PipedriveOAuthAccessTokenProvider(
        PipedriveOAuthService oauth,
        IPipedriveTokenStore tokenStore,
        TimeSpan? refreshSkew = null)
    {
        _oauth = oauth ?? throw new ArgumentNullException(nameof(oauth));
        _tokenStore = tokenStore ?? throw new ArgumentNullException(nameof(tokenStore));
        _refreshSkew = refreshSkew ?? TimeSpan.FromMinutes(1);
        // Empty validator: company domains are dynamic (*.pipedrive.com / api_domain).
        AllowedHostsValidator = new AllowedHostsValidator();
    }

    public AllowedHostsValidator AllowedHostsValidator { get; }

    public async Task<string> GetAuthorizationTokenAsync(
        Uri uri,
        Dictionary<string, object>? additionalAuthenticationContext = null,
        CancellationToken cancellationToken = default)
    {
        var tokens = await _tokenStore.GetAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new PipedriveApiException(
                "No OAuth tokens available. Exchange an authorization code or seed the token store.",
                401);

        if (!IsExpired(tokens))
        {
            return tokens.AccessToken;
        }

        await _refreshLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            tokens = await _tokenStore.GetAsync(cancellationToken).ConfigureAwait(false)
                ?? throw new PipedriveApiException("No OAuth tokens available.", 401);

            if (!IsExpired(tokens))
            {
                return tokens.AccessToken;
            }

            var refreshed = await _oauth.RefreshAsync(tokens.RefreshToken, cancellationToken).ConfigureAwait(false);
            await _tokenStore.SaveAsync(refreshed, cancellationToken).ConfigureAwait(false);
            return refreshed.AccessToken;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private bool IsExpired(PipedriveTokenResponse tokens) =>
        tokens.ExpiresAt <= DateTimeOffset.UtcNow.Add(_refreshSkew);
}
