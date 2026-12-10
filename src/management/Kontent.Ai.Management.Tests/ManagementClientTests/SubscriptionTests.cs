using AwesomeAssertions;
using Kontent.Ai.Management.Models.Subscription;
using Kontent.Ai.Management.Tests.Base;
using RichardSzalay.MockHttp;
using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;

using static Kontent.Ai.Management.Tests.Base.PagedFixtures;

namespace Kontent.Ai.Management.Tests.ManagementClientTests;

public class SubscriptionTests
{
    private static string Fixture(string name)
        => File.ReadAllText(Path.Combine(Environment.CurrentDirectory, "Data", "Subscription", name));

    [Fact]
    public async Task ListSubscriptionProjectsAsync_PagesThroughAllProjects()
    {
        var (client, mock) = MockClientFactory.Create();
        var page1 = Fixture("ProjectsPage1.json");
        var page2 = Fixture("ProjectsPage2.json");
        var page3 = Fixture("ProjectsPage3.json");
        var url = $"{MockClientFactory.SubscriptionBaseUrl}/projects";
        mock.Expect(HttpMethod.Get, url).Respond("application/json", page1);
        mock.Expect(HttpMethod.Get, url).Respond("application/json", page2);
        mock.Expect(HttpMethod.Get, url).Respond("application/json", page3);

        var listResult = await client.ListSubscriptionProjectsAsync();
        listResult.IsSuccess.Should().BeTrue();
        IReadOnlyList<SubscriptionProjectModel> projects = listResult.Value;

        mock.VerifyNoOutstandingExpectation();
        projects.Should().BeEquivalentTo(ConcatPages<SubscriptionProjectModel>(page1, page2, page3));
    }

    [Fact]
    public async Task GetSubscriptionProjectAsync_GetsProject()
    {
        var (client, mock) = MockClientFactory.Create();
        var project = Fixture("Project.json");
        var projectId = Guid.Parse("fb8c204a-770b-4712-ad3d-489397eff147");
        mock.Expect(HttpMethod.Get, $"{MockClientFactory.SubscriptionBaseUrl}/projects/{projectId}")
            .Respond("application/json", project);

        var result = await client.GetSubscriptionProjectAsync(projectId);

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(JsonSerializer.Deserialize<SubscriptionProjectModel>(project, SharedTestJsonOptions.Default));
        result.Value.Datacenter.Id.Should().Be("eu-01");
        result.Value.Environments.Select(environment => (environment.Name, environment.IsProduction))
            .Should().Equal(("Production", true), ("Dev", false));
    }

    [Fact]
    public async Task GetSubscriptionProjectAsync_ProjectNotInSubscription_ReturnsFailureResult()
    {
        const string errorBody = """
            { "message": "The requested project 'fb8c204a-770b-4712-ad3d-489397eff147' was not found in the subscription.", "request_id": "req-42", "error_code": 125 }
            """;
        var (client, mock) = MockClientFactory.Create();
        var projectId = Guid.Parse("fb8c204a-770b-4712-ad3d-489397eff147");
        mock.Expect(HttpMethod.Get, $"{MockClientFactory.SubscriptionBaseUrl}/projects/{projectId}")
            .Respond(HttpStatusCode.NotFound, "application/json", errorBody);

        var result = await client.GetSubscriptionProjectAsync(projectId);

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(HttpStatusCode.NotFound);
        result.Value.Should().BeNull();
        result.Error!.Message.Should().Be("The requested project 'fb8c204a-770b-4712-ad3d-489397eff147' was not found in the subscription.");
        result.Error.RequestId.Should().Be("req-42");
        result.Error.ErrorCode.Should().Be(125);
    }

    [Fact]
    public async Task CreateSubscriptionProjectAsync_CreatesProject()
    {
        var (client, mock) = MockClientFactory.Create();
        var created = Fixture("CreatedProject.json");
        var request = new SubscriptionProjectCreateModel
        {
            Name = "New project",
            Datacenter = new SubscriptionDatacenterReference { Id = "us-01" },
        };
        mock.Expect(HttpMethod.Post, $"{MockClientFactory.SubscriptionBaseUrl}/projects")
            .CaptureBody(out var capturedBody)
            .Respond(HttpStatusCode.Created, "application/json", created);

        var result = await client.CreateSubscriptionProjectAsync(request);

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeTrue();
        result.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Value.Should().BeEquivalentTo(JsonSerializer.Deserialize<SubscriptionProjectModel>(created, SharedTestJsonOptions.Default));
        result.Value.Datacenter.Id.Should().Be("us-01");
        result.Value.Environments.Should().ContainSingle().Which.IsProduction.Should().BeTrue();
        capturedBody.ShouldMatchSerialized(request);
        var body = JsonNode.Parse(capturedBody.Value!)!.AsObject();
        body.Select(p => p.Key).Should().BeEquivalentTo("name", "datacenter");
        body["datacenter"]!.AsObject().Select(p => p.Key).Should().Equal("id");
    }

    [Fact]
    public async Task CreateSubscriptionProjectAsync_ProjectIsNull_Throws()
    {
        var (client, _) = MockClientFactory.Create();

        await client.Invoking(x => x.CreateSubscriptionProjectAsync(null!)).Should().ThrowExactlyAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task UpdateSubscriptionProjectAsync_RenamesProject()
    {
        var (client, mock) = MockClientFactory.Create();
        var renamed = Fixture("RenamedProject.json");
        var projectId = Guid.Parse("fb8c204a-770b-4712-ad3d-489397eff147");
        var request = new SubscriptionProjectUpdateModel { Name = "Renamed project" };
        mock.Expect(HttpMethod.Put, $"{MockClientFactory.SubscriptionBaseUrl}/projects/{projectId}")
            .CaptureBody(out var capturedBody)
            .Respond("application/json", renamed);

        var result = await client.UpdateSubscriptionProjectAsync(projectId, request);

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(JsonSerializer.Deserialize<SubscriptionProjectModel>(renamed, SharedTestJsonOptions.Default));
        capturedBody.ShouldMatchSerialized(request);
        JsonNode.Parse(capturedBody.Value!)!.AsObject().Select(p => p.Key).Should().Equal("name");
    }

    [Fact]
    public async Task UpdateSubscriptionProjectAsync_ProjectArchived_ReturnsFailureResult()
    {
        const string errorBody = """
            { "message": "The project 'fb8c204a-770b-4712-ad3d-489397eff147' is archived. Restore the project before renaming it.", "request_id": "req-43", "error_code": 330 }
            """;
        var (client, mock) = MockClientFactory.Create();
        var projectId = Guid.Parse("fb8c204a-770b-4712-ad3d-489397eff147");
        mock.Expect(HttpMethod.Put, $"{MockClientFactory.SubscriptionBaseUrl}/projects/{projectId}")
            .Respond(HttpStatusCode.BadRequest, "application/json", errorBody);

        var result = await client.UpdateSubscriptionProjectAsync(projectId, new SubscriptionProjectUpdateModel { Name = "x" });

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        result.Error!.Message.Should().Be("The project 'fb8c204a-770b-4712-ad3d-489397eff147' is archived. Restore the project before renaming it.");
        result.Error.ErrorCode.Should().Be(330);
    }

    [Fact]
    public async Task UpdateSubscriptionProjectAsync_ProjectIsNull_Throws()
    {
        var (client, _) = MockClientFactory.Create();

        await client.Invoking(x => x.UpdateSubscriptionProjectAsync(Guid.NewGuid(), null!)).Should().ThrowExactlyAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task DeleteSubscriptionProjectAsync_DeletesProject()
    {
        var (client, mock) = MockClientFactory.Create();
        var projectId = Guid.NewGuid();
        mock.Expect(HttpMethod.Delete, $"{MockClientFactory.SubscriptionBaseUrl}/projects/{projectId}")
            .Respond(HttpStatusCode.NoContent);

        var result = await client.DeleteSubscriptionProjectAsync(projectId);

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ArchiveSubscriptionProjectAsync_ArchivesProject()
    {
        var (client, mock) = MockClientFactory.Create();
        var projectId = Guid.NewGuid();
        mock.Expect(HttpMethod.Put, $"{MockClientFactory.SubscriptionBaseUrl}/projects/{projectId}/archive")
            .Respond(HttpStatusCode.NoContent);

        var result = await client.ArchiveSubscriptionProjectAsync(projectId);

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task RestoreSubscriptionProjectAsync_RestoresProject()
    {
        var (client, mock) = MockClientFactory.Create();
        var projectId = Guid.NewGuid();
        mock.Expect(HttpMethod.Put, $"{MockClientFactory.SubscriptionBaseUrl}/projects/{projectId}/restore")
            .Respond(HttpStatusCode.NoContent);

        var result = await client.RestoreSubscriptionProjectAsync(projectId);

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ListSubscriptionDatacentersAsync_ListsDatacenters()
    {
        var (client, mock) = MockClientFactory.Create();
        var datacenters = Fixture("Datacenters.json");
        mock.Expect(HttpMethod.Get, $"{MockClientFactory.SubscriptionBaseUrl}/datacenters")
            .Respond("application/json", datacenters);

        var result = await client.ListSubscriptionDatacentersAsync();

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(JsonSerializer.Deserialize<IReadOnlyList<SubscriptionDatacenterModel>>(datacenters, SharedTestJsonOptions.Default));
        result.Value.Select(datacenter => datacenter.Id).Should().Equal("us-01", "eu-01", "au-01", "ca-01");
    }

    [Fact]
    public async Task ListSubscriptionUsersAsync_PagesThroughAllUsers()
    {
        var (client, mock) = MockClientFactory.Create();
        var page1 = Fixture("UsersPage1.json");
        var page2 = Fixture("UsersPage2.json");
        var page3 = Fixture("UsersPage3.json");
        var url = $"{MockClientFactory.SubscriptionBaseUrl}/users";
        mock.Expect(HttpMethod.Get, url).Respond("application/json", page1);
        mock.Expect(HttpMethod.Get, url).Respond("application/json", page2);
        mock.Expect(HttpMethod.Get, url).Respond("application/json", page3);

        var listResult = await client.ListSubscriptionUsersAsync();
        listResult.IsSuccess.Should().BeTrue();
        IReadOnlyList<SubscriptionUserModel> users = listResult.Value;

        mock.VerifyNoOutstandingExpectation();
        users.Should().BeEquivalentTo(ConcatPages<SubscriptionUserModel>(page1, page2, page3));
    }

    [Fact]
    public async Task GetSubscriptionUserAsync_ById_GetsSubscriptionUser()
    {
        var (client, mock) = MockClientFactory.Create();
        var user = Fixture("User.json");
        var identifier = UserIdentifier.ById("some_id");
        mock.Expect(HttpMethod.Get, $"{MockClientFactory.SubscriptionBaseUrl}/users/{identifier.Id}")
            .Respond("application/json", user);

        var result = await client.GetSubscriptionUserAsync(identifier);

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(JsonSerializer.Deserialize<SubscriptionUserModel>(user, SharedTestJsonOptions.Default));
    }

    [Fact]
    public async Task GetSubscriptionUserAsync_ByEmail_GetsSubscriptionUser()
    {
        var (client, mock) = MockClientFactory.Create();
        var user = Fixture("User.json");
        var identifier = UserIdentifier.ByEmail("some_email");
        mock.Expect(HttpMethod.Get, $"{MockClientFactory.SubscriptionBaseUrl}/users/email/{identifier.Email}")
            .Respond("application/json", user);

        var result = await client.GetSubscriptionUserAsync(identifier);

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEquivalentTo(JsonSerializer.Deserialize<SubscriptionUserModel>(user, SharedTestJsonOptions.Default));
    }

    [Fact]
    public async Task GetSubscriptionUserAsync_CustomRole_HasNoCodename()
    {
        var (client, mock) = MockClientFactory.Create();
        mock.Expect(HttpMethod.Get, $"{MockClientFactory.SubscriptionBaseUrl}/users/some_id")
            .Respond("application/json", Fixture("User.json"));

        var user = (await client.GetSubscriptionUserAsync(UserIdentifier.ById("some_id"))).EnsureSuccess();

        user.Projects[0].Environments[0].CollectionGroups[0].Roles
            .Select(role => (role.Name, role.Codename))
            .Should().Equal(("Project manager", "project-manager"), ("Espanol editor", null));
    }

    [Fact]
    public async Task GetSubscriptionUserAsync_IdentifierIsNull_Throws()
    {
        var (client, _) = MockClientFactory.Create();

        await client.Invoking(x => x.GetSubscriptionUserAsync(null!)).Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task ActivateSubscriptionUserAsync_ById_ActivatesUser()
    {
        var (client, mock) = MockClientFactory.Create();
        var identifier = UserIdentifier.ById("some_id");
        mock.Expect(HttpMethod.Put, $"{MockClientFactory.SubscriptionBaseUrl}/users/{identifier.Id}/activate")
            .Respond(System.Net.HttpStatusCode.OK);

        var result = await client.ActivateSubscriptionUserAsync(identifier);

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ActivateSubscriptionUserAsync_ByEmail_ActivatesUser()
    {
        var (client, mock) = MockClientFactory.Create();
        var identifier = UserIdentifier.ByEmail("some_email");
        mock.Expect(HttpMethod.Put, $"{MockClientFactory.SubscriptionBaseUrl}/users/email/{identifier.Email}/activate")
            .Respond(System.Net.HttpStatusCode.OK);

        var result = await client.ActivateSubscriptionUserAsync(identifier);

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task ActivateSubscriptionUserAsync_IdentifierIsNull_Throws()
    {
        var (client, _) = MockClientFactory.Create();

        await client.Invoking(x => x.ActivateSubscriptionUserAsync(null!)).Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task DeactivateSubscriptionUserAsync_ById_DeactivatesUser()
    {
        var (client, mock) = MockClientFactory.Create();
        var identifier = UserIdentifier.ById("some_id");
        mock.Expect(HttpMethod.Put, $"{MockClientFactory.SubscriptionBaseUrl}/users/{identifier.Id}/deactivate")
            .Respond(System.Net.HttpStatusCode.OK);

        var result = await client.DeactivateSubscriptionUserAsync(identifier);

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task DeactivateSubscriptionUserAsync_ByEmail_DeactivatesUser()
    {
        var (client, mock) = MockClientFactory.Create();
        var identifier = UserIdentifier.ByEmail("some_email");
        mock.Expect(HttpMethod.Put, $"{MockClientFactory.SubscriptionBaseUrl}/users/email/{identifier.Email}/deactivate")
            .Respond(System.Net.HttpStatusCode.OK);

        var result = await client.DeactivateSubscriptionUserAsync(identifier);

        mock.VerifyNoOutstandingExpectation();
        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task DeactivateSubscriptionUserAsync_IdentifierIsNull_Throws()
    {
        var (client, _) = MockClientFactory.Create();

        await client.Invoking(x => x.DeactivateSubscriptionUserAsync(null!)).Should().ThrowAsync<ArgumentNullException>();
    }
}
