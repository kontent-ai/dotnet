using Kontent.Ai.Management.Models.AssetFolders;
using Kontent.Ai.Management.Models.AssetFolders.Patch;
using Kontent.Ai.Management.Models.AssetRenditions;
using Kontent.Ai.Management.Models.Assets;
using Kontent.Ai.Management.Models.Collections;
using Kontent.Ai.Management.Models.Collections.Patch;
using Kontent.Ai.Management.Models.Content;
using Kontent.Ai.Management.Models.CustomApps;
using Kontent.Ai.Management.Models.CustomApps.Patch;
using Kontent.Ai.Management.Models.Environments;
using Kontent.Ai.Management.Models.Environments.Patch;
using Kontent.Ai.Management.Models.ItemWithVariant;
using Kontent.Ai.Management.Models.Items;
using Kontent.Ai.Management.Models.LanguageVariants;
using Kontent.Ai.Management.Models.LanguageVariants.Elements;
using Kontent.Ai.Management.Models.Languages;
using Kontent.Ai.Management.Models.Languages.Patch;
using Kontent.Ai.Management.Models.PreviewConfiguration;
using Kontent.Ai.Management.Models.Publishing;
using Kontent.Ai.Management.Models.Spaces;
using Kontent.Ai.Management.Models.Spaces.Patch;
using Kontent.Ai.Management.Models.Subscription;
using Kontent.Ai.Management.Models.TaxonomyGroups;
using Kontent.Ai.Management.Models.TaxonomyGroups.Patch;
using Kontent.Ai.Management.Models.TypeSnippets;
using Kontent.Ai.Management.Models.TypeSnippets.Patch;
using Kontent.Ai.Management.Models.Types;
using Kontent.Ai.Management.Models.Types.Elements;
using Kontent.Ai.Management.Models.Types.Elements.DefaultValues;
using Kontent.Ai.Management.Models.Types.Patch;
using Kontent.Ai.Management.Models.Users;
using Kontent.Ai.Management.Models.VariantFilter;
using Kontent.Ai.Management.Models.Webhooks;
using Kontent.Ai.Management.Models.Webhooks.Triggers;
using Kontent.Ai.Management.Models.Webhooks.Triggers.Asset;
using Kontent.Ai.Management.Models.Webhooks.Triggers.ContentItem;
using Kontent.Ai.Management.Models.Webhooks.Triggers.ContentType;
using Kontent.Ai.Management.Models.Webhooks.Triggers.Language;
using Kontent.Ai.Management.Models.Webhooks.Triggers.Taxonomy;
using Kontent.Ai.Management.Models.Workflow;
using Kontent.Ai.Management.Tests.Base;

namespace Kontent.Ai.Management.Tests.CodeSamples;

/// <summary>
/// Source for Code examples being store in https://github.com/Kontent-ai-Learn/kontent-ai-learn-code-samples/tree/main/net/management-api-v2
/// </summary>
public class CmApiV2
{

    // IF YOU MAKE ANY CHANGE TO THIS FILE - ADJUST THE CODE SAMPLES AT
    // https://github.com/Kontent-ai-Learn/kontent-ai-learn-code-samples/tree/main/net/management-api-v2
    //
    // A section is published verbatim, so it must hold the sample and nothing else: it opens below the
    // mock client and closes above the assertions, both of which are test scaffolding. The id on the
    // opening marker is the join key with the file of the same name in that repository - do not rename
    // it casually.

    private const string SampleFolder = "CodeSamples";

    [Fact]
    public async Task DeleteAsset()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_delete_asset
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("fcbb12e6-66a3-4672-85d9-d502d16b8d9c"));
        // var identifier = Reference.ByExternalId("which-brewing-fits-you");

        (await client.DeleteAssetAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }


    [Fact]
    public async Task DeleteItem()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_delete_item
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"));
        // var identifier = Reference.ByCodename("my_article");
        // var identifier = Reference.ByExternalId("59713");

        (await client.DeleteContentItemAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task DeleteSnippet()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_delete_snippet
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("baf884be-531f-441f-ae88-64205efdd0f6"));
        // var identifier = Reference.ByCodename("metadata");
        // var identifier = Reference.ByExternalId("snippet-type-123");

        (await client.DeleteContentTypeSnippetAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task DeleteTaxonomyGroup()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_delete_taxonomy_group
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("0be13600-e57c-577d-8108-c8d860330985"));
        // var identifier = Reference.ByCodename("personas");
        // var identifier = Reference.ByExternalId("Tax-Group-123");

        (await client.DeleteTaxonomyGroupAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task DeleteType()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_delete_type
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("269202ad-1d9d-47fd-b3e8-bdb05b3e3cf0"));
        // var identifier = Reference.ByCodename("hosted_video");
        // var identifier = Reference.ByExternalId("Content-Type-123");

        (await client.DeleteContentTypeAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task DeleteLanguageVariant()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_delete_variant
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = LanguageVariantIdentifier.ByIds(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"), Guid.Parse("d1f95fde-af02-b3b5-bd9e-f232311ccab8"));
        // var identifier = LanguageVariantIdentifier.ByCodenames("my_article", "es-ES");

        (await client.DeleteLanguageVariantAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task DeleteWebhook()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_delete_webhook
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("d53360f7-79e1-42f4-a524-1b53a417d03e"));

        (await client.DeleteWebhookAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task DeleteWorkflow()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_delete_workflow
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("f9f28df0-9dec-4ee3-b087-c501e4b75347"));
        // var identifier = Reference.ByCodename("my_workflow");

        (await client.DeleteWorkflowAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task DeleteEnvironment()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_delete_environment
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        (await client.DeleteEnvironmentAsync()).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task DeleteCustomApp()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_delete_custom_app
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"));
        // var identifier = Reference.ByCodename("my_custom_app");

        (await client.DeleteCustomAppAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task DeleteSpace()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_delete_space
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("6291c693-f6e4-4a6b-ac67-5c31c32f9388"));
        // var identifier = Reference.ByCodename("space_1");

        (await client.DeleteSpaceAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task DeleteSubscriptionProject()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_delete_subscription_project
        // DocClientName: subscription
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var projectId = Guid.Parse("a7d24131-b0c5-4dda-ad78-c0b409951493");

        (await client.DeleteSubscriptionProjectAsync(projectId)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetAsset()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Asset.json");

        // DocSection: cm_api_v2_get_asset
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("fcbb12e6-66a3-4672-85d9-d502d16b8d9c"));
        // var identifier = Reference.ByCodename("which-brewing-fits-you");

        var response = (await client.GetAssetAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetAssets()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Assets.json");

        // DocSection: cm_api_v2_get_assets
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        IReadOnlyList<AssetModel> assets = (await client.ListAssetsAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Single(assets);
    }

    [Fact]
    public async Task GetRendition()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "AssetRendition.json");

        // DocSection: cm_api_v2_get_rendition
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = AssetRenditionIdentifier.ByIds(Guid.Parse("fcbb12e6-66a3-4672-85d9-d502d16b8d9c"), Guid.Parse("ce559491-0fc1-494b-96f3-244bc095de57"));
        // var identifier = new AssetRenditionIdentifier(Reference.ByExternalId("which-brewing-fits-you"), Reference.ByExternalId("hero-image-rendition"));

        var response = (await client.GetAssetRenditionAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetRenditions()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "AssetRenditions.json");

        // DocSection: cm_api_v2_get_renditions
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var assetReference = Reference.ById(Guid.Parse("fcbb12e6-66a3-4672-85d9-d502d16b8d9c"));
        // var assetReference = Reference.ByExternalId("which-brewing-fits-you");

        IReadOnlyList<AssetRenditionModel> renditions = (await client.ListAssetRenditionsAsync(assetReference)).EnsureSuccess();
        // EndDocSection

        Assert.Single(renditions);
    }

    [Fact]
    public async Task GetComponentsOfType()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "ContentItemsWithComponents.json");

        // DocSection: cm_api_v2_get_components_of_type
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("6434e475-5a29-4866-9fd1-6d1ca873f5be"));
        // var identifier = Reference.ByCodename("article");
        // var identifier = Reference.ByExternalId("my-article-id");

        IReadOnlyList<LanguageVariantModel> response = (await client.ListLanguageVariantsOfContentTypeWithComponentsAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetContentCollections()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Collections.json");

        // DocSection: cm_api_v2_get_content_collections
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.GetCollectionsAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Equal(2, response.Collections.Count());
    }

    [Fact]
    public async Task GetFolders()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "AssetFolders.json");

        // DocSection: cm_api_v2_get_asset_folders
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.GetAssetFoldersAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Equal(2, response.Folders.Count());
        Assert.Single(response.Folders.First().Folders!);
    }

    [Fact]
    public async Task GetItem()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "ContentItem.json");

        // DocSection: cm_api_v2_get_item
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"));
        // var identifier = Reference.ByCodename("my_article");
        // var identifier = Reference.ByExternalId("59713");

        var response = (await client.GetContentItemAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }


    [Fact]
    public async Task GetItems()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "ContentItems.json");

        // DocSection: cm_api_v2_get_items
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        IReadOnlyList<ContentItemModel> response = (await client.ListContentItemsAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Single(response);
    }

    [Fact]
    public async Task GetLanguage()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Language.json");

        // DocSection: cm_api_v2_get_language
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("2ea66788-d3b8-5ff5-b37e-258502e4fd5d"));
        // var identifier = Reference.ByCodename("de-DE");
        // var identifier = Reference.ByExternalId("standard-german");

        var response = (await client.GetLanguageAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetLanguages()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Languages.json");

        // DocSection: cm_api_v2_get_languages
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.ListLanguagesAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Single(response);
    }

    [Fact]
    public async Task GetEnvironmentInformation()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Project.json");

        // DocSection: cm_api_v2_get_environment_information
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.GetEnvironmentInformationAsync()).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetSnippet()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Snippet.json");

        // DocSection: cm_api_v2_get_snippet
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("baf884be-531f-441f-ae88-64205efdd0f6"));
        // var identifier = Reference.ByCodename("metadata");
        // var identifier = Reference.ByExternalId("snippet-type-123");

        var response = (await client.GetContentTypeSnippetAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetSnippets()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Snippets.json");

        // DocSection: cm_api_v2_get_snippets
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        IReadOnlyList<ContentTypeSnippetModel> response = (await client.ListContentTypeSnippetsAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Single(response);
    }

    [Fact]
    public async Task GetTaxonomyGroup()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "TaxonomyGroup.json");

        // DocSection: cm_api_v2_get_taxonomy_group
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("0be13600-e57c-577d-8108-c8d860330985"));
        // var identifier = Reference.ByCodename("personas");
        // var identifier = Reference.ByExternalId("Tax-Group-123");

        var response = (await client.GetTaxonomyGroupAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetTaxonomyGroups()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "TaxonomyGroups.json");

        // DocSection: cm_api_v2_get_taxonomy_groups
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.ListTaxonomyGroupsAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Single(response);
    }

    [Fact]
    public async Task GetContentType()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "ContentType.json");

        // DocSection: cm_api_v2_get_type
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("269202ad-1d9d-47fd-b3e8-bdb05b3e3cf0"));
        // var identifier = Reference.ByCodename("new_article");
        // var identifier = Reference.ByExternalId("article");

        var response = (await client.GetContentTypeAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetContentTypes()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "ContentTypes.json");

        // DocSection: cm_api_v2_get_types
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net

        IReadOnlyList<ContentTypeModel> response = (await client.ListContentTypesAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Single(response);
    }

    [Fact]
    public async Task GetLanguageVariant()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "LanguageVariant.json");

        // DocSection: cm_api_v2_get_variant
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = LanguageVariantIdentifier.ByIds(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"), Guid.Parse("d1f95fde-af02-b3b5-bd9e-f232311ccab8"));
        // var identifier = LanguageVariantIdentifier.ByCodenames("on_roasts", "es-ES");

        var response = (await client.GetLanguageVariantAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetPublishedLanguageVariant()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "LanguageVariant.json");

        // DocSection: cm_api_v2_get_published_variant
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = LanguageVariantIdentifier.ByIds(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"), Guid.Parse("d1f95fde-af02-b3b5-bd9e-f232311ccab8"));
        // var identifier = LanguageVariantIdentifier.ByCodenames("on_roasts", "es-ES");

        var response = (await client.GetPublishedLanguageVariantAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetLanguageVariants()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "LanguageVariants.json");

        // DocSection: cm_api_v2_get_variants
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"));
        // var identifier = Reference.ByCodename("on_roasts");
        // var identifier = Reference.ByExternalId("59713");

        var response = (await client.ListLanguageVariantsByItemAsync(identifier)).EnsureSuccess();
        // EndDocSection

        Assert.Single(response);
    }

    [Fact]
    public async Task GetLanguageVariantsByType()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "LanguageVariantsOfType.json");

        // DocSection: cm_api_v2_get_variants_of_type
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("b7aa4a53-d9b1-48cf-b7a6-ed0b182c4b89"));
        // var identifier = Reference.ByCodename("article");
        // var identifier = Reference.ByExternalId("my-article-id");

        IReadOnlyList<LanguageVariantModel> response = (await client.ListLanguageVariantsByTypeAsync(identifier)).EnsureSuccess();
        // EndDocSection

        Assert.Single(response);
    }

    // Same endpoint and identifier as GetComponentsOfType, which is the one the docs extract under
    // cm_api_v2_get_components_of_type; this one stays as a test over a different fixture.
    [Fact]
    public async Task GetVariantsWithComponentsOfType()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "LanguageVariantsOfType.json");

        var identifier = Reference.ById(Guid.Parse("6434e475-5a29-4866-9fd1-6d1ca873f5be"));
        // var identifier = Reference.ByCodename("article");
        // var identifier = Reference.ByExternalId("my-article-id");

        IReadOnlyList<LanguageVariantModel> response = (await client.ListLanguageVariantsOfContentTypeWithComponentsAsync(identifier)).EnsureSuccess();

        Assert.Single(response);
    }

    [Fact]
    public async Task GetWebhook()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Webhook.json");

        // DocSection: cm_api_v2_get_webhook
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("5df74e27-1213-484e-b9ae-bcbe90bd5990"));

        var response = (await client.GetWebhookAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetWebhooks()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Webhooks.json");

        // DocSection: cm_api_v2_get_webhooks
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.ListWebhooksAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Single(response);
    }

    [Fact]
    public async Task GetWorkflows()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Workflows.json");

        // DocSection: cm_api_v2_get_workflows
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.ListWorkflowsAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Equal(2, response.Count);
    }


    [Fact]
    public async Task GetWorkflowSteps()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Workflows.json");

        // DocSection: cm_api_v2_get_workflow_steps
        // DocReview: documents Retrieve workflow steps, deprecated since 2022 and never in the SDK; it reads the default workflow's steps from cm_api_v2_get_workflows instead
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        IReadOnlyList<WorkflowModel> workflows = (await client.ListWorkflowsAsync()).EnsureSuccess();
        var workflowSteps = workflows.Single(workflow => workflow.Codename == "default").Steps;
        // EndDocSection

        Assert.NotEmpty(workflowSteps);
    }

    [Fact]
    public async Task GetRole()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "ProjectRole.json");

        // DocSection: cm_api_v2_get_role
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("a23d3727-3b16-4d94-9eb0-85225d29cfef"));
        //var identifier = Reference.ByCodename("project-manager");

        var response = (await client.GetEnvironmentRoleAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetRoles()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "ProjectRoles.json");

        // DocSection: cm_api_v2_get_roles
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.ListEnvironmentRolesAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Equal(2, response.Count);
    }

    [Fact]
    public async Task GetSubscriptionUser()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "SubscriptionUser.json");

        // DocSection: cm_api_v2_get_subscription_user
        // DocClientName: subscription
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = UserIdentifier.ByEmail("user@kontent.ai");
        // var identifier = UserIdentifier.ById("usr_0vKjTCH2TkO687K3y3bKNS");

        var response = (await client.GetSubscriptionUserAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetSubscriptionUsers()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "SubscriptionUsers.json");

        // DocSection: cm_api_v2_get_subscription_users
        // DocClientName: subscription
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.ListSubscriptionUsersAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Equal(2, response.Count);
    }

    [Fact]
    public async Task GetSubscriptionProjects()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "SubscriptionProjects.json");

        // DocSection: cm_api_v2_get_subscription_projects
        // DocClientName: subscription
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.ListSubscriptionProjectsAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Equal(2, response.Count);
    }

    [Fact]
    public async Task GetSubscriptionProject()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "SubscriptionProject.json");

        // DocSection: cm_api_v2_get_subscription_project
        // DocClientName: subscription
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var projectId = Guid.Parse("a7d24131-b0c5-4dda-ad78-c0b409951493");

        var response = (await client.GetSubscriptionProjectAsync(projectId)).EnsureSuccess();
        // EndDocSection

        Assert.Equal("Sample project", response.Name);
    }

    [Fact]
    public async Task GetSubscriptionDatacenters()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "SubscriptionDatacenters.json");

        // DocSection: cm_api_v2_get_subscription_datacenters
        // DocClientName: subscription
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.ListSubscriptionDatacentersAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Equal(4, response.Count);
    }

    [Fact]
    public async Task GetEnvironmentCloningState()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "EnvironmentCloningState.json");

        // DocSection: cm_api_v2_get_environment_status
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.GetEnvironmentCloningStateAsync()).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetValidationTask()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "AsyncValidationTask.json");

        // DocSection: mapi_v2_get_validation_task
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.GetAsyncValidationTaskAsync(Guid.Parse("88d94fed-4899-4944-9b4b-c919b11a9db0"))).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetValidationIssues()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "AsyncValidationTaskIssues.json");

        // DocSection: mapi_v2_get_validation_issues
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.ListAsyncValidationTaskIssuesAsync(Guid.Parse("88d94fed-4899-4944-9b4b-c919b11a9db0"))).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetCustomApp()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "CustomApp.json");

        // DocSection: cm_api_v2_get_custom_app
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"));
        // var identifier = Reference.ByCodename("custom_app_codename");

        var response = (await client.GetCustomAppAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetCustomApps()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "CustomApps.json");

        // DocSection: cm_api_v2_get_custom_apps
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        IReadOnlyList<CustomAppModel> response = (await client.ListCustomAppsAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Equal(3, response.Count);
    }

    [Fact]
    public async Task GetPreviewConfiguration()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PreviewConfiguration.json");

        // DocSection: cm_api_v2_get_preview_configuration
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.GetPreviewConfigurationAsync()).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetSpace()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Space.json");

        // DocSection: cm_api_v2_get_space
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("6291c693-f6e4-4a6b-ac67-5c31c32f9388"));
        // var identifier = Reference.ByCodename("space_1");

        var response = (await client.GetSpaceAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task GetSpaces()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Spaces.json");

        // DocSection: cm_api_v2_get_spaces
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        IReadOnlyList<SpaceModel> response = (await client.ListSpacesAsync()).EnsureSuccess();
        // EndDocSection

        Assert.Equal(3, response.Count);
    }

    [Fact]
    public async Task GetLanguageVariantsByCollection()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "LanguageVariantsPage.json");

        // DocSection: cm_api_v2_get_variants_by_collection
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("3c70b0cc-d9d8-4c9d-a01f-47a2d677fdd5"));
        // var identifier = Reference.ByCodename("important_collection");
        // var identifier = Reference.ByExternalId("external-collection");

        IReadOnlyList<LanguageVariantModel> response = (await client.ListLanguageVariantsByCollectionAsync(identifier)).EnsureSuccess();
        // EndDocSection

        Assert.NotEmpty(response);
    }

    [Fact]
    public async Task GetLanguageVariantsBySpace()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "LanguageVariantsPage.json");

        // DocSection: cm_api_v2_get_variants_by_space
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("6291c693-f6e4-4a6b-ac67-5c31c32f9388"));
        // var identifier = Reference.ByCodename("space_1");

        IReadOnlyList<LanguageVariantModel> response = (await client.ListLanguageVariantsBySpaceAsync(identifier)).EnsureSuccess();
        // EndDocSection

        Assert.NotEmpty(response);
    }

    [Fact]
    public async Task PatchAssetFolders()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PatchAssetsFolderResponse.json");

        // DocSection: cm_api_v2_patch_asset_folders
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.ModifyAssetFoldersAsync(
        [
            new AssetFolderAddIntoPatchModel
            {
                Reference = Reference.ByExternalId("folder-with-shared-asset"),
                Value = new AssetFolderHierarchy
                {
                    ExternalId = "folder-with-shared-assets",
                    Name = "Shared assets",
                    Codename = "shared_assets",
                },
                Before = Reference.ByExternalId("folder-with-downloadable-assets")
            },
            new AssetFolderRemovePatchModel
            {
                Reference = Reference.ByExternalId("folder-with-archived-assets")
            },
            new AssetFolderRenamePatchModel
            {
                Reference = Reference.ByCodename("folder_documents"),
                Value = "Legal documents"
            }
        ])).EnsureSuccess();
        // EndDocSection

        Assert.Equal(3, response.Folders.Count());
        Assert.Single(response.Folders.Skip(1).First().Folders!);
    }

    [Fact]
    public async Task PatchContentCollections()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Collections.json");

        // DocSection: cm_api_v2_patch_content_collections
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.ModifyCollectionsAsync(
        [
            new CollectionAddIntoPatchModel
            {
                Value = new CollectionCreateModel
                {
                    ExternalId = "another-collection",
                    Name = "Another collection",
                    Codename = "another_collection_codename"
                },
                After = Reference.ByCodename("second_collection")
            },
            new CollectionMovePatchModel
            {
                Reference = Reference.ByCodename("important_collection"),
                Before = Reference.ByCodename("first_collection")
            },
            new CollectionRemovePatchModel
            {
                Reference = Reference.ByCodename("extra_collection")
            },
            new CollectionReplacePatchModel
            {
                Value = "A new name",
                Reference = Reference.ByCodename("second_collection")
            }
        ])).EnsureSuccess();
        // EndDocSection

        Assert.Equal(2, response.Collections.Count());
    }

    [Fact]
    public async Task PatchLanguage()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PatchLanguageResponse.json");

        // DocSection: cm_api_v2_patch_language
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("2ea66788-d3b8-5ff5-b37e-258502e4fd5d"));
        // var identifier = Reference.ByCodename("de-DE");
        // var identifier = Reference.ByExternalId("standard-german");


        var response = (await client.ModifyLanguageAsync(identifier,
        [
            LanguagePatch.FallbackLanguage(Reference.ByCodename("en-US")),
            LanguagePatch.Name("Deutsch"),
        ])).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PatchSnippet()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PatchSnippetResponse.json");

        // DocSection: cm_api_v2_patch_snippet
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("baf884be-531f-441f-ae88-64205efdd0f6"));
        // var identifier = Reference.ByCodename("my_metadata_snippet");
        // var identifier = Reference.ByExternalId("my-metadata-snippet-id");

        var response = (await client.ModifyContentTypeSnippetAsync(identifier,
        [
            ContentTypeSnippetPatch.ReplaceName("A new snippet name"),
            ContentTypeSnippetPatch.ReplaceGuidelines(
                Reference.ByCodename("my_metadata__my_meta_description"),
                "Length: 70-150 characters."),
            ContentTypeSnippetPatch.AddElement(new TextElementMetadataModel
            {
                Name = "My meta title",
                Guidelines = "Length: 30–60 characters.",
                ExternalId = "my-meta-title-id"
            }),
            ContentTypeSnippetPatch.RemoveElement(Reference.ById(Guid.Parse("0b2015d0-16ae-414a-85f9-7e1a4b3a3eae"))),
            ContentTypeSnippetPatch.RemoveOption(
                Reference.ByExternalId("my-multiple-choice-id"),
                Reference.ByCodename("my_option")),
            ContentTypeSnippetPatch.MoveElementAfter(
                Reference.ByCodename("my_metadata_snippet__my_meta_title"),
                Reference.ByCodename("my_metadata_snippet__my_meta_description")),
            ContentTypeSnippetPatch.MoveOptionBefore(
                Reference.ByExternalId("my-multiple-choice-id"),
                Reference.ById(Guid.Parse("8e6ec8b1-6510-4b9b-b4be-6c977f4bdfbc")),
                Reference.ById(Guid.Parse("6bfe5a60-5cc2-4303-8f72-9cc53431046b")))
        ])).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PatchTaxonomyGroup()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PatchTaxonomyGroupResponse.json");

        // DocSection: cm_api_v2_patch_taxonomy_group
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("0be13600-e57c-577d-8108-c8d860330985"));
        // var identifier = Reference.ByCodename("personas");
        // var identifier = Reference.ByExternalId("Tax-Group-123");

        var response = (await client.ModifyTaxonomyGroupAsync(identifier,
        [
            TaxonomyGroupPatch.ReplaceName(identifier, "Categories"),
            TaxonomyGroupPatch.ReplaceCodename(identifier, "category"),
            TaxonomyGroupPatch.ReplaceTerms(Reference.ByCodename("first_term"),
                new TaxonomyTermCreateModel
                {
                    Name = "Second-level taxonomy term",
                    Codename = "second_term",
                    Terms =
                    [
                        new TaxonomyTermCreateModel
                        {
                            Name = "Third-level taxonomy term",
                        }
                    ]
                }),
            new TaxonomyGroupRemovePatchModel
            {
                Reference = Reference.ByExternalId("unused-taxonomy-term")
            },
            new TaxonomyGroupAddIntoPatchModel
            {
                Reference = Reference.ByCodename("second_term"),
                Value = new TaxonomyTermCreateModel
                {
                    Name = "New taxonomy term",
                    ExternalId = "my-new-term",
                }
            },
            new TaxonomyGroupMovePatchModel
            {
                Reference = Reference.ByExternalId("my-new-term"),
                Before = Reference.ByCodename("first_term")
            }
        ])).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PatchContentType()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PatchContentTypeResponse.json");

        // DocSection: cm_api_v2_patch_type
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("0be13600-e57c-577d-8108-c8d860330985"));
        // var identifier = Reference.ByCodename("my_article");
        // var identifier = Reference.ByExternalId("my-article-id");

        var response = (await client.ModifyContentTypeAsync(identifier,
        [
            ContentTypePatch.ReplaceName("A new type name"),
            ContentTypePatch.ReplaceGuidelines(
                Reference.ByCodename("my_text_element"),
                "Here you can tell users how to fill in the element."),
            ContentTypePatch.ReplaceDefault(
                Reference.ByCodename("my_text_element"),
                new TextElementDefaultValueModel("This is a default value of the text element.")),
            ContentTypePatch.AddElement(new TextElementMetadataModel
            {
                Name = "My title",
                Guidelines = "Title of the article in plain text.",
                ExternalId = "my-title-id",
            }),
            ContentTypePatch.RemoveElement(Reference.ById(Guid.Parse("0b2015d0-16ae-414a-85f9-7e1a4b3a3eae"))),
            ContentTypePatch.MoveElementAfter(
                Reference.ByCodename("my_text_element"),
                Reference.ByExternalId("my-title-id")),
            ContentTypePatch.MoveOptionBefore(
                Reference.ByExternalId("my-multiple-choice-id"),
                Reference.ById(Guid.Parse("d66ffa49-86ff-eeaa-c33b-e5d9eefe8b81")),
                Reference.ById(Guid.Parse("523e6231-8d80-a158-3601-dffde4e64a78")))
        ])).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PatchEnvironment()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Environment.json");

        // DocSection: cm_api_v2_patch_environment
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.ModifyEnvironmentAsync(
        [
            new EnvironmentRenamePatchModel
            {
                Value = "My Little Production"
            }
        ])).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PatchCustomApp()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PatchCustomAppResponse.json");

        // DocSection: cm_api_v2_patch_custom_app
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"));
        // var identifier = Reference.ByCodename("my_custom_app");

        var response = (await client.ModifyCustomAppAsync(identifier,
        [
            CustomAppPatch.AddAllowedRole(Reference.ByCodename("new_allowed_role_codename_to_add")),
            CustomAppPatch.RemoveAllowedRole(Reference.ByCodename("allowed_role_codename_to_remove")),
            CustomAppPatch.ReplaceName("New Custom App Name"),
            CustomAppPatch.ReplaceCodename("new_custom_app_codename"),
            CustomAppPatch.ReplaceSourceUrl("https://newcustomapplication.net"),
            CustomAppPatch.ReplaceConfig(null),
            CustomAppPatch.ReplaceAllowedRoles(
                Reference.ByCodename("allowed_role_codename"),
                Reference.ById(Guid.Parse("f8f0b5cb-f5b7-42e8-af85-fbdab3ddfacf"))),
            CustomAppPatch.ReplaceDisplayMode(CustomAppDisplayMode.Dialog),
        ])).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PatchSpace()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PatchSpaceResponse.json");

        // DocSection: cm_api_v2_patch_space
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ById(Guid.Parse("6291c693-f6e4-4a6b-ac67-5c31c32f9388"));
        // var identifier = Reference.ByCodename("space_1");

        var response = (await client.ModifySpaceAsync(identifier,
        [
            SpacePatch.Name("New space name"),
            SpacePatch.Codename("new_space_codename"),
            SpacePatch.RootItem(Reference.ById(Guid.Parse("1024356f-858f-421a-b804-07c6bfe10ce5"))),
            SpacePatch.Collections(Reference.ByCodename("first_collection"), Reference.ByCodename("extra_collection")),
        ])).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostAsset()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PostAssetResponse.json");

        // DocSection: cm_api_v2_post_asset
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.CreateAssetAsync(new AssetCreateModel
        {
            FileReference = new FileReference
            {
                Id = "fcbb12e6-66a3-4672-85d9-d502d16b8d9c"
            },
            Collection = new AssetCollectionReference { Reference = Reference.ByCodename("first_collection") },
            Folder = Reference.ByExternalId("another-folder"),
            Title = "Coffee Brewing Techniques",
            ExternalId = "which-brewing-fits-you",
            Descriptions =
            [
                new AssetDescription
                {
                    Language = Reference.ByCodename("en-US"),
                    Description = "Coffee Brewing Techniques"
                },
                new AssetDescription
                {
                    Language = Reference.ByCodename("es-ES"),
                    Description = "Técnicas para hacer café"
                }
            ],
            Elements =
            [
                new AssetTaxonomyElement
                {
                    Element = Reference.ByCodename("taxonomy-categories"),
                    Value =
                    [
                        Reference.ByCodename("coffee"),
                        Reference.ByCodename("brewing"),
                    ]
                }
            ]
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostAssetFolders()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PostAssetFoldersResponse.json");

        // DocSection: cm_api_v2_post_asset_folders
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.CreateAssetFoldersAsync(new AssetFolderCreateModel
        {
            Folders =
            [
                new AssetFolderHierarchy
                {
                    Name = "Top level folder",
                    ExternalId = "top-folder",
                    Codename = "top_folder",
                    Folders =
                    [
                        new AssetFolderHierarchy
                        {
                            Name = "Second level folder",
                            ExternalId = "second-folder",
                        }
                    ]
                }
            ]
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostAssetRendition()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "AssetRendition.json");

        // DocSection: cm_api_v2_post_rendition
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var assetReference = Reference.ById(Guid.Parse("fcbb12e6-66a3-4672-85d9-d502d16b8d9c"));
        // var assetReference = Reference.ByExternalId("which-brewing-fits-you");

        var response = (await client.CreateAssetRenditionAsync(assetReference, new AssetRenditionCreateModel
        {
            ExternalId = "hero-image-rendition",
            Transformation = new RectangleResizeTransformation
            {
                CustomWidth = 120,
                CustomHeight = 240,
                X = 300,
                Y = 200,
                Width = 360,
                Height = 720,
            }
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostFile()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PostFileResponse.json");

        // DocSection: cm_api_v2_post_file
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var filePath = "Data/which-brewing-fits-you-1080px.jpg";
        var contentType = "image/jpeg";

        // Binary file reference to be used when adding a new asset
        var response = (await client.UploadFileAsync(new FileContentSource(filePath, contentType))).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostItem()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PostItemResponse.json");

        // DocSection: cm_api_v2_post_item
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.CreateContentItemAsync(new ContentItemCreateModel
        {
            Name = "On Roasts",
            Codename = "my_article",
            Type = Reference.ByCodename("article"),
            Collection = Reference.ByDefaultCodename(),
            ExternalId = "59713",
        })).EnsureSuccess();
        // EndDocSection
    }


    [Fact]
    public async Task PostLanguage()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PostLanguageResponse.json");

        // DocSection: cm_api_v2_post_language
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.CreateLanguageAsync(new LanguageCreateModel
        {
            Name = "German (Germany)",
            Codename = "de-DE",
            IsActive = true,
            FallbackLanguage = Reference.ByCodename("de-AT"),
            ExternalId = "standard-german"
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostSnippet()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PostSnippetResponse.json");

        // DocSection: cm_api_v2_post_snippet
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.CreateContentTypeSnippetAsync(new ContentTypeSnippetCreateModel
        {
            Name = "metadata",
            Codename = "my_metadata",
            ExternalId = "snippet-item-123",
            Elements =
            [
                new TextElementMetadataModel
                {
                    Name = "Meta title",
                    Codename = "my_metadata__meta_title",
                    Guidelines = "Length: 30-60 characters",
                    ExternalId = "meta_title",
                },
                new TextElementMetadataModel
                {
                    Name = "Meta description",
                    Codename = "my_metadata__meta_description",
                    Guidelines = "Length: 70-11500 characters",
                    ExternalId = "meta_description",
                }
            ]
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostTaxonomyGroup()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PostTaxonomyGroupResponse.json");

        // DocSection: cm_api_v2_post_taxonomy_group
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.CreateTaxonomyGroupAsync(new TaxonomyGroupCreateModel
        {
            Name = "Personas",
            ExternalId = "Tax-Group-123",
            Codename = "people",
            Terms =
            [
                new TaxonomyTermCreateModel
                {
                    Name = "Coffee expert",
                    Codename = "expert",
                    ExternalId = "Tax-term-456",
                    Terms =
                    [
                        new TaxonomyTermCreateModel
                        {
                            Name = "Barista",
                            ExternalId = "Tax-term-789",
                        },
                        new TaxonomyTermCreateModel
                        {
                            Name = "Cafe owner",
                            ExternalId = "Tax-term-101",
                        }
                    ]
                },
                new TaxonomyTermCreateModel
                {
                    Name = "Coffee enthusiast",
                    Codename = "enthusiast",
                    ExternalId = "Tax-term-112",
                    Terms =
                    [
                        new TaxonomyTermCreateModel
                        {
                            Name = "Coffee lover",
                            ExternalId = "Tax-term-131",
                            Codename = "lover",
                        },
                        new TaxonomyTermCreateModel
                        {
                            Name = "Coffee blogger",
                            ExternalId = "Tax-term-145",
                            Codename = "blogger",
                        }
                    ]
                }
            ]
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostType()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PostTypeResponse.json");

        // DocSection: cm_api_v2_post_type
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.CreateContentTypeAsync(new ContentTypeCreateModel
        {
            ExternalId = "article",
            Name = "Article",
            Codename = "my_article",
            ContentGroups =
            [
                new ContentGroupModel
                {
                    Name = "Article Copy",
                    ExternalId = "article-copy",
                },
                new ContentGroupModel
                {
                    Name = "Author",
                    Codename = "author",
                }
            ],
            Elements =
            [
                new TextElementMetadataModel
                {
                    Name = "Article title",
                    Codename = "title",
                    ContentGroup = Reference.ByExternalId("article-copy"),
                    DefaultValue = new TextElementDefaultValueModel("This is the default value of the text element.")
                },
                new RichTextElementMetadataModel
                {
                    Name = "Article body",
                    Codename = "body",
                    ContentGroup = Reference.ByExternalId("article-copy"),
                },
                new RichTextElementMetadataModel
                {
                    Name = "Author bio",
                    Codename = "bio",
                    AllowedBlocks = [RichTextBlockType.Images, RichTextBlockType.Text],
                    ContentGroup = Reference.ByCodename("author"),
                },
            ]
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostValidate()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PostValidateResponse.json");

        // DocSection: cm_api_v2_post_validate
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.ValidateEnvironmentAsync()).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostWebhook()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PostWebhookResponse.json");

        // DocSection: cm_api_v2_post_webhook
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.CreateWebhookAsync(new WebhookCreateModel
        {
            Name = "Example webhook",
            Url = "https://example.com/webhook",
            Secret = "secret_key",
            Headers =
            [
                new CustomHeaderModel
                {
                    Key = "key1",
                    Value = "value1"
                },
                new CustomHeaderModel
                {
                    Key = "key2",
                    Value = "value2"
                }
            ],
            DeliveryTriggers = new DeliveryTriggersModel
            {
                ContentType = new ContentTypeTriggerModel
                {
                    Enabled = true,
                    Actions =
                    [
                        new ContentTypeActionModel { Action = ContentTypeAction.Created },
                        new ContentTypeActionModel { Action = ContentTypeAction.Changed },
                        new ContentTypeActionModel { Action = ContentTypeAction.Deleted }
                    ],
                    Filters = new ContentTypeFiltersModel
                    {
                        ContentTypes = [Reference.ById(Guid.Parse("dd1439d5-4ee2-4895-a4e4-5b0d9d8c754e"))]
                    }
                },
                ContentItem = new ContentItemTriggerModel
                {
                    Enabled = true,
                    Actions =
                    [
                        new ContentItemActionModel
                        {
                            Action = ContentItemAction.Deleted,
                            TransitionTo =
                            [
                                new ContentItemWorkflowTransition
                                {
                                    Workflow = Reference.ById(Guid.Parse("88ac5e6e-1c5c-4638-96e1-0d61221ad5bf")),
                                    Step = Reference.ById(Guid.Parse("b4363ccd-8f21-45fd-a840-5843d7b7f008"))
                                }
                            ]
                        }
                    ],
                    Filters = new ContentItemFiltersModel
                    {
                        Languages = [Reference.ById(Guid.Parse("1aeb9220-f167-4f8e-a7db-1bfec365fa80"))]
                    }
                },
                Taxonomy = new TaxonomyTriggerModel
                {
                    Enabled = true,
                    Actions =
                    [
                        new TaxonomyActionModel { Action = TaxonomyAction.TermChanged },
                        new TaxonomyActionModel { Action = TaxonomyAction.MetadataChanged }
                    ],
                    Filters = new TaxonomyFiltersModel
                    {
                        Taxonomies = [Reference.ById(Guid.Parse("dd1439d5-4ee2-4895-a4e4-5b0d9d8c754e"))]
                    }
                },
                Asset = new AssetTriggerModel
                {
                    Enabled = true,
                    Actions =
                    [
                        new AssetActionModel { Action = AssetAction.Created },
                        new AssetActionModel { Action = AssetAction.Changed }
                    ]
                },
                Language = new LanguageTriggerModel
                {
                    Enabled = true,
                    Actions =
                    [
                        new LanguageActionModel { Action = LanguageAction.Created }
                    ],
                    Filters = new LanguageFiltersModel
                    {
                        Languages = [Reference.ById(Guid.Parse("1aeb9220-f167-4f8e-a7db-1bfec365fa80"))]
                    }
                },
                Slot = DeliverySlot.Preview,
                Events =  WebhookEvents.Specific
            }
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostWorkflow()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Workflow.json");

        // DocSection: cm_api_v2_post_workflow
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.CreateWorkflowAsync(new WorkflowUpsertModel
        {
            Name = "My workflow",
            Codename = "my_workflow",
            Scopes =
            [
                new()
                {
                    ContentTypes = [Reference.ById(Guid.Parse("1aeb9220-f167-4f8e-a7db-1bfec365fa80")), Reference.ByCodename("article")],
                    Collections = [Reference.ById(Guid.Parse("b15b6050-80d8-406d-bf21-3012e4ad0ac5")), Reference.ByCodename("marketing")]
                }
            ],
            Steps =
            [
                new()
                {
                    Name = "First step",
                    Codename = "first_step",
                    Color = WorkflowStepColor.SkyBlue,
                    TransitionsTo = [new() { Step = Reference.ByCodename("second_step") }]
                },
                new()
                {
                    Name = "Second step",
                    Codename = "second_step",
                    Color = WorkflowStepColor.Rose,
                    TransitionsTo = [new() { Step = Reference.ByCodename("published") }],
                    RoleIds = [Guid.Parse("e796887c-38a1-4ab2-a999-c40861bb7a4b")]
                }
            ],
            PublishedStep = new WorkflowPublishedStepUpsertModel
            {
                UnpublishRoleIds = [Guid.Parse("e796887c-38a1-4ab2-a999-c40861bb7a4b")]
            },
            ArchivedStep = new WorkflowArchivedStepUpsertModel()
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostUser()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "ProjectUser.json");

        // DocSection: cm_api_v2_post_user
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.InviteUserIntoEnvironmentAsync(new UserInviteModel
        {
            Email = "user@example.com",
            CollectionGroups =
            [
                new UserCollectionGroup
                {
                    Collections =
                    [
                        Reference.ByDefaultId(),
                        Reference.ById(Guid.Parse("28b68213-d636-4b01-9fd1-988b93789e17"))
                    ],
                    Roles =
                    [
                        new UserRoleModel
                        {
                            Id = Guid.Parse("f58733b9-520b-406b-9d45-eb15a2baee96"),
                            Languages = [Reference.ById(Guid.Parse("7df9a691-cf29-402d-9598-66273e7561b7"))]
                        }
                    ]
                }
            ]
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostCloneEnvironment()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "ClonedEnvironment.json");

        // DocSection: cm_api_v2_clone_environment
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.CloneEnvironmentAsync(new EnvironmentCloneModel
        {
            Name = "New environment",
            RolesToActivate = [Guid.Parse("ee483b59-5a24-4010-b277-ae224c34bc71")],
            CopyDataOptions = new CopyDataOptions
            {
                ContentItemsAssets = true,
                ContentItemVersionHistory = false
            }
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostValidateEnvironment()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "AsyncValidationTask.json");

        // DocSection: mapi_v2_post_validate_async
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.InitiateEnvironmentAsyncValidationTaskAsync()).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostBulkGetItemsWithVariants()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "BulkGetItemsWithVariants.json");

        // DocSection: cm_api_v2_post_bulk_get_items_with_variants
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        IReadOnlyList<ContentItemWithVariantModel> response = (await client.BulkGetItemsWithVariantsAsync(new ItemWithVariantBulkGetRequestModel
        {
            Variants =
            [
                new VariantIdentifierModel
                {
                    Item = Reference.ById(Guid.Parse("4b628214-e4fe-4fe0-b1ff-955df33e1515")),
                    Language = Reference.ByDefaultId()
                },
                new VariantIdentifierModel
                {
                    Item = Reference.ById(Guid.Parse("6a8b4d04-7d3e-4d3c-8b9a-4c7e8f9a1b2c")),
                    Language = Reference.ByCodename("en-US")
                }
            ]
        })).EnsureSuccess();
        // EndDocSection

        Assert.NotEmpty(response);
    }

    [Fact]
    public async Task PostCustomApp()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "CustomApp.json");

        // DocSection: cm_api_v2_post_custom_app
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.CreateCustomAppAsync(new CustomAppCreateModel
        {
            Name = "Custom App Name",
            Codename = "custom_app_codename",
            SourceUrl = "https://customapp.net",
            Config = "{\"theme\":{\"color\":\"#007BFF\",\"logo_url\":\"https://assets.customapp.net/logo.png\"},\"features\":{\"enable_notifications\":true,\"enable_advanced_mode\":false}}",
            AllowedRoles =
            [
                Reference.ById(Guid.Parse("7740a768-bfa5-4f64-bab4-d77cc0791d4c")),
                Reference.ById(Guid.Parse("7a51d721-7302-4a85-b4ce-a6a3f3cce4a6"))
            ],
            DisplayMode = CustomAppDisplayMode.FullScreen
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostFilterItemsWithVariants()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "FilterItemsWithVariants.json");

        // DocSection: cm_api_v2_post_filter_items_with_variants
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        // Filters variants by language only
        IReadOnlyList<ItemWithVariantFilterResultModel> variantsInLanguage = (await client.FilterItemsWithVariantsAsync(new ItemWithVariantFilterRequestModel
        {
            Filters = new VariantFilterFiltersModel
            {
                Language = Reference.ByCodename("en-US")
            }
        })).EnsureSuccess();

        // Filters variants with multiple criteria
        IReadOnlyList<ItemWithVariantFilterResultModel> filteredVariants = (await client.FilterItemsWithVariantsAsync(new ItemWithVariantFilterRequestModel
        {
            Filters = new VariantFilterFiltersModel
            {
                SearchPhrase = "test",
                Language = Reference.ByCodename("en-US"),
                ContentTypes = [Reference.ByCodename("article")],
                CompletionStatuses = [VariantFilterCompletionStatus.AllDone]
            },
            Order = new VariantFilterOrderModel
            {
                By = VariantFilterOrderColumn.Name,
                Direction = VariantFilterOrderDirection.Ascending
            }
        })).EnsureSuccess();
        // EndDocSection

        Assert.Equal(2, filteredVariants.Count);
    }

    [Fact]
    public async Task PostSpace()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Space.json");

        // DocSection: cm_api_v2_post_space
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.CreateSpaceAsync(new SpaceCreateModel
        {
            Name = "Space 1",
            Codename = "space_1",
            RootItem = Reference.ByCodename("root_item_1"),
            Collections = [Reference.ByCodename("first_collection"), Reference.ByExternalId("external-collection")]
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PostSubscriptionProject()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "SubscriptionProject.json");

        // DocSection: cm_api_v2_post_subscription_project
        // DocClientName: subscription
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.CreateSubscriptionProjectAsync(new SubscriptionProjectCreateModel
        {
            Name = "Sample project",
            Datacenter = new SubscriptionDatacenterReference { Id = "eu-01" }
        })).EnsureSuccess();
        // EndDocSection

        Assert.Equal("eu-01", response.Datacenter.Id);
    }

    [Fact]
    public async Task PutAsset()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PutAssetResponse.json");

        // DocSection: cm_api_v2_put_asset
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ByExternalId("which-brewing-fits-you");
        // var identifier = Reference.ById(Guid.Parse("fcbb12e6-66a3-4672-85d9-d502d16b8d9c"));

        // Used when updating an existing asset
        var updatedAssetResponse = (await client.UpsertAssetAsync(identifier, new AssetUpsertModel
        {
            Title = "Coffee Brewing Techniques",
            Collection = new AssetCollectionReference { Reference = Reference.ByCodename("first_collection") },
            Descriptions =
            [
                new AssetDescription
                {
                    Description = "Coffee Brewing Techniques",
                    Language = Reference.ByCodename("en-US")
                },
                new AssetDescription
                {
                    Description = "Técnicas para hacer café",
                    Language = Reference.ByCodename("es-ES")
                }
            ],
            Elements =
            [
                new AssetTaxonomyElement
                {
                    Element = Reference.ByCodename("taxonomy-categories"),
                    Value =
                    [
                        Reference.ByCodename("coffee"),
                        Reference.ByCodename("brewing"),
                    ]
                }
            ]
        })).EnsureSuccess();

        // Used when creating a new asset or updating an existing one
        var createdAssetResponse = (await client.UpsertAssetAsync(Reference.ByExternalId("which-brewing-fits-you"), new AssetUpsertModel
        {
            // 'fileReference' is only required when creating a new asset
            // To create a file reference, see the "Upload a binary file" endpoint
            FileReference = new FileReference
            {
                Id = "ab7bdf75-781b-4bf9-aed8-501048860402"
            },
            Title = "Coffee Brewing Techniques",
            Collection = new AssetCollectionReference { Reference = Reference.ByCodename("first_collection") },
            Descriptions =
            [
                new AssetDescription
                {
                    Description = "Coffee Brewing Techniques",
                    Language = Reference.ByCodename("en-US")
                },
                new AssetDescription
                {
                    Description = "Técnicas para hacer café",
                    Language = Reference.ByCodename("es-ES")
                }
            ],
            Elements =
            [
                new AssetTaxonomyElement
                {
                    Element = Reference.ByCodename("taxonomy-categories"),
                    Value =
                    [
                        Reference.ByCodename("coffee"),
                        Reference.ByCodename("brewing"),
                    ]
                }
            ]
        })).EnsureSuccess();
        // EndDocSection

        Assert.NotNull(createdAssetResponse);
        Assert.NotNull(updatedAssetResponse);
    }

    [Fact]
    public async Task PutAssetRendition()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "AssetRendition.json");

        // DocSection: cm_api_v2_put_rendition
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = AssetRenditionIdentifier.ByIds(Guid.Parse("fcbb12e6-66a3-4672-85d9-d502d16b8d9c"), Guid.Parse("ce559491-0fc1-494b-96f3-244bc095de57"));
        // var identifier = new AssetRenditionIdentifier(Reference.ByExternalId("which-brewing-fits-you"), Reference.ByExternalId("hero-image-rendition"));

        var response = (await client.UpdateAssetRenditionAsync(identifier, new AssetRenditionUpdateModel()
        {
            Transformation = new RectangleResizeTransformation
            {
                CustomWidth = 120,
                CustomHeight = 240,
                X = 300,
                Y = 200,
                Width = 360,
                Height = 720,
            }
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutItem()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PutItemResponse.json");

        // DocSection: cm_api_v2_put_item
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ByExternalId("59713");
        // var identifier = Reference.ById(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"));
        // var identifier = Reference.ByCodename("my_article");

        var upsertedItemResponse = (await client.UpsertContentItemAsync(identifier, new ContentItemUpsertModel
        {
            Name = "On Roasts",
            Codename = "my_article_my_article",
            Collection = Reference.ByDefaultCodename(),
            // 'Type' is only required when creating a new content item
            Type = Reference.ByCodename("article"),
        })).EnsureSuccess();
        // EndDocSection

        Assert.NotNull(upsertedItemResponse);
    }

    [Fact]
    public async Task PutLanguageVariant()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PutLanguageVariantResponse.json");

        // DocSection: cm_api_v2_put_variant
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = LanguageVariantIdentifier.ByIds(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"), Guid.Parse("d1f95fde-af02-b3b5-bd9e-f232311ccab8"));
        // var identifier = LanguageVariantIdentifier.ByCodenames("my_article", "es-ES");

        var response = (await client.UpsertLanguageVariantAsync(
            identifier,
            new LanguageVariantUpsertModel
            {
                Elements =
                [
                    new TaxonomyElement
                    {
                        Element = Reference.ByCodename("personas"),
                        Value = [Reference.ByCodename("barista"), Reference.ByCodename("coffee_blogger")],
                    },
                    new DateTimeElement
                    {
                        Element = Reference.ByCodename("post_date"),
                        Value = new DateTimeOffset(2014, 11, 7, 0, 0, 0, TimeSpan.Zero),
                        DisplayTimeZone = "Australia/Sydney",
                    },
                    new TextElement
                    {
                        Element = Reference.ByCodename("summary"),
                        Value = "Tostar granos de café puede tardar de 6 a 13 minutos. ...",
                    },
                    new LinkedItemsElement
                    {
                        Element = Reference.ByCodename("related_articles"),
                        Value = [Reference.ByCodename("coffee_processing_techniques"), Reference.ByCodename("origins_of_arabica_bourbon")],
                    },
                    new TextElement
                    {
                        Element = Reference.ByCodename("meta_keywords"),
                        Value = "asados, café",
                    },
                    new TextElement
                    {
                        Element = Reference.ByCodename("meta_description"),
                        Value = "Tostar granos de café puede tardar de 6 a 13 minutos. ...",
                    },
                    new UrlSlugElement
                    {
                        Element = Reference.ByCodename("url_pattern"),
                        Mode = UrlSlugMode.Autogenerated,
                    },
                ],
                DueDate = new DueDateModel
                {
                    Value = new DateTimeOffset(2092, 1, 7, 6, 4, 0, TimeSpan.Zero)
                },
                Note = "Make sure the graphic materials we use here are on brand.",
                Contributors = [UserIdentifier.ByEmail("user@example.com")],
                Workflow = new WorkflowStepIdentifier(Reference.ByDefaultCodename(), Reference.ByCodename("review"))
            })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutLanguageVariantCancelSchedule()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Empty.json");

        // DocSection: cm_api_v2_put_variant_cancel_schedule
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = LanguageVariantIdentifier.ByIds(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"), Guid.Parse("d1f95fde-af02-b3b5-bd9e-f232311ccab8"));
        // var identifier = LanguageVariantIdentifier.ByCodenames("my_article", "es-ES");

        (await client.CancelPublishingOfLanguageVariantAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutCancelUnpublishingOfLanguageVariant()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Empty.json");

        // DocSection: cm_api_v2_put_var_cancel_sched_unpublish
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = LanguageVariantIdentifier.ByIds(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"), Guid.Parse("d1f95fde-af02-b3b5-bd9e-f232311ccab8"));
        // var identifier = LanguageVariantIdentifier.ByCodenames("my_article", "es-ES");

        (await client.CancelUnpublishingOfLanguageVariantAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutLanguageVariantNewVersion()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Empty.json");

        // DocSection: cm_api_v2_put_variant_create_new_version
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = LanguageVariantIdentifier.ByIds(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"), Guid.Parse("d1f95fde-af02-b3b5-bd9e-f232311ccab8"));
        // var identifier = LanguageVariantIdentifier.ByCodenames("my_article", "es-ES");

        (await client.CreateNewVersionOfLanguageVariantAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutPublishLanguageVariant()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Empty.json");

        // DocSection: cm_api_v2_put_variant_publish_or_schedule
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = LanguageVariantIdentifier.ByIds(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"), Guid.Parse("d1f95fde-af02-b3b5-bd9e-f232311ccab8"));
        // var identifier = LanguageVariantIdentifier.ByCodenames("my_article", "es-ES");

        // Scheduled publish
        (await client.SchedulePublishingOfLanguageVariantAsync(identifier, new ScheduleModel
        {
            ScheduledTo = new DateTimeOffset(2038, 1, 19, 4, 14, 8, TimeSpan.Zero),
            DisplayTimeZone = "Australia/Sydney"
        })).EnsureSuccess();

        // To publish now, use PublishLanguageVariantAsync instead
        // (await client.PublishLanguageVariantAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutUnpublishLanguageVariant()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Empty.json");

        // DocSection: cm_api_v2_put_variant_unpublish_archive
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = LanguageVariantIdentifier.ByIds(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"), Guid.Parse("d1f95fde-af02-b3b5-bd9e-f232311ccab8"));
        // var identifier = LanguageVariantIdentifier.ByCodenames("my_article", "es-ES");

        // Scheduled unpublish
        (await client.ScheduleUnpublishingOfLanguageVariantAsync(identifier, new ScheduleModel
        {
            ScheduledTo = new DateTimeOffset(2038, 1, 19, 4, 14, 8, TimeSpan.Zero),
            DisplayTimeZone = "Australia/Sydney"
        })).EnsureSuccess();

        // To unpublish now, use UnpublishLanguageVariantAsync instead
        // (await client.UnpublishLanguageVariantAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutVariantWorkflowStep()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Empty.json");

        // DocSection: cm_api_v2_put_variant_workflow_step
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var itemIdentifier = Reference.ById(Guid.Parse("f4b3fc05-e988-4dae-9ac1-a94aba566474"));
        // var itemIdentifier = Reference.ByCodename("my_article");
        // var itemIdentifier = Reference.ByExternalId("59713");

        var languageIdentifier = Reference.ById(Guid.Parse("d1f95fde-af02-b3b5-bd9e-f232311ccab8"));
        // var languageIdentifier = Reference.ByCodename("es-ES");

        var workflowStepIdentifier = Reference.ById(Guid.Parse("16221cc2-bd22-4414-a513-f3e555c0fc93"));

        (await client.ChangeLanguageVariantWorkflowAsync(
                new LanguageVariantIdentifier(itemIdentifier, languageIdentifier),
                new ChangeLanguageVariantWorkflowModel(Reference.ByDefaultId(), workflowStepIdentifier)
                {
                    DueDate = new DueDateModel
                    {
                        Value = DateTimeOffset.UtcNow.AddDays(42)
                    },
                    Note = "Make sure the graphic materials we use here are on brand.",
                    Contributors = [UserIdentifier.ByEmail("user@example.com")]
                }
                )).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutDisableWebhook()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Empty.json");

        // DocSection: mapi_v2_disable_webhook
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        (await client.DisableWebhookAsync(Reference.ById(Guid.Parse("5df74e27-1213-484e-b9ae-bcbe90bd5990")))).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutEnableWebhook()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Empty.json");

        // DocSection: mapi_v2_enable_webhook
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        (await client.EnableWebhookAsync(Reference.ById(Guid.Parse("5df74e27-1213-484e-b9ae-bcbe90bd5990")))).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutWorkflow()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "Workflow.json");

        // DocSection: cm_api_v2_put_workflow
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = Reference.ByCodename("my_workflow");
        // var identifier = Reference.ById(Guid.Parse("f9f28df0-9dec-4ee3-b087-c501e4b75347"));

        var response = (await client.UpdateWorkflowAsync(identifier, new WorkflowUpsertModel
        {
            Name = "My updated workflow",
            Codename = "my_updated_workflow",
            Scopes =
            [
                new()
                {
                    ContentTypes = [Reference.ByCodename("article")],
                    Collections = [Reference.ByCodename("marketing")]
                }
            ],
            Steps =
            [
                new()
                {
                    Name = "First step",
                    Codename = "first_step",
                    Color = WorkflowStepColor.SkyBlue,
                    TransitionsTo =
                    [
                        new() { Step = Reference.ById(Guid.Parse("16221cc2-bd22-4414-a513-f3e555c0fc93")) },
                        new() { Step = Reference.ByCodename("archived") }
                    ],
                    RoleIds = [Guid.Parse("e796887c-38a1-4ab2-a999-c40861bb7a4b")]
                },
                new()
                {
                    // Renames an existing step, identified by its ID
                    Id = Guid.Parse("16221cc2-bd22-4414-a513-f3e555c0fc93"),
                    Name = "Renamed Second step",
                    Codename = "second_step_renamed",
                    Color = WorkflowStepColor.Rose,
                    TransitionsTo = [new() { Step = Reference.ByCodename("published") }]
                }
            ],
            PublishedStep = new WorkflowPublishedStepUpsertModel(),
            ArchivedStep = new WorkflowArchivedStepUpsertModel
            {
                RoleIds = [Guid.Parse("e796887c-38a1-4ab2-a999-c40861bb7a4b")]
            }
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutUser()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "ProjectUser.json");

        // DocSection: cm_api_v2_put_user
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = UserIdentifier.ByEmail("user@kontent.ai");
        //var identifier = UserIdentifier.ById("d94bc87a-c066-48a1-a910-4f991ccc1fb5");

        var response = (await client.UpdateUserRolesAsync(
            identifier,
            new UserRolesUpdateModel
            {
                CollectionGroups =
                [
                    new UserCollectionGroup
                    {
                        Collections = [Reference.ByDefaultId()],
                        Roles =
                        [
                            new UserRoleModel
                            {
                                Id = Guid.Parse("f58733b9-520b-406b-9d45-eb15a2baee96"),
                                Languages = [Reference.ByCodename("english")]
                            }
                        ]
                    }
                ]
            })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutSubscriptionUserActivate()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_put_subscription_user_activate
        // DocClientName: subscription
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = UserIdentifier.ByEmail("user@kontent.ai");
        // var identifier = UserIdentifier.ById("usr_0vKjTCH2TkO687K3y3bKNS");

        (await client.ActivateSubscriptionUserAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutSubscriptionUserDeactivate()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_put_subscription_user_deactivate
        // DocClientName: subscription
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var identifier = UserIdentifier.ByEmail("user@kontent.ai");
        // var identifier = UserIdentifier.ById("usr_0vKjTCH2TkO687K3y3bKNS");

        (await client.DeactivateSubscriptionUserAsync(identifier)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutSubscriptionProject()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PutSubscriptionProjectResponse.json");

        // DocSection: cm_api_v2_put_subscription_project
        // DocClientName: subscription
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var projectId = Guid.Parse("a7d24131-b0c5-4dda-ad78-c0b409951493");

        var response = (await client.UpdateSubscriptionProjectAsync(projectId, new SubscriptionProjectUpdateModel
        {
            Name = "Renamed project"
        })).EnsureSuccess();
        // EndDocSection

        Assert.Equal("Renamed project", response.Name);
    }

    [Fact]
    public async Task PutSubscriptionProjectArchive()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_put_subscription_project_archive
        // DocClientName: subscription
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var projectId = Guid.Parse("a7d24131-b0c5-4dda-ad78-c0b409951493");

        (await client.ArchiveSubscriptionProjectAsync(projectId)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutSubscriptionProjectRestore()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_put_subscription_project_restore
        // DocClientName: subscription
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var projectId = Guid.Parse("a7d24131-b0c5-4dda-ad78-c0b409951493");

        (await client.RestoreSubscriptionProjectAsync(projectId)).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutMarkEnvironmentAsProduction()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder);

        // DocSection: cm_api_v2_mark_environment_as_production
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        (await client.MarkEnvironmentAsProductionAsync(new MarkAsProductionModel
        {
            EnableWebhooks = true
        })).EnsureSuccess();
        // EndDocSection
    }

    [Fact]
    public async Task PutPreviewConfiguration()
    {
        var client = MockClientFactory.CreateForSample(SampleFolder, "PreviewConfiguration.json");

        // DocSection: cm_api_v2_put_preview_configuration
        // Tip: Find more about .NET SDKs at https://kontent.ai/learn/net
        var response = (await client.UpdatePreviewConfigurationAsync(new PreviewConfigurationModel
        {
            SpaceDomains =
            [
                new SpaceDomainModel
                {
                    Domain = "www.mysite.com",
                    Space = Reference.ByCodename("my_space")
                }
            ],
            PreviewUrlPatterns =
            [
                new TypePreviewUrlPatternModel
                {
                    ContentType = Reference.ByCodename("article"),
                    UrlPatterns =
                    [
                        new PreviewUrlPatternModel
                        {
                            Space = null,
                            UrlPattern = "https://www.globalsite.com/{URLSlug}"
                        },
                        new PreviewUrlPatternModel
                        {
                            Space = Reference.ByCodename("my_space"),
                            UrlPattern = "https://{Space}/{URLSlug}/test"
                        }
                    ]
                }
            ]
        })).EnsureSuccess();
        // EndDocSection
    }
}
