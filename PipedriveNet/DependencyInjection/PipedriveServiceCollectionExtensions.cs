using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using PipedriveNet.Auth;
using PipedriveNet.Configuration;

namespace PipedriveNet.DependencyInjection;

/// <summary>
/// DI helpers for registering <see cref="PipedriveClient"/>.
/// </summary>
public static class PipedriveServiceCollectionExtensions
{
    public const string HttpClientName = "PipedriveNet";

    /// <summary>
    /// Registers Pipedrive options, HTTP client, optional OAuth service, and <see cref="PipedriveClient"/>.
    /// </summary>
    public static IServiceCollection AddPipedrive(
        this IServiceCollection services,
        Action<PipedriveClientOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.AddOptions<PipedriveClientOptions>()
            .Configure(configure)
            .Validate(
                o => !string.IsNullOrWhiteSpace(o.ApiToken)
                     || (!string.IsNullOrWhiteSpace(o.ClientId) && !string.IsNullOrWhiteSpace(o.ClientSecret)),
                "Configure either ApiToken or ClientId and ClientSecret.")
            .ValidateOnStart();

        services.AddHttpClient(HttpClientName);
        services.TryAddSingleton<IPipedriveTokenStore, InMemoryPipedriveTokenStore>();

        services.TryAddSingleton(sp =>
        {
            var options = sp.GetRequiredService<IOptions<PipedriveClientOptions>>().Value;
            var factory = sp.GetRequiredService<IHttpClientFactory>();
            var httpClient = factory.CreateClient(HttpClientName);
            var tokenStore = sp.GetService<IPipedriveTokenStore>();
            return PipedriveClient.Create(options, tokenStore, httpClient);
        });

        return services;
    }
}
