using System.Net;
using AwesomeAssertions;
using Kontent.Ai.Subscription.Models;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Subscription.Tests;

public sealed class ProjectTests : IDisposable
{
    private const string ProjectJson = """
        {
          "id": "a7d24131-b0c5-4dda-ad78-c0b409951493",
          "name": "Sample project",
          "is_active": true,
          "datacenter": { "id": "eu-01" },
          "environments": [
            { "id": "c9bad3b5-2b91-4df9-9d4a-53d0bf14343b", "name": "Production", "is_production": true },
            { "id": "fcd4e8cb-4577-4bd0-9104-07538b64eef7", "name": "Dev", "is_production": false }
          ]
        }
        """;

    private static readonly ProjectModel Project = new()
    {
        Id = Guid.Parse("a7d24131-b0c5-4dda-ad78-c0b409951493"),
        Name = "Sample project",
        IsActive = true,
        Datacenter = new DatacenterReference { Id = "eu-01" },
        Environments =
        [
            new() { Id = Guid.Parse("c9bad3b5-2b91-4df9-9d4a-53d0bf14343b"), Name = "Production", IsProduction = true },
            new() { Id = Guid.Parse("fcd4e8cb-4577-4bd0-9104-07538b64eef7"), Name = "Dev", IsProduction = false },
        ],
    };

    private readonly MockHttpMessageHandler _http = new();
    private readonly SubscriptionClient _client;

    public ProjectTests() => _client = TestClient.Create(_http);

    public void Dispose()
    {
        _client.Dispose();
        _http.Dispose();
    }

    [Fact]
    public async Task GetProject_ReturnsIt()
    {
        _http.When(HttpMethod.Get, $"{TestClient.BaseUrl}/projects/a7d24131-b0c5-4dda-ad78-c0b409951493")
            .RespondJson(HttpStatusCode.OK, ProjectJson);

        var result = await _client.GetProjectAsync(Project.Id);

        result.EnsureSuccess().Should().BeEquivalentTo(Project);
    }

    [Fact]
    public async Task ListProjects_ReturnsThem()
    {
        _http.When(HttpMethod.Get, $"{TestClient.BaseUrl}/projects")
            .RespondJson(HttpStatusCode.OK, $$"""{"projects":[{{ProjectJson}}],"pagination":{"continuation_token":null,"next_page":null} }""");

        var result = await _client.ListProjectsAsync();

        result.EnsureSuccess().Should().BeEquivalentTo([Project]);
    }

    [Fact]
    public async Task ListProjectsPage_ReturnsTheItemsAndTheToken()
    {
        _http.When(HttpMethod.Get, $"{TestClient.BaseUrl}/projects")
            .WithHeaders("x-continuation", "page-2")
            .RespondJson(HttpStatusCode.OK, $$"""{"projects":[{{ProjectJson}}],"pagination":{"continuation_token":"page-3","next_page":"https://example.test"} }""");

        var result = await _client.ListProjectsPageAsync("page-2");

        result.EnsureSuccess().Should().BeEquivalentTo(new ListingPage<ProjectModel> { Items = [Project], ContinuationToken = "page-3" });
    }
}
