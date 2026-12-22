// Shared test source, compiled into each test assembly - see src/testing/README.md.

using AwesomeAssertions;
using Kontent.Ai.Common.Clients;

namespace Kontent.Ai.Testing.Clients;

/// <summary>
/// Pins the disposal contract in every product that compiles <see cref="OwnedResources"/>.
/// </summary>
public class OwnedResourcesTests
{
    private sealed class SyncProbe : IDisposable
    {
        public int Disposed { get; private set; }

        public void Dispose() => Disposed++;
    }

    private sealed class AsyncProbe : IDisposable, IAsyncDisposable
    {
        public int Disposed { get; private set; }

        public int AsyncDisposed { get; private set; }

        public void Dispose() => Disposed++;

        public ValueTask DisposeAsync()
        {
            AsyncDisposed++;
            return ValueTask.CompletedTask;
        }
    }

    private static void DisposeSynchronously(IDisposable disposable) => disposable.Dispose();

    [Fact]
    public async Task DisposedRepeatedly_ReleasesOnce()
    {
        var probe = new SyncProbe();
        var owned = new OwnedResources(probe);

        DisposeSynchronously(owned);
        DisposeSynchronously(owned);
        await owned.DisposeAsync();

        probe.Disposed.Should().Be(1);
    }

    [Fact]
    public async Task DisposeAsync_PrefersAsyncDisposal()
    {
        var probe = new AsyncProbe();
        var owned = new OwnedResources(probe);

        await owned.DisposeAsync();
        await owned.DisposeAsync();
        DisposeSynchronously(owned);

        probe.AsyncDisposed.Should().Be(1);
        probe.Disposed.Should().Be(0);
    }

    [Fact]
    public async Task DisposeAsync_FallsBackToSynchronousDisposal()
    {
        var probe = new SyncProbe();

        await new OwnedResources(probe).DisposeAsync();

        probe.Disposed.Should().Be(1);
    }

    [Fact]
    public async Task WithNothingOwned_DisposalDoesNothing()
    {
        var owned = new OwnedResources(null);

        DisposeSynchronously(owned);
        var act = async () => await owned.DisposeAsync();

        await act.Should().NotThrowAsync();
    }
}
