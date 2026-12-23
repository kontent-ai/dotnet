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

    [Fact]
    public async Task CreateProject_SendsTheProjectAndReturnsIt()
    {
        _http.When(HttpMethod.Post, $"{TestClient.BaseUrl}/projects")
            .WithContent("""{"name":"Sample project","datacenter":{"id":"eu-01"}}""")
            .RespondJson(HttpStatusCode.Created, ProjectJson);

        var result = await _client.CreateProjectAsync(new() { Name = "Sample project", Datacenter = new() { Id = "eu-01" } });

        result.EnsureSuccess().Should().BeEquivalentTo(Project);
        result.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Theory]
    [InlineData("{", true)]
    [InlineData("{", false)]
    [InlineData("", true)]
    [InlineData("", false)]
    public async Task CreateProject_WithAnUnreadableResponse_KeepsTheStatusAndNamesTheProject(string body, bool sendLocation)
    {
        const string url = $"{TestClient.BaseUrl}/projects/a7d24131-b0c5-4dda-ad78-c0b409951493";
        _http.When("*").Respond(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Created) { Content = new StringContent(body) };
            response.Headers.Location = sendLocation ? new Uri(url) : null;
            return response;
        });

        var result = await _client.CreateProjectAsync(new() { Name = "Sample project", Datacenter = new() { Id = "eu-01" } });

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Error!.Message.Should().StartWith("The request succeeded (201), but ");
        result.Error.Message.EndsWith($" Created: {url}", StringComparison.Ordinal).Should().Be(sendLocation);
        result.Error.Message.Contains("Created:", StringComparison.Ordinal).Should().Be(sendLocation);
    }

    [Fact]
    public async Task UpdateProject_SendsTheNameAndReturnsTheProject()
    {
        _http.When(HttpMethod.Put, $"{TestClient.BaseUrl}/projects/a7d24131-b0c5-4dda-ad78-c0b409951493")
            .WithContent("""{"name":"Sample project"}""")
            .RespondJson(HttpStatusCode.OK, ProjectJson);

        var result = await _client.UpdateProjectAsync(Project.Id, new() { Name = "Sample project" });

        result.EnsureSuccess().Should().BeEquivalentTo(Project);
    }

    [Fact]
    public async Task ArchiveRestoreAndDelete_CallTheirEndpoints()
    {
        var requests = new List<string>();
        _http.When("*").Respond(request =>
        {
            requests.Add($"{request.Method} {request.RequestUri!.AbsoluteUri[TestClient.BaseUrl.Length..]}");
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        var archived = await _client.ArchiveProjectAsync(Project.Id);
        var restored = await _client.RestoreProjectAsync(Project.Id);
        var deleted = await _client.DeleteProjectAsync(Project.Id);

        new[] { archived, restored, deleted }.Should().AllSatisfy(result =>
        {
            result.IsSuccess.Should().BeTrue();
            result.StatusCode.Should().Be(HttpStatusCode.NoContent);
            result.RequestUrl.Should().StartWith($"{TestClient.BaseUrl}/projects/");
        });
        requests.Should().Equal(
            "PUT /projects/a7d24131-b0c5-4dda-ad78-c0b409951493/archive",
            "PUT /projects/a7d24131-b0c5-4dda-ad78-c0b409951493/restore",
            "DELETE /projects/a7d24131-b0c5-4dda-ad78-c0b409951493");
    }

    [Fact]
    public async Task ArchiveProject_WhenRefused_ReturnsTheApiError()
    {
        _http.When("*").RespondJson(HttpStatusCode.NotFound, """{"request_id":"request-1","error_code":125,"message":"The project was not found."}""");

        var result = await _client.ArchiveProjectAsync(Project.Id);

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(HttpStatusCode.NotFound);
        result.Error.Should().BeEquivalentTo(new { RequestId = "request-1", ErrorCode = 125, Message = "The project was not found." });
    }

    [Fact]
    public async Task MissingModel_Throws()
    {
        await FluentActions.Awaiting(() => _client.CreateProjectAsync(null!)).Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => _client.UpdateProjectAsync(Project.Id, null!)).Should().ThrowAsync<ArgumentNullException>();
    }
}
