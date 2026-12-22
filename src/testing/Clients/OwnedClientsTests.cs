// Shared test source, compiled into each test assembly - see src/testing/README.md.

using AwesomeAssertions;
using Kontent.Ai.Common.Clients;
using Microsoft.Extensions.DependencyInjection;

namespace Kontent.Ai.Testing.Clients;

/// <summary>
/// Pins who owns the private container in every product that compiles <see cref="OwnedClients"/>: the created
/// client once there is one, and nobody else before that.
/// </summary>
public class OwnedClientsTests
{
    private sealed class Probe : IDisposable
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }

    private sealed class NeedsUnregistered(IFormatProvider missing)
    {
        public IFormatProvider Missing { get; } = missing;
    }

    [Fact]
    public void Create_LeavesTheProviderToTheClient()
    {
        var (provider, probe) = OwnedClients.Create(
            services => services.AddSingleton<Probe>(),
            provider => (provider, provider.GetRequiredService<Probe>()));

        probe.Disposed.Should().BeFalse();

        provider.Dispose();
        probe.Disposed.Should().BeTrue();
    }

    [Fact]
    public void Create_WhenTheClientCannotBeCreated_DisposesTheProviderAndRethrows()
    {
        Probe? probe = null;
        var failure = new InvalidOperationException("no client");

        var act = () => OwnedClients.Create<object>(
            services => services.AddSingleton<Probe>(),
            provider =>
            {
                probe = provider.GetRequiredService<Probe>();
                throw failure;
            });

        act.Should().Throw<InvalidOperationException>().Which.Should().BeSameAs(failure);
        probe!.Disposed.Should().BeTrue();
    }

    [Fact]
    public void Create_RejectsARegistrationThatCannotBeConstructed()
    {
        var created = false;

        var act = () => OwnedClients.Create(
            services => services.AddSingleton<NeedsUnregistered>(),
            _ => created = true);

        act.Should().Throw<AggregateException>().WithMessage($"*{nameof(NeedsUnregistered)}*");
        created.Should().BeFalse();
    }

    [Fact]
    public void Create_RejectsAScopedServiceResolvedFromTheRoot()
    {
        var act = () => OwnedClients.Create(
            services => services.AddScoped<Probe>(),
            provider => provider.GetRequiredService<Probe>());

        act.Should().Throw<InvalidOperationException>().WithMessage("*scoped*");
    }
}
