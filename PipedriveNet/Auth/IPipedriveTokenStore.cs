namespace PipedriveNet.Auth;

/// <summary>
/// Persists OAuth tokens for the consuming application (database, cache, etc.).
/// </summary>
public interface IPipedriveTokenStore
{
    Task<PipedriveTokenResponse?> GetAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(PipedriveTokenResponse tokens, CancellationToken cancellationToken = default);
}
