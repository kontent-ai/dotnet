using System.Reflection;

namespace Kontent.Ai.Delivery.ContentItems;

/// <summary>
/// Default type provider that attempts to discover the source-generated type providers,
/// falling back to returning null for all mappings (enabling dynamic types).
/// </summary>
/// <remarks>
/// <para>
/// This class performs deterministic discovery of generated type providers without
/// scanning the entire AppDomain. Discovery order:
/// </para>
/// <list type="number">
///   <item>Check entry assembly for <c>Kontent.Ai.Delivery.Generated.GeneratedTypeProvider</c></item>
///   <item>Check assemblies referenced by entry assembly (bounded set)</item>
/// </list>
/// <para>
/// The providers are combined. When several map one codename or model type, the first in that order wins.
/// </para>
/// <para>
/// If no generated type provider is found, returns null for all mappings, instructing
/// <see cref="ItemTypingStrategy"/> to use dynamic types.
/// </para>
/// <para>
/// Users can override this behavior by registering their own <see cref="ITypeProvider"/>
/// in the DI container.
/// </para>
/// </remarks>
internal sealed class TypeProvider : ITypeProvider
{
    private const string GeneratedTypeProviderName = "Kontent.Ai.Delivery.Generated.GeneratedTypeProvider";

    private static readonly Lazy<ITypeProvider[]> _sharedDiscovery = new(DiscoverGeneratedProviders);

    private readonly Lazy<ITypeProvider[]> _discoveredProviders;

    public TypeProvider() => _discoveredProviders = _sharedDiscovery;

    internal TypeProvider(params ITypeProvider[] generatedProviders) => _discoveredProviders = new(generatedProviders);

    /// <summary>
    /// Whether a source-generated provider was found, i.e. the application or an assembly it references declares models.
    /// </summary>
    internal bool HasGeneratedProvider => _discoveredProviders.Value.Length > 0;

    public Type? GetType(string contentType)
        => _discoveredProviders.Value.Select(provider => provider.GetType(contentType)).FirstOrDefault(type => type is not null);

    public string? GetCodename(Type contentType)
        => _discoveredProviders.Value.Select(provider => provider.GetCodename(contentType)).FirstOrDefault(codename => codename is not null);

    private static ITypeProvider[] DiscoverGeneratedProviders() =>
        Assembly.GetEntryAssembly() is { } entryAssembly
            ? [.. GetReferencedAssemblies(entryAssembly).Prepend(entryAssembly).Select(TryCreateProviderFromAssembly).OfType<ITypeProvider>()]
            : [];

    private static ITypeProvider? TryCreateProviderFromAssembly(Assembly assembly)
    {
        try
        {
            var providerType = assembly.GetType(GeneratedTypeProviderName);
            if (providerType is not null && typeof(ITypeProvider).IsAssignableFrom(providerType))
            {
                return (ITypeProvider?)Activator.CreateInstance(providerType);
            }
        }
        // Deliberately broad: "no generated provider" is a supported state, so every way this can
        // fail means the same thing - nothing usable here. Narrowing would be harmful, because a
        // Lazy<T> factory CACHES a thrown exception and rethrows it on every later access, breaking
        // every subsequent item mapping instead of falling back to dynamic types.
        catch
        {
            return null;
        }

        return null;
    }

    private static IEnumerable<Assembly> GetReferencedAssemblies(Assembly assembly)
    {
        return assembly.GetReferencedAssemblies()
            .DistinctBy(r => r.FullName)
            .Select(TryLoadAssembly)
            .Where(a => a is not null)!;
    }

    private static Assembly? TryLoadAssembly(AssemblyName reference)
    {
        try
        {
            return Assembly.Load(reference);
        }
        // Broad for the same reason as TryCreateProviderFromAssembly: an assembly that will not
        // load means "nothing to scan here", and this feeds the same Lazy<T> factory.
        catch
        {
            return null;
        }
    }
}
