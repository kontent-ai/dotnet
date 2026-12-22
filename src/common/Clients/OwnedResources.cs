// Shared source, compiled into each SDK assembly - see src/common/README.md.

namespace Kontent.Ai.Common.Clients;

/// <summary>
/// What a client is responsible for disposing, released once however often and from wherever it is disposed.
/// </summary>
/// <param name="resources">The resources, or <c>null</c> when something else owns them.</param>
internal sealed class OwnedResources(IDisposable? resources) : IDisposable, IAsyncDisposable
{
    private IDisposable? _resources = resources;

    public void Dispose() => Interlocked.Exchange(ref _resources, null)?.Dispose();

    public async ValueTask DisposeAsync()
    {
        switch (Interlocked.Exchange(ref _resources, null))
        {
            case IAsyncDisposable asyncDisposable:
                await asyncDisposable.DisposeAsync().ConfigureAwait(false);
                break;
            case { } disposable:
                disposable.Dispose();
                break;
        }
    }
}
