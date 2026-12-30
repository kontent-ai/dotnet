using Kontent.Ai.Delivery.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.Validation;

/// <summary>
/// Tests for input validation in the DeliveryClient.
/// Verifies that invalid inputs are properly validated and rejected.
/// </summary>
public sealed class InputValidationTests
{
    private readonly Guid _guid = Guid.NewGuid();

    private IDeliveryClient CreateClient()
    {
        var services = new ServiceCollection();
        var mockHttp = new MockHttpMessageHandler();
        var options = new DeliveryOptions { EnvironmentId = _guid.ToString() };
        services.AddDeliveryClient(options, d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mockHttp));
        return services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();
    }

    public static TheoryData<string, string, Action<IDeliveryClient, string?>> CodenameArguments => new()
    {
        { "GetItem<T>", "codename", (client, codename) => client.GetItem<IDynamicElements>(codename!) },
        { "GetItem", "codename", (client, codename) => client.GetItem(codename!) },
        { "GetType", "codename", (client, codename) => client.GetType(codename!) },
        { "GetTaxonomy", "codename", (client, codename) => client.GetTaxonomy(codename!) },
        { "GetContentElement, type", "contentTypeCodename", (client, codename) => client.GetContentElement(codename!, "title") },
        { "GetContentElement, element", "contentElementCodename", (client, codename) => client.GetContentElement("article", codename!) },
        { "GetItemUsedIn", "codename", (client, codename) => client.GetItemUsedIn(codename!) },
        { "GetAssetUsedIn", "codename", (client, codename) => client.GetAssetUsedIn(codename!) },
    };

    [Theory]
    [MemberData(nameof(CodenameArguments))]
    public void MissingCodename_ThrowsNamingTheParameter(string method, string parameter, Action<IDeliveryClient, string?> call)
    {
        var client = CreateClient();

        Assert.All(new[] { null, string.Empty, " " }, codename =>
        {
            var exception = Assert.Throws<ArgumentException>(() => call(client, codename));
            Assert.Equal(parameter, exception.ParamName);
            Assert.True(exception.Message.Contains("not valid", StringComparison.Ordinal), $"{method}: {exception.Message}");
        });
    }

    public static TheoryData<string, Func<IItemsFilterBuilder, IItemsFilterBuilder>> InvalidFilters => new()
    {
        { "cannot be null or whitespace", f => f.Element(string.Empty).IsEqualTo("value") },
        { "contains spaces", f => f.Element("invalid name").IsEqualTo("value") },
        { "Array cannot be empty", f => f.Element("field").IsIn(Array.Empty<string>()) },
        { "Array cannot be empty", f => f.Element("tags").ContainsAny(Array.Empty<string>()) },
        { "Invalid range", f => f.Element("price").IsWithinRange(100.0, 50.0) },
        { "Invalid date range", f => f.Element("publish_date").IsWithinRange(DateTime.UnixEpoch.AddDays(10), DateTime.UnixEpoch) },
    };

    [Theory]
    [MemberData(nameof(InvalidFilters))]
    public void InvalidFilter_ThrowsWhenItIsAdded(string expectedMessage, Func<IItemsFilterBuilder, IItemsFilterBuilder> filter)
    {
        var query = CreateClient().GetItems<IDynamicElements>();

        var exception = Assert.Throws<ArgumentException>(() => query.Where(filter));

        Assert.Contains(expectedMessage, exception.Message);
    }
}
