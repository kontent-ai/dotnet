namespace Kontent.Ai.Subscription.Api;

internal sealed record ProjectListingResponse
{
    public required IReadOnlyList<ProjectModel> Projects { get; init; }

    public required PaginationResponse Pagination { get; init; }
}

internal sealed record UserListingResponse
{
    public required IReadOnlyList<UserModel> Users { get; init; }

    public required PaginationResponse Pagination { get; init; }
}

internal sealed record PaginationResponse
{
    public string? ContinuationToken { get; init; }
}
