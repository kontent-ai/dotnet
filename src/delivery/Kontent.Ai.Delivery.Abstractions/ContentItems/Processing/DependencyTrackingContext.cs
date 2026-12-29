namespace Kontent.Ai.Delivery.Abstractions;

/// <summary>
/// Collects the dependency keys of one API response. A null or blank codename is ignored, and keys that
/// differ only in casing count once.
/// </summary>
internal sealed class DependencyTrackingContext
{
    private readonly HashSet<string> _dependencies = new(StringComparer.OrdinalIgnoreCase);

    public IEnumerable<string> GetDependencies() => _dependencies;

    public void TrackItem(string? codename)
    {
        if (!string.IsNullOrWhiteSpace(codename))
        {
            _dependencies.Add(DeliveryCacheDependencies.ForItem(codename));
        }
    }

    public void TrackItemType(string? typeCodename)
    {
        if (!string.IsNullOrWhiteSpace(typeCodename))
        {
            _dependencies.Add(DeliveryCacheDependencies.ForType(typeCodename));
        }
    }

    public void TrackAsset(Guid assetId) => _dependencies.Add(DeliveryCacheDependencies.ForAsset(assetId));

    public void TrackTaxonomy(string? taxonomyGroup)
    {
        if (!string.IsNullOrWhiteSpace(taxonomyGroup))
        {
            _dependencies.Add(DeliveryCacheDependencies.ForTaxonomy(taxonomyGroup));
        }
    }
}
