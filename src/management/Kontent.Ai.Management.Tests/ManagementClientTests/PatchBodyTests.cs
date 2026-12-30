using AwesomeAssertions;
using Kontent.Ai.Management.Models.AssetFolders;
using Kontent.Ai.Management.Models.AssetFolders.Patch;
using Kontent.Ai.Management.Models.Collections;
using Kontent.Ai.Management.Models.Collections.Patch;
using Kontent.Ai.Management.Models.ContentModel.Patch;
using Kontent.Ai.Management.Models.Environments.Patch;
using Kontent.Ai.Management.Models.TaxonomyGroups;
using Kontent.Ai.Management.Models.TaxonomyGroups.Patch;
using Kontent.Ai.Management.Tests.Base;
using RichardSzalay.MockHttp;
using System.Text.Json.Nodes;

namespace Kontent.Ai.Management.Tests.ManagementClientTests;

/// <summary>
/// The PATCH bodies as literal JSON. Operations are declared as their base type, so one serialized by that type
/// instead of its own would be sent with nothing but its <c>op</c>.
/// </summary>
public class PatchBodyTests
{
    private static readonly Reference Target = Reference.ByCodename("target");
    private static readonly Reference First = Reference.ByCodename("first");
    private static readonly Reference Last = Reference.ByExternalId("last");

    private const string ContentModelBody = """
        [
          { "op": "addInto", "path": "/elements", "value": { "name": "Added" }, "before": { "codename": "first" }, "after": { "external_id": "last" } },
          { "op": "move", "path": "/elements/codename:target", "before": { "codename": "first" }, "after": { "external_id": "last" } },
          { "op": "remove", "path": "/elements/codename:target" },
          { "op": "replace", "path": "/name", "value": "Renamed" }
        ]
        """;

    private static readonly ContentModelOperationBaseModel[] ContentModelOperations =
    [
        new ContentModelAddIntoPatchModel { Path = "/elements", Value = new { name = "Added" }, Before = First, After = Last },
        new ContentModelMovePatchModel { Path = "/elements/codename:target", Before = First, After = Last },
        new ContentModelRemovePatchModel { Path = "/elements/codename:target" },
        new ContentModelReplacePatchModel { Path = "/name", Value = "Renamed" },
    ];

    [Fact]
    public Task ModifyContentType_SendsEveryOperationInFull()
        => AssertBody(client => client.ModifyContentTypeAsync(Target, ContentModelOperations), ContentModelBody);

    [Fact]
    public Task ModifyContentTypeSnippet_SendsEveryOperationInFull()
        => AssertBody(client => client.ModifyContentTypeSnippetAsync(Target, ContentModelOperations), ContentModelBody);

    [Fact]
    public Task ModifyAssetFolders_SendsEveryOperationInFull()
        => AssertBody(
            client => client.ModifyAssetFoldersAsync(
            [
                new AssetFolderAddIntoPatchModel { Reference = Target, Value = new AssetFolderHierarchy { Name = "Added" }, Before = First, After = Last },
                new AssetFolderRemovePatchModel { Reference = Target },
                new AssetFolderRenamePatchModel { Reference = Target, Value = "Renamed" },
            ]),
            """
            [
              { "op": "addInto", "reference": { "codename": "target" }, "value": { "name": "Added" }, "before": { "codename": "first" }, "after": { "external_id": "last" } },
              { "op": "remove", "reference": { "codename": "target" } },
              { "op": "rename", "reference": { "codename": "target" }, "value": "Renamed" }
            ]
            """);

    [Fact]
    public Task ModifyTaxonomyGroup_SendsEveryOperationInFull()
        => AssertBody(
            client => client.ModifyTaxonomyGroupAsync(Target,
            [
                new TaxonomyGroupAddIntoPatchModel { Reference = Target, Value = new TaxonomyTermCreateModel { Name = "Added", Terms = [] }, Before = First, After = Last },
                new TaxonomyGroupMovePatchModel { Reference = Target, Before = First, After = Last, Under = Reference.ByCodename("parent") },
                new TaxonomyGroupRemovePatchModel { Reference = Target },
                new TaxonomyGroupReplacePatchModel { Reference = Target, PropertyName = TaxonomyGroupPropertyName.Name, Value = "Renamed" },
            ]),
            """
            [
              { "op": "addInto", "reference": { "codename": "target" }, "value": { "name": "Added", "terms": [] }, "before": { "codename": "first" }, "after": { "external_id": "last" } },
              { "op": "move", "reference": { "codename": "target" }, "before": { "codename": "first" }, "after": { "external_id": "last" }, "under": { "codename": "parent" } },
              { "op": "remove", "reference": { "codename": "target" } },
              { "op": "replace", "reference": { "codename": "target" }, "property_name": "name", "value": "Renamed" }
            ]
            """);

    [Fact]
    public Task ModifyCollections_SendsEveryOperationInFull()
        => AssertBody(
            client => client.ModifyCollectionsAsync(
            [
                new CollectionAddIntoPatchModel { Value = new CollectionCreateModel { Name = "Added" }, Before = First, After = Last },
                new CollectionMovePatchModel { Reference = Target, Before = First, After = Last },
                new CollectionRemovePatchModel { Reference = Target },
                new CollectionReplacePatchModel { Reference = Target, PropertyName = CollectionPropertyName.Name, Value = "Renamed" },
            ]),
            """
            [
              { "op": "addInto", "value": { "name": "Added" }, "before": { "codename": "first" }, "after": { "external_id": "last" } },
              { "op": "move", "reference": { "codename": "target" }, "before": { "codename": "first" }, "after": { "external_id": "last" } },
              { "op": "remove", "reference": { "codename": "target" } },
              { "op": "replace", "reference": { "codename": "target" }, "property_name": "name", "value": "Renamed" }
            ]
            """);

    [Fact]
    public Task ModifyEnvironment_SendsEveryOperationInFull()
        => AssertBody(
            client => client.ModifyEnvironmentAsync([new EnvironmentRenamePatchModel { Value = "Renamed" }]),
            """[{ "op": "rename_environment", "value": "Renamed" }]""");

    [Fact]
    public async Task Operations_AreSentInFullFromAnyKindOfCollection()
    {
        var operation = new CollectionReplacePatchModel { Reference = Target, Value = "Renamed" };
        IEnumerable<CollectionOperationBaseModel>[] collections =
        [
            [operation],
            new List<CollectionOperationBaseModel> { operation },
            new[] { "Renamed" }.Select(name => operation with { Value = name }),
            new[] { operation },
        ];

        foreach (var operations in collections)
        {
            await AssertBody(
                client => client.ModifyCollectionsAsync(operations),
                """[{ "op": "replace", "reference": { "codename": "target" }, "property_name": "name", "value": "Renamed" }]""");
        }
    }

    // Only the request matters here, so the response is an empty 200 and the result is not looked at.
    private static async Task AssertBody(Func<IManagementClient, Task> modify, string expected)
    {
        var (client, mock) = MockClientFactory.Create();
        mock.Expect(HttpMethod.Patch, "*").CaptureBody(out var body).Respond(System.Net.HttpStatusCode.OK);

        await modify(client);

        body.Value.Should().NotBeNull();
        JsonNode.DeepEquals(JsonNode.Parse(body.Value), JsonNode.Parse(expected))
            .Should().BeTrue($"the body should be\n{expected}\nbut was\n{body.Value}");
    }
}
