using System.Text.Json.Serialization;
using Kontent.Ai.Delivery.Abstractions;
using Kontent.Ai.Delivery.Attributes;
using Kontent.Ai.Delivery.Generated;
using Microsoft.Extensions.DependencyInjection;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.ContentItems;

/// <summary>
/// Two generated content types that share a content type snippet can be read through one interface.
/// </summary>
public class SnippetInterfaceTests
{
    [Fact]
    public async Task ModelsImplementingASnippetInterface_ExposeTheirValuesThroughIt()
    {
        var environmentId = Guid.NewGuid().ToString();
        var mock = new MockHttpMessageHandler();
        mock.When($"https://deliver.kontent.ai/{environmentId}/items").Respond("application/json", Listing);
        var services = new ServiceCollection();
        services.AddSingleton<ITypeProvider, GeneratedTypeProvider>();
        services.AddDeliveryClient(
            new DeliveryOptions { EnvironmentId = environmentId },
            d => d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mock));
        var client = services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();

        var result = await client.GetItems().ExecuteAsync();

        Assert.True(result.IsSuccess);
        Assert.IsType<IContentItem<SnippetLandingPage>>(result.Value.Items[0], exactMatch: false);
        Assert.IsType<IContentItem<SnippetBlogPost>>(result.Value.Items[1], exactMatch: false);
        var metadata = result.Value.Items.Select(item => Assert.IsType<IContentItem<IMetadataSnippet>>(item, exactMatch: false).Elements).ToArray();
        Assert.Equal(["Landing title", "Post title"], metadata.Select(snippet => snippet.MetadataTitle));
        Assert.Equal(
            ["https://assets.example/landing.png", "https://assets.example/post.png"],
            metadata.Select(snippet => Assert.Single(snippet.MetadataImage!).Url));
    }

    private static string Item(string codename, string type, string title, string ownElement) =>
        $$"""
        {
          "system": {
            "id": "{{Guid.NewGuid()}}", "name": "{{codename}}", "codename": "{{codename}}", "language": "default", "type": "{{type}}",
            "collection": "default", "sitemap_locations": [], "last_modified": "2026-12-01T10:00:00Z", "workflow": "default", "workflow_step": "published"
          },
          "elements": {
            "metadata__title": { "type": "text", "name": "Title", "value": "{{title}}" },
            "metadata__image": { "type": "asset", "name": "Image", "value": [
              { "name": "{{codename}}.png", "description": null, "type": "image/png", "size": 1, "url": "https://assets.example/{{codename}}.png", "width": 1, "height": 1, "renditions": {} }
            ] },
            "{{ownElement}}": { "type": "text", "name": "{{ownElement}}", "value": "own" }
          }
        }
        """;

    private static readonly string Listing =
        $$"""
        {
          "items": [
            {{Item("landing", "snippet_landing_page", "Landing title", "headline")}},
            {{Item("post", "snippet_blog_post", "Post title", "perex")}}
          ],
          "modular_content": {},
          "pagination": { "skip": 0, "limit": 0, "count": 2, "next_page": "" }
        }
        """;
}

public interface IMetadataSnippet
{
    string? MetadataTitle { get; }

    IEnumerable<IAsset>? MetadataImage { get; }
}

[ContentTypeCodename("snippet_landing_page")]
public partial record SnippetLandingPage
{
    [JsonPropertyName("headline")]
    public string? Headline { get; init; }
    [JsonPropertyName("metadata__title")]
    public string? MetadataTitle { get; init; }
    [JsonPropertyName("metadata__image")]
    public IEnumerable<IAsset>? MetadataImage { get; init; }
}

public partial record SnippetLandingPage : IMetadataSnippet;

[ContentTypeCodename("snippet_blog_post")]
public partial record SnippetBlogPost
{
    [JsonPropertyName("perex")]
    public string? Perex { get; init; }
    [JsonPropertyName("metadata__title")]
    public string? MetadataTitle { get; init; }
    [JsonPropertyName("metadata__image")]
    public IEnumerable<IAsset>? MetadataImage { get; init; }
}

public partial record SnippetBlogPost : IMetadataSnippet;
