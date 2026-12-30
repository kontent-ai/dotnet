using System.Net;
using System.Text;
using Kontent.Ai.Delivery.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.QueryBuilders;

public sealed class UsedInQueriesTests
{
    [Fact]
    public async Task UsedInQueries_FailedIntermediatePage_ThrowsRatherThanTruncating()
    {
        var env = Guid.NewGuid().ToString();
        var usedInUrl = $"https://deliver.kontent.ai/{env}/assets/asset_codename/used-in";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.Expect(usedInUrl)
            .Respond(_ => CreateUsedInResponse(["parent_1"], continuationToken: "token_1"));

        mockHttp.Expect(usedInUrl)
            .Respond(HttpStatusCode.ServiceUnavailable);

        var client = BuildClient(env, mockHttp);
        var items = new List<IUsedInItem>();

        var exception = await Assert.ThrowsAsync<DeliveryRequestException>(async () =>
        {
            await foreach (var item in client.GetAssetUsedIn("asset_codename").EnumerateAsync())
                items.Add(item);
        });

        // The items already received are still with the caller, but the walk cannot end silently incomplete.
        Assert.Single(items);
        Assert.Equal("parent_1", items[0].System.Codename);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
        mockHttp.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task UsedInQueries_QueryWaitEnabled_AddsHeader()
    {
        var env = Guid.NewGuid().ToString();
        var usedInUrl = $"https://deliver.kontent.ai/{env}/items/coffee_beverages_explained/used-in";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.Expect(usedInUrl)
            .With(req => req.Headers.Contains("X-KC-Wait-For-Loading-New-Content"))
            .Respond(_ => CreateUsedInResponse(["parent_1"], continuationToken: null));

        var client = BuildClient(env, mockHttp);
        var items = new List<IUsedInItem>();

        await foreach (var item in client.GetItemUsedIn("coffee_beverages_explained")
                           .WaitForLoadingNewContent()
                           .EnumerateAsync())
        {
            items.Add(item);
        }

        Assert.Single(items);
        Assert.Equal("parent_1", items[0].System.Codename);
        mockHttp.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task ItemUsedIn_Walk_UsesFirstPageRequest_WhenSourceQueryMutates()
    {
        var env = Guid.NewGuid().ToString();
        var usedInUrl = $"https://deliver.kontent.ai/{env}/items/my_item/used-in";
        var mockHttp = new MockHttpMessageHandler();

        mockHttp.Expect(usedInUrl)
            .WithExactQueryString("system.type[eq]=article")
            .With(req => !req.Headers.Contains("X-KC-Wait-For-Loading-New-Content"))
            .Respond(_ => CreateUsedInResponse(["parent_1"], continuationToken: "token_1"));
        mockHttp.Expect(usedInUrl)
            .WithExactQueryString("system.type[eq]=article")
            .WithHeaders("X-Continuation", "token_1")
            .With(req => !req.Headers.Contains("X-KC-Wait-For-Loading-New-Content"))
            .Respond(_ => CreateUsedInResponse(["parent_2"], continuationToken: null));

        var client = BuildClient(env, mockHttp);
        var query = client.GetItemUsedIn("my_item").Where(f => f.System("type").IsEqualTo("article"));

        var codenames = new List<string>();
        await foreach (var item in query.EnumerateAsync())
        {
            codenames.Add(item.System.Codename);
            if (item.System.Codename == "parent_1")
            {
                query.Where(f => f.System("language").IsEqualTo("de-DE")).WaitForLoadingNewContent();
            }
        }

        Assert.Equal(["parent_1", "parent_2"], codenames);
        mockHttp.VerifyNoOutstandingExpectation();
    }

    private static IDeliveryClient BuildClient(string env, MockHttpMessageHandler mockHttp)
    {
        var services = new ServiceCollection();
        services.AddDeliveryClient(
            new DeliveryOptions { EnvironmentId = env, EnableResilience = false },
            d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mockHttp));

        return services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();
    }

    private static HttpResponseMessage CreateUsedInResponse(IReadOnlyList<string> codenames, string? continuationToken)
    {
        var itemsJson = string.Join(",", codenames.Select(codename =>
            $"{{\"system\":{{\"id\":\"{Guid.NewGuid()}\",\"name\":\"{codename}\",\"codename\":\"{codename}\",\"type\":\"article\",\"last_modified\":\"2024-01-01T00:00:00Z\",\"language\":\"en-US\",\"collection\":\"default\",\"workflow\":\"default\",\"workflow_step\":\"published\"}}}}"));

        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent($"{{\"items\":[{itemsJson}]}}", Encoding.UTF8, "application/json")
        };

        if (!string.IsNullOrEmpty(continuationToken))
            response.Headers.Add("X-Continuation", continuationToken);

        return response;
    }
}
