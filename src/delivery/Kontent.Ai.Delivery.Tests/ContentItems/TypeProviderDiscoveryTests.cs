using System.Diagnostics;
using Kontent.Ai.Common.Http;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Tests.Models.ContentTypes;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.ContentItems;

/// <summary>
/// Discovery starts from the entry assembly, which under a test runner is the runner. So this assembly, which has
/// models and a generated type provider like any application, is run as an application in a process of its own.
/// </summary>
public class TypeProviderDiscoveryTests
{
    [Fact]
    public async Task ClientWithoutARegisteredTypeProvider_FindsTheGeneratedOne()
    {
        using var application = Process.Start(new ProcessStartInfo("dotnet", [typeof(ModelsApplication).Assembly.Location])
        {
            WorkingDirectory = AppContext.BaseDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        })!;
        var output = application.StandardOutput.ReadToEndAsync();
        var error = application.StandardError.ReadToEndAsync();

        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        try
        {
            await application.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            application.Kill(entireProcessTree: true);
            throw;
        }

        Assert.True(application.ExitCode == 0, await error);
        Assert.Equal(
            ["item: Article", "linked item: Article", "typed query: 2 items"],
            (await output).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
    }
}

/// <summary>
/// The entry point of this assembly. Only <see cref="TypeProviderDiscoveryTests"/> runs it; a test runner loads the
/// assembly as a library.
/// </summary>
internal static class ModelsApplication
{
    private static async Task Main()
    {
        var env = Guid.NewGuid().ToString();
        using var mock = new MockHttpMessageHandler();
        // The SDK resolves its source once per process, from whichever request comes first. Only here is that one known.
        mock.When($"https://deliver.kontent.ai/{env}/items/brewing_basics")
            .WithHeaders("X-KC-SOURCE", $"Kontent.Ai.Delivery.Tests;{typeof(ModelsApplication).Assembly.GetProductVersion()}")
            .Respond("application/json", await ReadFixtureAsync("linked_items_cycle.json"));
        mock.When($"https://deliver.kontent.ai/{env}/items")
            .WithExactQueryString("system.type%5Beq%5D=article")
            .Respond("application/json", await ReadFixtureAsync("articles_sharing_a_linked_item.json"));
        await using var client = DeliveryClient.Create(
            new DeliveryOptions { EnvironmentId = env },
            d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mock));

        var item = (await client.GetItem("brewing_basics").ExecuteAsync()).Value.Item;
        var linked = (item as IContentItem<Article>)?.Elements.RelatedArticles?.Single();
        var articles = await client.GetItems<Article>().ExecuteAsync();

        Console.WriteLine($"item: {ModelOf(item)}");
        Console.WriteLine($"linked item: {ModelOf(linked)}");
        Console.WriteLine($"typed query: {articles.Value.Items.Count} items");
    }

    private static string? ModelOf(IContentItem? item) => item?.Elements?.GetType().Name;

    private static Task<string> ReadFixtureAsync(string fixture) =>
        File.ReadAllTextAsync(Path.Combine(Environment.CurrentDirectory, "Fixtures", "DeliveryClient", fixture));
}
