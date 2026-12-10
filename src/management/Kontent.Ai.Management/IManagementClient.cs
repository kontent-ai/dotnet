using Kontent.Ai.Management.Models.AssetFolders;
using Kontent.Ai.Management.Models.AssetFolders.Patch;
using Kontent.Ai.Management.Models.AssetRenditions;
using Kontent.Ai.Management.Models.Assets;
using Kontent.Ai.Management.Models.Collections;
using Kontent.Ai.Management.Models.Collections.Patch;
using Kontent.Ai.Management.Models.ContentModel.Patch;
using Kontent.Ai.Management.Models.CustomApps;
using Kontent.Ai.Management.Models.CustomApps.Patch;
using Kontent.Ai.Management.Models.EnvironmentReport;
using Kontent.Ai.Management.Models.Environments;
using Kontent.Ai.Management.Models.Environments.Patch;
using Kontent.Ai.Management.Models.EnvironmentValidation;
using Kontent.Ai.Management.Models.Items;
using Kontent.Ai.Management.Models.ItemWithVariant;
using Kontent.Ai.Management.Models.Languages;
using Kontent.Ai.Management.Models.Languages.Patch;
using Kontent.Ai.Management.Models.LanguageVariants;
using Kontent.Ai.Management.Models.PreviewConfiguration;
using Kontent.Ai.Management.Models.Publishing;
using Kontent.Ai.Management.Models.Roles;
using Kontent.Ai.Management.Models.Spaces;
using Kontent.Ai.Management.Models.Spaces.Patch;
using Kontent.Ai.Management.Models.Subscription;
using Kontent.Ai.Management.Models.TaxonomyGroups;
using Kontent.Ai.Management.Models.TaxonomyGroups.Patch;
using Kontent.Ai.Management.Models.Types;
using Kontent.Ai.Management.Models.TypeSnippets;
using Kontent.Ai.Management.Models.Users;
using Kontent.Ai.Management.Models.Webhooks;
using Kontent.Ai.Management.Models.Workflow;

namespace Kontent.Ai.Management;

/// <summary>
/// The Kontent.ai Management API client — one method per API operation, each returning an
/// <see cref="IManagementResult"/> instead of throwing on API errors.
/// </summary>
/// <remarks>
/// <para>
/// The operations here span two scopes. Most resolve against an environment and need
/// <see cref="Configuration.ManagementOptions.EnvironmentId"/>; the subscription-level ones
/// (<c>*SubscriptionUser*</c>, <c>*SubscriptionProject*</c>, <c>ListSubscriptionDatacentersAsync</c>) resolve against
/// <see cref="Configuration.ManagementOptions.SubscriptionId"/> and never touch an environment. Only the
/// identifiers you configure are validated, so a client set up for one scope is legitimate — calling into
/// the scope you did not configure throws <see cref="InvalidOperationException"/> naming the missing
/// option, before the request is built.
/// </para>
/// <para>
/// This contract carries no disposal. A client resolved from a container is owned by the container,
/// which releases it; a client built standalone owns its <see cref="HttpClient"/>s and is returned as
/// the concrete <see cref="ManagementClient"/>, which is disposable.
/// </para>
/// </remarks>
public interface IManagementClient
{
    /// <summary>
    /// Lists all assets.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all assets on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<AssetModel>>> ListAssetsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists one page of the assets, for environments too large to materialize in one list. Pass the previous page's
    /// <see cref="ListingPage{T}.ContinuationToken"/> to fetch the next page; a <c>null</c> token means the last page.
    /// </summary>
    /// <param name="continuationToken">The previous page's continuation token; <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping one page of assets and the token for the next one, or the failure detail.</returns>
    Task<IManagementResult<ListingPage<AssetModel>>> ListAssetsPageAsync(string? continuationToken = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the asset.
    /// </summary>
    /// <param name="identifier">The identifier of the asset.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the requested <see cref="AssetModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<AssetModel>> GetAssetAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates an asset.
    /// </summary>
    /// <param name="asset">Represents the asset that will be created.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created <see cref="AssetModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<AssetModel>> CreateAssetAsync(AssetCreateModel asset, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates or updates the given asset. Addressing by external id creates the asset when it does not exist yet.
    /// </summary>
    /// <param name="identifier">The identifier of the asset.</param>
    /// <param name="asset">Represents the created or updated asset.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created or updated <see cref="AssetModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<AssetModel>> UpsertAssetAsync(Reference identifier, AssetUpsertModel asset, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the given asset.
    /// </summary>
    /// <param name="identifier">The identifier of the asset.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> DeleteAssetAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Uploads the given file.
    /// </summary>
    /// <param name="fileContent">Represents the content of the file.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the <see cref="FileReference"/> to the uploaded file on success, or the failure detail.</returns>
    Task<IManagementResult<FileReference>> UploadFileAsync(FileContentSource fileContent, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the asset-folder hierarchy.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the asset-folder hierarchy on success, or the failure detail.</returns>
    Task<IManagementResult<AssetFoldersModel>> GetAssetFoldersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates asset folders.
    /// </summary>
    /// <param name="folders">The folders to create.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created <see cref="AssetFoldersModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<AssetFoldersModel>> CreateAssetFoldersAsync(AssetFolderCreateModel folders, CancellationToken cancellationToken = default);

    /// <summary>
    /// Modifies the asset folder.
    /// </summary>
    /// <param name="changes">Represents changes that will be applied to the asset folder.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the modified <see cref="AssetFoldersModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<AssetFoldersModel>> ModifyAssetFoldersAsync(IEnumerable<AssetFolderOperationBaseModel> changes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all renditions of the specified asset.
    /// </summary>
    /// <param name="assetIdentifier">The identifier of the asset.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all renditions on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<AssetRenditionModel>>> ListAssetRenditionsAsync(Reference assetIdentifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieve a rendition of the specified asset.
    /// </summary>
    /// <param name="identifier">The identifier of the asset rendition.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the requested <see cref="AssetRenditionModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<AssetRenditionModel>> GetAssetRenditionAsync(AssetRenditionIdentifier identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new rendition of the specified asset.
    /// </summary>
    /// <param name="assetIdentifier">The identifier of the asset.</param>
    /// <param name="createModel">Represents the asset rendition that will be created.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created <see cref="AssetRenditionModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<AssetRenditionModel>> CreateAssetRenditionAsync(Reference assetIdentifier, AssetRenditionCreateModel createModel, CancellationToken cancellationToken = default);

    /// <summary>
    /// Updates a rendition of the asset.
    /// </summary>
    /// <param name="identifier">The identifier of the asset rendition.</param>
    /// <param name="updateModel">Represents the updated asset rendition.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the updated <see cref="AssetRenditionModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<AssetRenditionModel>> UpdateAssetRenditionAsync(AssetRenditionIdentifier identifier, AssetRenditionUpdateModel updateModel, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the environment's collections.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the <see cref="CollectionsModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<CollectionsModel>> GetCollectionsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Modifies collection.
    /// </summary>
    /// <param name="changes">Represents changes that will be applied to the collection.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the modified <see cref="CollectionsModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<CollectionsModel>> ModifyCollectionsAsync(IEnumerable<CollectionOperationBaseModel> changes, CancellationToken cancellationToken = default);

    /// <summary>Lists all environment's content items.</summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all content items on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<ContentItemModel>>> ListContentItemsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists one page of the environment's content items, for environments too large to materialize in one list. Pass
    /// the previous page's <see cref="ListingPage{T}.ContinuationToken"/> to fetch the next page; a <c>null</c> token means the last page.
    /// </summary>
    /// <param name="continuationToken">The previous page's continuation token; <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping one page of content items and the token for the next one, or the failure detail.</returns>
    Task<IManagementResult<ListingPage<ContentItemModel>>> ListContentItemsPageAsync(string? continuationToken = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the content item.
    /// </summary>
    /// <param name="identifier">The identifier of the content item.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the requested <see cref="ContentItemModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<ContentItemModel>> GetContentItemAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates content item.
    /// </summary>
    /// <param name="contentItem">Represents content item that will be created.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created <see cref="ContentItemModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<ContentItemModel>> CreateContentItemAsync(ContentItemCreateModel contentItem, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates or updates the given content item. Addressing by external id creates the item when it does not exist yet.
    /// </summary>
    /// <param name="identifier">The identifier of the content item.</param>
    /// <param name="contentItem">Represents the created or updated content item.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created or updated <see cref="ContentItemModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<ContentItemModel>> UpsertContentItemAsync(Reference identifier, ContentItemUpsertModel contentItem, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the given content item.
    /// </summary>
    /// <param name="identifier">The identifier of the content item.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> DeleteContentItemAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all environment's content types.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all content types on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<ContentTypeModel>>> ListContentTypesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns content type.
    /// </summary>
    /// <param name="identifier">The identifier of the content type.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the requested <see cref="ContentTypeModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<ContentTypeModel>> GetContentTypeAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates content type.
    /// </summary>
    /// <param name="contentType">Represents content type that will be created.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created <see cref="ContentTypeModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<ContentTypeModel>> CreateContentTypeAsync(ContentTypeCreateModel contentType, CancellationToken cancellationToken = default);

    /// <summary>
    /// Modifies content type.
    /// </summary>
    /// <param name="identifier">The identifier of the content type.</param>
    /// <param name="changes">Represents changes that will be applied to the content type.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the modified <see cref="ContentTypeModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<ContentTypeModel>> ModifyContentTypeAsync(Reference identifier, IEnumerable<ContentModelOperationBaseModel> changes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the given content type.
    /// </summary>
    /// <param name="identifier">The identifier of the content type.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> DeleteContentTypeAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all environment's content type snippets.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all content type snippets on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<ContentTypeSnippetModel>>> ListContentTypeSnippetsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns content type snippet.
    /// </summary>
    /// <param name="identifier">The identifier of the content type snippet.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the requested <see cref="ContentTypeSnippetModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<ContentTypeSnippetModel>> GetContentTypeSnippetAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates content type snippet.
    /// </summary>
    /// <param name="contentTypeSnippet">Represents content type snippet which will be created.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created <see cref="ContentTypeSnippetModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<ContentTypeSnippetModel>> CreateContentTypeSnippetAsync(ContentTypeSnippetCreateModel contentTypeSnippet, CancellationToken cancellationToken = default);

    /// <summary>
    /// Modifies content type snippet.
    /// </summary>
    /// <param name="identifier">The identifier of the content type snippet.</param>
    /// <param name="changes">Represents changes that will be applied to the content type snippet.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the modified <see cref="ContentTypeSnippetModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<ContentTypeSnippetModel>> ModifyContentTypeSnippetAsync(Reference identifier, IEnumerable<ContentModelOperationBaseModel> changes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the given content type snippet.
    /// </summary>
    /// <param name="identifier">The identifier of the content type snippet.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> DeleteContentTypeSnippetAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all custom apps.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all custom apps on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<CustomAppModel>>> ListCustomAppsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the custom app.
    /// </summary>
    /// <param name="identifier">The identifier of the custom app.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the requested <see cref="CustomAppModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<CustomAppModel>> GetCustomAppAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates the custom app.
    /// </summary>
    /// <param name="customApp">Represents the custom app that will be created.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created <see cref="CustomAppModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<CustomAppModel>> CreateCustomAppAsync(CustomAppCreateModel customApp, CancellationToken cancellationToken = default);

    /// <summary>
    /// Modifies the custom app.
    /// </summary>
    /// <param name="identifier">The identifier of the custom app.</param>
    /// <param name="changes">Represents changes that will be applied to the custom app.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the modified <see cref="CustomAppModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<CustomAppModel>> ModifyCustomAppAsync(Reference identifier, IEnumerable<CustomAppOperationBaseModel> changes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the custom app.
    /// </summary>
    /// <param name="identifier">The identifier of the custom app.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> DeleteCustomAppAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Clones environment.
    /// </summary>
    /// <param name="cloneEnvironmentModel">Cloning settings.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the <see cref="EnvironmentClonedModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<EnvironmentClonedModel>> CloneEnvironmentAsync(EnvironmentCloneModel cloneEnvironmentModel, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the state of the environment cloning.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the <see cref="EnvironmentCloningStateModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<EnvironmentCloningStateModel>> GetEnvironmentCloningStateAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes current environment.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> DeleteEnvironmentAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Marks current environment as production.
    /// </summary>
    /// <param name="markAsProductionModel">Represents settings that will be used to mark the environment as production.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> MarkEnvironmentAsProductionAsync(MarkAsProductionModel markAsProductionModel, CancellationToken cancellationToken = default);

    /// <summary>
    /// Modifies current environment.
    /// </summary>
    /// <param name="changes">Represents changes that will be applied to the environment.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the modified <see cref="EnvironmentModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<EnvironmentModel>> ModifyEnvironmentAsync(IEnumerable<EnvironmentOperationBaseModel> changes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns environment information
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the <see cref="EnvironmentInformationModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<EnvironmentInformationModel>> GetEnvironmentInformationAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all roles in an environment.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the environment's roles on success, or the failure detail.</returns>
    Task<IManagementResult<IReadOnlyList<EnvironmentRoleModel>>> ListEnvironmentRolesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns environment role.
    /// </summary>
    /// <param name="identifier">The identifier of the environment role.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the requested <see cref="EnvironmentRoleModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<EnvironmentRoleModel>> GetEnvironmentRoleAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Invites a new user to an environment.
    /// </summary>
    /// <param name="invitation">Represents an user that is to be invited.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the newly invited <see cref="UserModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<UserModel>> InviteUserIntoEnvironmentAsync(UserInviteModel invitation, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the user's roles.
    /// </summary>
    /// <param name="identifier">The identifier of the environment user.</param>
    /// <param name="roles">The collection-to-roles assignments to set.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the modified <see cref="UserModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<UserModel>> UpdateUserRolesAsync(UserIdentifier identifier, UserRolesUpdateModel roles, CancellationToken cancellationToken = default);

    /// <summary>
    /// Validates the environment.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the <see cref="EnvironmentReportModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<EnvironmentReportModel>> ValidateEnvironmentAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Initiates asynchronous environment validation.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the <see cref="AsyncValidationTaskModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<AsyncValidationTaskModel>> InitiateEnvironmentAsyncValidationTaskAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets async validation task.
    /// </summary>
    /// <param name="taskId">The identifier of the validation task.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the <see cref="AsyncValidationTaskModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<AsyncValidationTaskModel>> GetAsyncValidationTaskAsync(Guid taskId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all issues of an async validation task.
    /// </summary>
    /// <param name="taskId">The identifier of the validation task.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all issues on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<AsyncValidationTaskIssueModel>>> ListAsyncValidationTaskIssuesAsync(Guid taskId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists one page of an asynchronous validation task's issues, for tasks reporting more issues than is practical
    /// to materialize (they scale as items x variants x elements). Pass the previous page's
    /// <see cref="ListingPage{T}.ContinuationToken"/> to fetch the next page; a <c>null</c> token means the last page.
    /// </summary>
    /// <param name="taskId">The identifier of the validation task.</param>
    /// <param name="continuationToken">The previous page's continuation token; <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping one page of issues and the token for the next one, or the failure detail.</returns>
    Task<IManagementResult<ListingPage<AsyncValidationTaskIssueModel>>> ListAsyncValidationTaskIssuesPageAsync(Guid taskId, string? continuationToken = null, CancellationToken cancellationToken = default);

    /// <summary>Filters language variants and lists references to every match, across all pages.</summary>
    /// <param name="filterRequest">The filter request containing filters and ordering options.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all filtered variant references on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<ItemWithVariantFilterResultModel>>> FilterItemsWithVariantsAsync(ItemWithVariantFilterRequestModel filterRequest, CancellationToken cancellationToken = default);

    /// <summary>
    /// Filters language variants and lists one page of references to the matches, for filters matching more results than is practical to
    /// materialize. Pass the previous page's <see cref="ListingPage{T}.ContinuationToken"/> to fetch the next page;
    /// a <c>null</c> token means the last page.
    /// </summary>
    /// <param name="filterRequest">The filter request containing filters and ordering options.</param>
    /// <param name="continuationToken">The previous page's continuation token; <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping one page of filtered variant references and the token for the next one, or the failure detail.</returns>
    Task<IManagementResult<ListingPage<ItemWithVariantFilterResultModel>>> FilterItemsWithVariantsPageAsync(ItemWithVariantFilterRequestModel filterRequest, string? continuationToken = null, CancellationToken cancellationToken = default);

    /// <summary>Gets the content items and language variants named in the request, across all pages.</summary>
    /// <param name="bulkGetRequest">The bulk-get request containing variant identifiers.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all content items with variants on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<ContentItemWithVariantModel>>> BulkGetItemsWithVariantsAsync(ItemWithVariantBulkGetRequestModel bulkGetRequest, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets one page of the content items and language variants named in the request, for bulk-get requests matching more results than
    /// is practical to materialize. Pass the previous page's <see cref="ListingPage{T}.ContinuationToken"/> to fetch
    /// the next page; a <c>null</c> token means the last page.
    /// </summary>
    /// <param name="bulkGetRequest">The bulk-get request containing variant identifiers.</param>
    /// <param name="continuationToken">The previous page's continuation token; <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping one page of content items with variants and the token for the next one, or the failure detail.</returns>
    Task<IManagementResult<ListingPage<ContentItemWithVariantModel>>> BulkGetItemsWithVariantsPageAsync(ItemWithVariantBulkGetRequestModel bulkGetRequest, string? continuationToken = null, CancellationToken cancellationToken = default);

    /// <summary>Renamed to <see cref="FilterItemsWithVariantsPageAsync"/>.</summary>
    [Obsolete("Renamed to FilterItemsWithVariantsPageAsync. This name will be removed in the next major version.")]
    Task<IManagementResult<ListingPage<ItemWithVariantFilterResultModel>>> ListItemsWithVariantsByFilterPageAsync(ItemWithVariantFilterRequestModel filterRequest, string? continuationToken = null, CancellationToken cancellationToken = default);

    /// <summary>Renamed to <see cref="FilterItemsWithVariantsAsync"/>.</summary>
    [Obsolete("Renamed to FilterItemsWithVariantsAsync. This name will be removed in the next major version.")]
    Task<IManagementResult<IReadOnlyList<ItemWithVariantFilterResultModel>>> ListItemsWithVariantsByFilterAsync(ItemWithVariantFilterRequestModel filterRequest, CancellationToken cancellationToken = default);

    /// <summary>Renamed to <see cref="BulkGetItemsWithVariantsPageAsync"/>.</summary>
    [Obsolete("Renamed to BulkGetItemsWithVariantsPageAsync. This name will be removed in the next major version.")]
    Task<IManagementResult<ListingPage<ContentItemWithVariantModel>>> ListItemsWithVariantsByBulkGetPageAsync(ItemWithVariantBulkGetRequestModel bulkGetRequest, string? continuationToken = null, CancellationToken cancellationToken = default);

    /// <summary>Renamed to <see cref="BulkGetItemsWithVariantsAsync"/>.</summary>
    [Obsolete("Renamed to BulkGetItemsWithVariantsAsync. This name will be removed in the next major version.")]
    Task<IManagementResult<IReadOnlyList<ContentItemWithVariantModel>>> ListItemsWithVariantsByBulkGetAsync(ItemWithVariantBulkGetRequestModel bulkGetRequest, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all languages.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all languages on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<LanguageModel>>> ListLanguagesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the language.
    /// </summary>
    /// <param name="identifier">The identifier of the language.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the requested <see cref="LanguageModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<LanguageModel>> GetLanguageAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates the language.
    /// </summary>
    /// <param name="language">The language to be created.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created <see cref="LanguageModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<LanguageModel>> CreateLanguageAsync(LanguageCreateModel language, CancellationToken cancellationToken = default);

    /// <summary>
    /// Modifies the language.
    /// </summary>
    /// <param name="identifier">The language to be modified.</param>
    /// <param name="changes">Represents changes that will be applied to the language.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the modified <see cref="LanguageModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<LanguageModel>> ModifyLanguageAsync(Reference identifier, IEnumerable<LanguagePatchModel> changes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all language variants of the specified content item.
    /// </summary>
    /// <param name="identifier">The identifier of the content item.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the listing of <see cref="LanguageVariantModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<IReadOnlyList<LanguageVariantModel>>> ListLanguageVariantsByItemAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all language variants of the specified content item and projects each onto the generated content-type
    /// record <typeparamref name="T"/>. Every variant of one item shares the item's content type, so one
    /// <typeparamref name="T"/> fits them all.
    /// </summary>
    /// <remarks>
    /// Typed read is environment-bound — see <see cref="GetLanguageVariantAsync{T}(LanguageVariantIdentifier, CancellationToken)"/>.
    /// A variant that matches nothing on <typeparamref name="T"/> throws rather than projecting to an empty record.
    /// </remarks>
    /// <typeparam name="T">The generated content-type record (implements <see cref="IElementsModel"/>).</typeparam>
    /// <param name="identifier">The identifier of the content item.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the typed variants on success, or the failure detail.</returns>
    Task<IManagementResult<IReadOnlyList<LanguageVariantModel<T>>>> ListLanguageVariantsByItemAsync<T>(Reference identifier, CancellationToken cancellationToken = default)
        where T : IElementsModel, new();

    /// <summary>Lists all language variants for the specified content type.</summary>
    /// <param name="identifier">The identifier of the content type.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all language variants on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<LanguageVariantModel>>> ListLanguageVariantsByTypeAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all language variants for the specified content type and projects each onto the generated content-type
    /// record <typeparamref name="T"/> - the shape a migration walking every variant of a type wants.
    /// </summary>
    /// <remarks>
    /// Typed read is environment-bound — see <see cref="GetLanguageVariantAsync{T}(LanguageVariantIdentifier, CancellationToken)"/>.
    /// A variant that matches nothing on <typeparamref name="T"/> throws rather than projecting to an empty record.
    /// </remarks>
    /// <typeparam name="T">The generated content-type record (implements <see cref="IElementsModel"/>).</typeparam>
    /// <param name="identifier">The identifier of the content type.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all typed variants on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<LanguageVariantModel<T>>>> ListLanguageVariantsByTypeAsync<T>(Reference identifier, CancellationToken cancellationToken = default)
        where T : IElementsModel, new();

    /// <summary>
    /// Lists one page of the content type's language variants, for environments too large to materialize in one list. Pass the
    /// previous page's <see cref="ListingPage{T}.ContinuationToken"/> to fetch the next page; a <c>null</c> token means the last page.
    /// </summary>
    /// <param name="identifier">The identifier of the content type.</param>
    /// <param name="continuationToken">The previous page's continuation token; <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping one page of language variants and the token for the next one, or the failure detail.</returns>
    Task<IManagementResult<ListingPage<LanguageVariantModel>>> ListLanguageVariantsByTypePageAsync(Reference identifier, string? continuationToken = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists one page of the content type's language variants, each projected onto the generated content-type
    /// record <typeparamref name="T"/>. Pass the previous page's <see cref="ListingPage{T}.ContinuationToken"/> to
    /// fetch the next page; a <c>null</c> token means the last page.
    /// </summary>
    /// <remarks>
    /// Typed read is environment-bound — see <see cref="GetLanguageVariantAsync{T}(LanguageVariantIdentifier, CancellationToken)"/>.
    /// </remarks>
    /// <typeparam name="T">The generated content-type record (implements <see cref="IElementsModel"/>).</typeparam>
    /// <param name="identifier">The identifier of the content type.</param>
    /// <param name="continuationToken">The previous page's continuation token; <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping one page of typed variants and the token for the next one, or the failure detail.</returns>
    Task<IManagementResult<ListingPage<LanguageVariantModel<T>>>> ListLanguageVariantsByTypePageAsync<T>(Reference identifier, string? continuationToken = null, CancellationToken cancellationToken = default)
        where T : IElementsModel, new();

    /// <summary>Lists all language variants containing components for the specified content type.</summary>
    /// <param name="identifier">The identifier of the content type.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all language variants on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<LanguageVariantModel>>> ListLanguageVariantsOfContentTypeWithComponentsAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all language variants containing a rich-text component of the specified content type, each projected
    /// onto the generated record <typeparamref name="T"/> of the <em>containing</em> item's content type.
    /// </summary>
    /// <remarks>
    /// The listing spans every content type whose rich text can hold the component, so
    /// <typeparamref name="T"/> fits only when one type does. Typed read is environment-bound — see
    /// <see cref="GetLanguageVariantAsync{T}(LanguageVariantIdentifier, CancellationToken)"/>; a variant that matches
    /// nothing on <typeparamref name="T"/> throws rather than projecting to an empty record.
    /// </remarks>
    /// <typeparam name="T">The generated content-type record (implements <see cref="IElementsModel"/>).</typeparam>
    /// <param name="identifier">The identifier of the component's content type.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all typed variants on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<LanguageVariantModel<T>>>> ListLanguageVariantsOfContentTypeWithComponentsAsync<T>(Reference identifier, CancellationToken cancellationToken = default)
        where T : IElementsModel, new();

    /// <summary>
    /// Lists one page of the content type's component-containing language variants, for environments too large to materialize in one list. Pass the
    /// previous page's <see cref="ListingPage{T}.ContinuationToken"/> to fetch the next page; a <c>null</c> token means the last page.
    /// </summary>
    /// <param name="identifier">The identifier of the content type.</param>
    /// <param name="continuationToken">The previous page's continuation token; <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping one page of language variants and the token for the next one, or the failure detail.</returns>
    Task<IManagementResult<ListingPage<LanguageVariantModel>>> ListLanguageVariantsOfContentTypeWithComponentsPageAsync(Reference identifier, string? continuationToken = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists one page of the language variants containing a rich-text component of the specified content type, each
    /// projected onto the generated record <typeparamref name="T"/> of the containing item's content type. Pass the
    /// previous page's <see cref="ListingPage{T}.ContinuationToken"/> to fetch the next page; a <c>null</c> token
    /// means the last page.
    /// </summary>
    /// <remarks>
    /// See <see cref="ListLanguageVariantsOfContentTypeWithComponentsAsync{T}(Reference, CancellationToken)"/> for
    /// when one <typeparamref name="T"/> fits, and the environment binding of a typed read.
    /// </remarks>
    /// <typeparam name="T">The generated content-type record (implements <see cref="IElementsModel"/>).</typeparam>
    /// <param name="identifier">The identifier of the component's content type.</param>
    /// <param name="continuationToken">The previous page's continuation token; <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping one page of typed variants and the token for the next one, or the failure detail.</returns>
    Task<IManagementResult<ListingPage<LanguageVariantModel<T>>>> ListLanguageVariantsOfContentTypeWithComponentsPageAsync<T>(Reference identifier, string? continuationToken = null, CancellationToken cancellationToken = default)
        where T : IElementsModel, new();

    /// <summary>Lists all language variants for the specified collection.</summary>
    /// <param name="identifier">The identifier of the collection.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all language variants on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<LanguageVariantModel>>> ListLanguageVariantsByCollectionAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists one page of the collection's language variants, for environments too large to materialize in one list. Pass the
    /// previous page's <see cref="ListingPage{T}.ContinuationToken"/> to fetch the next page; a <c>null</c> token means the last page.
    /// </summary>
    /// <param name="identifier">The identifier of the collection.</param>
    /// <param name="continuationToken">The previous page's continuation token; <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping one page of language variants and the token for the next one, or the failure detail.</returns>
    Task<IManagementResult<ListingPage<LanguageVariantModel>>> ListLanguageVariantsByCollectionPageAsync(Reference identifier, string? continuationToken = null, CancellationToken cancellationToken = default);

    /// <summary>Lists all language variants for the specified space.</summary>
    /// <param name="identifier">The identifier of the space.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all language variants on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<LanguageVariantModel>>> ListLanguageVariantsBySpaceAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists one page of the space's language variants, for environments too large to materialize in one list. Pass the
    /// previous page's <see cref="ListingPage{T}.ContinuationToken"/> to fetch the next page; a <c>null</c> token means the last page.
    /// </summary>
    /// <param name="identifier">The identifier of the space.</param>
    /// <param name="continuationToken">The previous page's continuation token; <c>null</c> for the first page.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping one page of language variants and the token for the next one, or the failure detail.</returns>
    Task<IManagementResult<ListingPage<LanguageVariantModel>>> ListLanguageVariantsBySpacePageAsync(Reference identifier, string? continuationToken = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the language variant, with untyped element values.
    /// </summary>
    /// <param name="identifier">The identifier of the language variant.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the requested <see cref="LanguageVariantModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<LanguageVariantModel>> GetLanguageVariantAsync(LanguageVariantIdentifier identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a language variant and projects its elements onto the generated content-type record
    /// <typeparamref name="T"/>. Call failures are surfaced through the returned result rather than thrown — see
    /// <see cref="IManagementResult"/>. The projection itself is the exception: a <typeparamref name="T"/> that no
    /// longer matches the content type throws rather than returning a failed result, because it is a mismatch
    /// between your model and the environment rather than an outcome of the call.
    /// </summary>
    /// <remarks>
    /// Typed read is environment-bound: the projection matches the response's element and rich-text-component ids
    /// against the ids on <typeparamref name="T"/>'s annotations. Clones keep those ids; a content model recreated by an
    /// export/import gets new ones, as do the types, elements and options a sync adds, and an element whose id doesn't
    /// match reads as <c>null</c> — generate <typeparamref name="T"/> against the environment you read from.
    /// </remarks>
    /// <typeparam name="T">The generated content-type record (implements <see cref="IElementsModel"/>).</typeparam>
    /// <param name="identifier">The identifier of the language variant.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the variant — its element values as <typeparamref name="T"/> plus the item, language,
    /// workflow and other variant metadata — on success, or the API errors on failure.</returns>
    Task<IManagementResult<LanguageVariantModel<T>>> GetLanguageVariantAsync<T>(LanguageVariantIdentifier identifier, CancellationToken cancellationToken = default)
        where T : IElementsModel, new();

    /// <summary>
    /// Returns the currently published language variant, with untyped element values.
    /// </summary>
    /// <param name="identifier">The identifier of the language variant.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the requested <see cref="LanguageVariantModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<LanguageVariantModel>> GetPublishedLanguageVariantAsync(LanguageVariantIdentifier identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves the currently published language variant and projects its elements onto the generated
    /// content-type record <typeparamref name="T"/>.
    /// </summary>
    /// <remarks>
    /// Typed read is environment-bound — see <see cref="GetLanguageVariantAsync{T}(LanguageVariantIdentifier, CancellationToken)"/>.
    /// </remarks>
    /// <typeparam name="T">The generated content-type record (implements <see cref="IElementsModel"/>).</typeparam>
    /// <param name="identifier">The identifier of the language variant.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the published variant — its element values as <typeparamref name="T"/> plus the
    /// variant metadata — on success, or the failure detail.</returns>
    Task<IManagementResult<LanguageVariantModel<T>>> GetPublishedLanguageVariantAsync<T>(LanguageVariantIdentifier identifier, CancellationToken cancellationToken = default)
        where T : IElementsModel, new();

    /// <summary>
    /// Inserts or updates given language variant.
    /// </summary>
    /// <param name="identifier">The identifier of the language variant.</param>
    /// <param name="languageVariantUpsertModel">Represents the inserted or updated language variant.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the inserted or updated <see cref="LanguageVariantModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<LanguageVariantModel>> UpsertLanguageVariantAsync(LanguageVariantIdentifier identifier, LanguageVariantUpsertModel languageVariantUpsertModel, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts or updates a language variant from the generated content-type record <typeparamref name="T"/>.
    /// <c>null</c> properties are omitted from the payload (partial update). Call failures are surfaced through the
    /// returned result rather than thrown — see <see cref="IManagementResult"/>. Projecting the response back onto
    /// <typeparamref name="T"/> is the exception: a model that no longer matches the content type throws.
    /// </summary>
    /// <remarks>
    /// The write keys elements, options and component types by codename, so it does not depend on <typeparamref name="T"/>'s
    /// ids; reference values (linked items, assets, taxonomy terms) are sent with the identifiers they carry. The typed
    /// response projection is environment-bound: like <see cref="GetLanguageVariantAsync{T}(LanguageVariantIdentifier, CancellationToken)"/>,
    /// it matches the response's element and rich-text-component ids against the ids on <typeparamref name="T"/>'s
    /// annotations. Where they differ, the variant has already been written when the projection throws — generate
    /// <typeparamref name="T"/> against the environment you write to.
    /// </remarks>
    /// <typeparam name="T">The generated content-type record (implements <see cref="IElementsModel"/>).</typeparam>
    /// <param name="identifier">The identifier of the language variant.</param>
    /// <param name="variant">The content-type record carrying the elements to set.</param>
    /// <param name="workflow">Optional workflow step to set on the variant.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the upserted variant — its element values as <typeparamref name="T"/> plus the item,
    /// language, workflow and other variant metadata — or the errors on failure.</returns>
    Task<IManagementResult<LanguageVariantModel<T>>> UpsertLanguageVariantAsync<T>(
        LanguageVariantIdentifier identifier,
        T variant,
        WorkflowStepIdentifier? workflow = null,
        CancellationToken cancellationToken = default)
        where T : IElementsModel, new();

    /// <summary>
    /// Deletes the given language variant.
    /// </summary>
    /// <param name="identifier">The identifier of the language variant.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> DeleteLanguageVariantAsync(LanguageVariantIdentifier identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the preview configuration.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the <see cref="PreviewConfigurationModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<PreviewConfigurationModel>> GetPreviewConfigurationAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the preview configuration.
    /// </summary>
    /// <param name="previewConfiguration">The preview configuration to store for the environment.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the <see cref="PreviewConfigurationModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<PreviewConfigurationModel>> UpdatePreviewConfigurationAsync(PreviewConfigurationModel previewConfiguration, CancellationToken cancellationToken = default);

    /// <summary>
    /// Changes workflow.
    /// </summary>
    /// <param name="identifier">Identifier of the language variant to be changed.</param>
    /// <param name="changeModel">Change language variant workflow model.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> ChangeLanguageVariantWorkflowAsync(LanguageVariantIdentifier identifier, ChangeLanguageVariantWorkflowModel changeModel, CancellationToken cancellationToken = default);

    /// <summary>
    /// Publishes the language variant.
    /// </summary>
    /// <param name="identifier">Identifier of the language variant to be published.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> PublishLanguageVariantAsync(LanguageVariantIdentifier identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Schedules publishing of the language variant.
    /// </summary>
    /// <param name="identifier">The identifier of the language variant to be published.</param>
    /// <param name="schedule">The time when the language variant will be published</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> SchedulePublishingOfLanguageVariantAsync(LanguageVariantIdentifier identifier, ScheduleModel schedule, CancellationToken cancellationToken = default);

    /// <summary>
    /// Schedules publish and unpublish of language variant.
    /// </summary>
    /// <param name="identifier">The identifier of the language variant that should be scheduled.</param>
    /// <param name="schedule">The interval in which the variant should be published</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> SchedulePublishingAndUnpublishingOfLanguageVariantAsync(LanguageVariantIdentifier identifier, SchedulePublishAndUnpublishModel schedule, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cancels publishing of the language variant.
    /// </summary>
    /// <param name="identifier">The identifier of the language variant identifier of which publishing should be canceled.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> CancelPublishingOfLanguageVariantAsync(LanguageVariantIdentifier identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Unpublishes the language variant and moves it to the Archived step.
    /// </summary>
    /// <param name="identifier">Identifier of the language variant to be unpublished.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> UnpublishLanguageVariantAsync(LanguageVariantIdentifier identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Cancels unpublishing of the language variant.
    /// </summary>
    /// <param name="identifier">The identifier of the language variant of which unpublishing should be canceled.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> CancelUnpublishingOfLanguageVariantAsync(LanguageVariantIdentifier identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Schedules unpublishing of the language variant, which also moves it to the Archived step.
    /// </summary>
    /// <param name="identifier">The identifier of the language variant that should be unpublished.</param>
    /// <param name="schedule">The time when the language variant will be unpublished</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> ScheduleUnpublishingOfLanguageVariantAsync(LanguageVariantIdentifier identifier, ScheduleModel schedule, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates the new version of the language variant.
    /// </summary>
    /// <param name="identifier">The identifier of the language variant for which the new version should be created.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> CreateNewVersionOfLanguageVariantAsync(LanguageVariantIdentifier identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns all spaces.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the listing of <see cref="SpaceModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<IReadOnlyList<SpaceModel>>> ListSpacesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the space.
    /// </summary>
    /// <param name="identifier">The identifier of the space.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the requested <see cref="SpaceModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<SpaceModel>> GetSpaceAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates the space.
    /// </summary>
    /// <param name="space">The space to be created.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created <see cref="SpaceModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<SpaceModel>> CreateSpaceAsync(SpaceCreateModel space, CancellationToken cancellationToken = default);

    /// <summary>
    /// Modifies the space.
    /// </summary>
    /// <param name="identifier">The identifier of the space.</param>
    /// <param name="changes">The changes that will be applied to the space.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the modified <see cref="SpaceModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<SpaceModel>> ModifySpaceAsync(Reference identifier, IEnumerable<SpaceReplacePatchModel> changes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the space.
    /// </summary>
    /// <param name="identifier">The identifier of the space.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> DeleteSpaceAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all projects under your subscription.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all projects on success, or the first failed page's detail.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Configuration.ManagementOptions.SubscriptionId"/> is not configured.</exception>
    Task<IManagementResult<IReadOnlyList<SubscriptionProjectModel>>> ListSubscriptionProjectsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a project under your subscription.
    /// </summary>
    /// <param name="projectId">The ID of the project.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the requested <see cref="SubscriptionProjectModel"/> on success, or the failure detail.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Configuration.ManagementOptions.SubscriptionId"/> is not configured.</exception>
    Task<IManagementResult<SubscriptionProjectModel>> GetSubscriptionProjectAsync(Guid projectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a project under your subscription, in the datacenter given by
    /// <see cref="SubscriptionProjectCreateModel.Datacenter"/>; <see cref="ListSubscriptionDatacentersAsync"/> lists the
    /// datacenters available to the subscription. The new project has only its production environment.
    /// </summary>
    /// <param name="project">The project to be created.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created <see cref="SubscriptionProjectModel"/> on success, or the failure detail.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Configuration.ManagementOptions.SubscriptionId"/> is not configured.</exception>
    Task<IManagementResult<SubscriptionProjectModel>> CreateSubscriptionProjectAsync(SubscriptionProjectCreateModel project, CancellationToken cancellationToken = default);

    /// <summary>
    /// Renames a project under your subscription. An archived project cannot be renamed.
    /// </summary>
    /// <param name="projectId">The ID of the project.</param>
    /// <param name="project">The new properties of the project.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the updated <see cref="SubscriptionProjectModel"/> on success, or the failure detail.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Configuration.ManagementOptions.SubscriptionId"/> is not configured.</exception>
    Task<IManagementResult<SubscriptionProjectModel>> UpdateSubscriptionProjectAsync(Guid projectId, SubscriptionProjectUpdateModel project, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes a project under your subscription.
    /// </summary>
    /// <param name="projectId">The ID of the project.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Configuration.ManagementOptions.SubscriptionId"/> is not configured.</exception>
    Task<IManagementResult> DeleteSubscriptionProjectAsync(Guid projectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Archives a project under your subscription.
    /// </summary>
    /// <param name="projectId">The ID of the project.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Configuration.ManagementOptions.SubscriptionId"/> is not configured.</exception>
    Task<IManagementResult> ArchiveSubscriptionProjectAsync(Guid projectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Restores an archived project under your subscription.
    /// </summary>
    /// <param name="projectId">The ID of the project.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Configuration.ManagementOptions.SubscriptionId"/> is not configured.</exception>
    Task<IManagementResult> RestoreSubscriptionProjectAsync(Guid projectId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists the datacenters where your subscription can create projects. The listing is not paginated.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the listing of <see cref="SubscriptionDatacenterModel"/> on success, or the failure detail.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Configuration.ManagementOptions.SubscriptionId"/> is not configured.</exception>
    Task<IManagementResult<IReadOnlyList<SubscriptionDatacenterModel>>> ListSubscriptionDatacentersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all users under your subscription — including their assignment to projects, environments,
    /// collections, roles, and languages.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all users on success, or the first failed page's detail.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Configuration.ManagementOptions.SubscriptionId"/> is not configured.</exception>
    Task<IManagementResult<IReadOnlyList<SubscriptionUserModel>>> ListSubscriptionUsersAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves a user's metadata from under the specified subscription.
    /// The metadata include information about the user's access to projects and environments,
    /// and content in specific collections, roles, and languages.
    /// </summary>
    /// <param name="identifier">The identifier of the subscription user.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the <see cref="SubscriptionUserModel"/> on success, or the failure detail.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Configuration.ManagementOptions.SubscriptionId"/> is not configured.</exception>
    Task<IManagementResult<SubscriptionUserModel>> GetSubscriptionUserAsync(UserIdentifier identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Activates the specified user in all projects under the specified subscription.
    /// </summary>
    /// <param name="identifier">The identifier of the subscription user.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Configuration.ManagementOptions.SubscriptionId"/> is not configured.</exception>
    Task<IManagementResult> ActivateSubscriptionUserAsync(UserIdentifier identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deactivates the specified user in all projects under the specified subscription.
    /// </summary>
    /// <param name="identifier">The identifier of the subscription user.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    /// <exception cref="InvalidOperationException"><see cref="Configuration.ManagementOptions.SubscriptionId"/> is not configured.</exception>
    Task<IManagementResult> DeactivateSubscriptionUserAsync(UserIdentifier identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Lists all taxonomy groups.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping all taxonomy groups on success, or the first failed page's detail.</returns>
    Task<IManagementResult<IReadOnlyList<TaxonomyGroupModel>>> ListTaxonomyGroupsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns taxonomy group.
    /// </summary>
    /// <param name="identifier">The identifier of the taxonomy group.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the requested <see cref="TaxonomyGroupModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<TaxonomyGroupModel>> GetTaxonomyGroupAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates taxonomy group.
    /// </summary>
    /// <param name="taxonomyGroup">Represents the taxonomy group which will be created.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created <see cref="TaxonomyGroupModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<TaxonomyGroupModel>> CreateTaxonomyGroupAsync(TaxonomyGroupCreateModel taxonomyGroup, CancellationToken cancellationToken = default);

    /// <summary>
    /// Modifies given taxonomy group.
    /// </summary>
    /// <param name="identifier">The identifier of the taxonomy group.</param>
    /// <param name="changes">Represents changes that will be applied to the taxonomy group.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the modified <see cref="TaxonomyGroupModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<TaxonomyGroupModel>> ModifyTaxonomyGroupAsync(Reference identifier, IEnumerable<TaxonomyGroupOperationBaseModel> changes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the given taxonomy group.
    /// </summary>
    /// <param name="identifier">The identifier of the taxonomy group.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> DeleteTaxonomyGroupAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns listing of webhooks.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the listing of <see cref="WebhookModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<IReadOnlyList<WebhookModel>>> ListWebhooksAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the webhook.
    /// </summary>
    /// <param name="identifier">The identifier of the webhook.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the requested <see cref="WebhookModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<WebhookModel>> GetWebhookAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates the webhook.
    /// </summary>
    /// <param name="webhook">The webhook to be created.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created <see cref="WebhookModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<WebhookModel>> CreateWebhookAsync(WebhookCreateModel webhook, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the webhook.
    /// </summary>
    /// <param name="identifier">The identifier of the webhook.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> DeleteWebhookAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Enables the webhook.
    /// </summary>
    /// <param name="identifier">The identifier of the webhook.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> EnableWebhookAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Disables the webhook.
    /// </summary>
    /// <param name="identifier">The identifier of the webhook.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> DisableWebhookAsync(Reference identifier, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns listing of workflows.
    /// </summary>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the listing of <see cref="WorkflowModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<IReadOnlyList<WorkflowModel>>> ListWorkflowsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new workflow.
    /// </summary>
    /// <param name="workflow">Represents workflow that will be created.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the created <see cref="WorkflowModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<WorkflowModel>> CreateWorkflowAsync(WorkflowUpsertModel workflow, CancellationToken cancellationToken = default);

    /// <summary>
    /// Update the specified workflow.
    /// </summary>
    /// <param name="identifier">The identifier of the workflow to update.</param>
    /// <param name="workflow">Represents the changed workflow to update.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result wrapping the updated <see cref="WorkflowModel"/> on success, or the failure detail.</returns>
    Task<IManagementResult<WorkflowModel>> UpdateWorkflowAsync(Reference identifier, WorkflowUpsertModel workflow, CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes the given workflow.
    /// </summary>
    /// <param name="identifier">The identifier of the workflow.</param>
    /// <param name="cancellationToken">Token to cancel the request.</param>
    /// <returns>A result indicating success, or the failure detail.</returns>
    Task<IManagementResult> DeleteWorkflowAsync(Reference identifier, CancellationToken cancellationToken = default);

}
