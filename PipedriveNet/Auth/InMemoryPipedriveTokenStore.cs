namespace PipedriveNet.Auth;

/// <summary>
/// In-memory token store suitable for single-tenant / tests.
/// </summary>
public sealed class InMemoryPipedriveTokenStore : IPipedriveTokenStore
{
    private readonly object _gate = new();
    private PipedriveTokenResponse? _tokens;

    public InMemoryPipedriveTokenStore(PipedriveTokenResponse? initial = null)
    {
        _tokens = initial;
    }

    public Task<PipedriveTokenResponse?> GetAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_tokens);
        }
    }

    public Task SaveAsync(PipedriveTokenResponse tokens, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _tokens = tokens;
        }

        return Task.CompletedTask;
    }
}
