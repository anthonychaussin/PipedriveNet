using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Abstractions.Authentication;

namespace PipedriveNet.Auth;

/// <summary>
/// Adds the Pipedrive API token as the <c>x-api-token</c> header (OpenAPI <c>api_key</c> scheme).
/// </summary>
public sealed class PipedriveApiTokenAuthenticationProvider : IAuthenticationProvider
{
    private readonly string _apiToken;

    public PipedriveApiTokenAuthenticationProvider(string apiToken)
    {
        _apiToken = string.IsNullOrWhiteSpace(apiToken)
            ? throw new ArgumentException("API token is required.", nameof(apiToken))
            : apiToken;
    }

    public Task AuthenticateRequestAsync(
        RequestInformation request,
        Dictionary<string, object>? additionalAuthenticationContext = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.Headers.Remove("x-api-token");
        request.Headers.Add("x-api-token", _apiToken);
        return Task.CompletedTask;
    }
}
