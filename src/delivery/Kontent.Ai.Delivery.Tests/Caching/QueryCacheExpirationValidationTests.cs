using Kontent.Ai.Delivery.Tests.Models.ContentTypes;

namespace Kontent.Ai.Delivery.Tests.Caching;

public sealed class QueryCacheExpirationValidationTests
{
    [Theory]
    [InlineData("GetItem<T>()")]
    [InlineData("GetItems<T>()")]
    [InlineData("GetType()")]
    [InlineData("GetTypes()")]
    [InlineData("GetTaxonomy()")]
    [InlineData("GetTaxonomies()")]
    public async Task WithCacheExpiration_AcceptsNullAndPositive_AndNamesTheQueryOtherwise(string query)
    {
        await using var client = DeliveryClient.Create(d =>
        {
            d.Options.Configure(o => o.EnvironmentId = Guid.NewGuid().ToString());
            d.UseMemoryCache();
        });
        object Apply(TimeSpan? expiration) => query switch
        {
            "GetItem<T>()" => client.GetItem<Article>("codename").WithCacheExpiration(expiration),
            "GetItems<T>()" => client.GetItems<Article>().WithCacheExpiration(expiration),
            "GetType()" => client.GetType("codename").WithCacheExpiration(expiration),
            "GetTypes()" => client.GetTypes().WithCacheExpiration(expiration),
            "GetTaxonomy()" => client.GetTaxonomy("codename").WithCacheExpiration(expiration),
            _ => client.GetTaxonomies().WithCacheExpiration(expiration),
        };

        Apply(null);
        Apply(TimeSpan.FromTicks(1));

        foreach (var expiration in new[] { TimeSpan.Zero, TimeSpan.FromSeconds(-1) })
        {
            var exception = Assert.Throws<ArgumentOutOfRangeException>(() => Apply(expiration));

            Assert.Equal("expiration", exception.ParamName);
            Assert.Contains(query, exception.Message, StringComparison.Ordinal);
            Assert.Contains(expiration.ToString("c"), exception.Message, StringComparison.Ordinal);
            Assert.Contains("Use null to use the cache manager default.", exception.Message, StringComparison.Ordinal);
        }
    }
}
