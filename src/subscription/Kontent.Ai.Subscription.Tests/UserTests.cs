using System.Net;
using AwesomeAssertions;
using Kontent.Ai.Subscription.Models;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Subscription.Tests;

public sealed class UserTests : IDisposable
{
    private const string UserJson = """
        {
          "id": "usr_0vKjTCH2TkO687K3y3bKNS",
          "first_name": "John",
          "last_name": "Doe",
          "email": "john.doe@example.com",
          "has_pending_invitation": true,
          "projects": [{
            "id": "a7d24131-b0c5-4dda-ad78-c0b409951493",
            "name": "Sample project",
            "environments": [{
              "id": "c9bad3b5-2b91-4df9-9d4a-53d0bf14343b",
              "name": "Production",
              "is_user_active": true,
              "last_activity_at": "2021-12-24T12:00:00Z",
              "collection_groups": [{
                "collections": [{ "id": "3f367e4f-75b7-4b48-be3b-1136bbaf1f53" }],
                "roles": [
                  {
                    "id": "c11a2c9e-f129-43b8-9cb1-20a7b3746934",
                    "name": "Project manager",
                    "codename": "project-manager",
                    "languages": []
                  },
                  {
                    "id": "1f4529e0-1234-4388-9d84-694a2963a9f5",
                    "name": "Editor",
                    "languages": [
                      {
                        "id": "00000000-0000-0000-0000-000000000000",
                        "name": "Default language",
                        "codename": "default",
                        "external_id": "language-1",
                        "is_active": true
                      },
                      {
                        "id": "1f4511e0-e343-4388-6984-aaaa2963a9f5",
                        "name": "Spanish",
                        "codename": "es",
                        "is_active": false
                      }
                    ]
                  }
                ]
              }]
            }]
          }]
        }
        """;

    private static readonly UserModel User = new()
    {
        Id = "usr_0vKjTCH2TkO687K3y3bKNS",
        FirstName = "John",
        LastName = "Doe",
        Email = "john.doe@example.com",
        HasPendingInvitation = true,
        Projects =
        [
            new()
            {
                Id = Guid.Parse("a7d24131-b0c5-4dda-ad78-c0b409951493"),
                Name = "Sample project",
                Environments =
                [
                    new()
                    {
                        Id = Guid.Parse("c9bad3b5-2b91-4df9-9d4a-53d0bf14343b"),
                        Name = "Production",
                        IsUserActive = true,
                        LastActivityAt = new DateTime(2021, 12, 24, 12, 0, 0, DateTimeKind.Utc),
                        CollectionGroups =
                        [
                            new()
                            {
                                Collections = [new() { Id = Guid.Parse("3f367e4f-75b7-4b48-be3b-1136bbaf1f53") }],
                                Roles =
                                [
                                    new()
                                    {
                                        Id = Guid.Parse("c11a2c9e-f129-43b8-9cb1-20a7b3746934"),
                                        Name = "Project manager",
                                        Codename = "project-manager",
                                        Languages = [],
                                    },
                                    new()
                                    {
                                        Id = Guid.Parse("1f4529e0-1234-4388-9d84-694a2963a9f5"),
                                        Name = "Editor",
                                        Codename = null,
                                        Languages =
                                        [
                                            new() { Id = Guid.Empty, Name = "Default language", Codename = "default", ExternalId = "language-1", IsActive = true },
                                            new() { Id = Guid.Parse("1f4511e0-e343-4388-6984-aaaa2963a9f5"), Name = "Spanish", Codename = "es", ExternalId = null, IsActive = false },
                                        ],
                                    },
                                ],
                            },
                        ],
                    },
                ],
            },
        ],
    };

    private readonly MockHttpMessageHandler _http = new();
    private readonly SubscriptionClient _client;

    public UserTests() => _client = TestClient.Create(_http);

    public void Dispose()
    {
        _client.Dispose();
        _http.Dispose();
    }

    [Fact]
    public async Task GetUser_ReturnsThem()
    {
        _http.When(HttpMethod.Get, $"{TestClient.BaseUrl}/users/usr_0vKjTCH2TkO687K3y3bKNS").RespondJson(HttpStatusCode.OK, UserJson);

        var user = (await _client.GetUserAsync(UserIdentifier.ById("usr_0vKjTCH2TkO687K3y3bKNS"))).EnsureSuccess();

        user.Should().BeEquivalentTo(User);
        user.Projects[0].Environments[0].LastActivityAt!.Value.Kind.Should().Be(DateTimeKind.Utc);
    }

    [Fact]
    public async Task GetUser_InvitedAndNeverActive_LeavesTheMissingValuesNull()
    {
        _http.When("*").RespondJson(HttpStatusCode.OK, """
            {
              "id": "usr_1",
              "first_name": null,
              "last_name": null,
              "email": "invited@example.com",
              "has_pending_invitation": true,
              "projects": [{
                "id": "a7d24131-b0c5-4dda-ad78-c0b409951493",
                "name": "Sample project",
                "environments": [{
                  "id": "c9bad3b5-2b91-4df9-9d4a-53d0bf14343b",
                  "name": "Production",
                  "is_user_active": true,
                  "collection_groups": []
                }]
              }]
            }
            """);

        var user = (await _client.GetUserAsync(UserIdentifier.ById("usr_1"))).EnsureSuccess();

        user.FirstName.Should().BeNull();
        user.LastName.Should().BeNull();
        user.Projects[0].Environments[0].LastActivityAt.Should().BeNull();
    }

    [Fact]
    public async Task GetUser_InNoActiveProject_IsAFailureThatKeepsTheStatus()
    {
        _http.When("*").Respond(HttpStatusCode.NoContent);

        var result = await _client.GetUserAsync(UserIdentifier.ByEmail("elsewhere@example.com"));

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(HttpStatusCode.NoContent);
        result.Error!.Message.Should().Be("The request succeeded (204), but the response carried no value.");
    }

    [Theory]
    [InlineData("john.doe@example.com", "john.doe%40example.com")]
    [InlineData("a+b#c?d%e@example.com", "a%2Bb%23c%3Fd%25e%40example.com")]
    public async Task GetUser_ByEmail_EscapesTheAddress(string email, string segment)
    {
        string? url = null;
        _http.When("*").Respond(request =>
        {
            url = request.RequestUri!.AbsoluteUri;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(UserJson) };
        });

        (await _client.GetUserAsync(UserIdentifier.ByEmail(email))).EnsureSuccess();

        url.Should().Be($"{TestClient.BaseUrl}/users/email/{segment}");
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("a/b@example.com")]
    public void UserIdentifier_RejectsValuesTheApiCannotLookUp(string value)
    {
        FluentActions.Invoking(() => UserIdentifier.ById(value)).Should().Throw<ArgumentException>().WithParameterName("id");
        FluentActions.Invoking(() => UserIdentifier.ByEmail(value)).Should().Throw<ArgumentException>().WithParameterName("email");
    }

    [Fact]
    public async Task ActivateAndDeactivate_CallTheirEndpoints()
    {
        var requests = new List<string>();
        _http.When("*").Respond(request =>
        {
            requests.Add($"{request.Method} {request.RequestUri!.AbsoluteUri[TestClient.BaseUrl.Length..]}");
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });

        (await _client.ActivateUserAsync(UserIdentifier.ById("usr_1"))).EnsureSuccess();
        (await _client.ActivateUserAsync(UserIdentifier.ByEmail("john.doe@example.com"))).EnsureSuccess();
        (await _client.DeactivateUserAsync(UserIdentifier.ById("usr_1"))).EnsureSuccess();
        (await _client.DeactivateUserAsync(UserIdentifier.ByEmail("john.doe@example.com"))).EnsureSuccess();

        requests.Should().Equal(
            "PUT /users/usr_1/activate",
            "PUT /users/email/john.doe%40example.com/activate",
            "PUT /users/usr_1/deactivate",
            "PUT /users/email/john.doe%40example.com/deactivate");
    }

    [Fact]
    public async Task MissingIdentifier_Throws()
    {
        await FluentActions.Awaiting(() => _client.GetUserAsync(null!)).Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => _client.ActivateUserAsync(null!)).Should().ThrowAsync<ArgumentNullException>();
        await FluentActions.Awaiting(() => _client.DeactivateUserAsync(null!)).Should().ThrowAsync<ArgumentNullException>();
    }

    [Fact]
    public async Task ListUsers_ReturnsThem()
    {
        _http.When(HttpMethod.Get, $"{TestClient.BaseUrl}/users")
            .RespondJson(HttpStatusCode.OK, $$"""{"users":[{{UserJson}}],"pagination":{"continuation_token":null,"next_page":null} }""");

        var result = await _client.ListUsersAsync();

        result.EnsureSuccess().Should().BeEquivalentTo([User]);
    }

    [Fact]
    public async Task ListUsersPage_ReturnsTheItemsAndTheToken()
    {
        _http.When(HttpMethod.Get, $"{TestClient.BaseUrl}/users")
            .WithHeaders("x-continuation", "page-2")
            .RespondJson(HttpStatusCode.OK, $$"""{"users":[{{UserJson}}],"pagination":{"continuation_token":"page-3","next_page":"https://example.test"} }""");

        var result = await _client.ListUsersPageAsync("page-2");

        result.EnsureSuccess().Should().BeEquivalentTo(new ListingPage<UserModel> { Items = [User], ContinuationToken = "page-3" });
    }
}
