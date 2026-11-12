namespace Kontent.Ai.Management.Models.Subscription;

/// <summary>
/// Known Kontent.ai data centers a project can be located in, for <see cref="SubscriptionProjectCreateModel.LocationId"/>.
/// Another location ID, such as a custom data center's, can be passed as a string; the API rejects one it does not
/// know with HTTP 400.
/// </summary>
public static class SubscriptionProjectLocations
{
    /// <summary>United States data center.</summary>
    public const string Us01 = "us-01";

    /// <summary>European Union data center.</summary>
    public const string Eu01 = "eu-01";

    /// <summary>Australia data center.</summary>
    public const string Au01 = "au-01";

    /// <summary>Canada data center.</summary>
    public const string Ca01 = "ca-01";
}
