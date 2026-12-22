using System.Net;
using System.Text;
using AwesomeAssertions;

namespace Kontent.Ai.Subscription.Tests;

/// <summary>
/// The paging rules, which every listing shares.
/// </summary>
public sealed class ListingTests
{
    [Fact]
    public async Task ListAll_FollowsTheTokens_ThroughAnEmptyPage()
    {
        using var http = new PagesHandler(Page("page-2", "First"), Page("page-3"), Page(null, "Second", "Third"));
        using var client = TestClient.Create(http);

        var result = await client.ListProjectsAsync();

        result.EnsureSuccess().Select(project => project.Name).Should().Equal("First", "Second", "Third");
        http.SentTokens.Should().Equal(null, "page-2", "page-3");
    }

    [Theory]
    [InlineData("null")]
    [InlineData("\"\"")]
    public async Task NoToken_EndsTheListing(string token)
    {
        var page = (HttpStatusCode.OK, $$"""{"projects":[],"pagination":{"continuation_token":{{token}} } }""");
        using var http = new PagesHandler(page, page);
        using var client = TestClient.Create(http);

        (await client.ListProjectsAsync()).EnsureSuccess().Should().BeEmpty();
        (await client.ListProjectsPageAsync()).EnsureSuccess().ContinuationToken.Should().BeNull();

        http.SentTokens.Should().Equal(null, null);
    }

    [Fact]
    public async Task EmptyToken_RequestsTheFirstPageWithoutAHeader()
    {
        using var http = new PagesHandler(Page(null), (HttpStatusCode.OK, """{"users":[],"pagination":{"continuation_token":null}}"""));
        using var client = TestClient.Create(http);

        (await client.ListProjectsPageAsync("")).EnsureSuccess();
        (await client.ListUsersPageAsync("")).EnsureSuccess();

        http.SentTokens.Should().Equal(null, null);
    }

    [Fact]
    public async Task ListAll_WhenALaterPageFails_FailsWithThatError()
    {
        using var http = new PagesHandler(
            Page("page-2", "First"),
            (HttpStatusCode.BadRequest, """{"request_id":"request-1","error_code":5,"message":"Invalid token."}"""));
        using var client = TestClient.Create(http);

        var result = await client.ListProjectsAsync();

        result.IsSuccess.Should().BeFalse();
        result.Value.Should().BeNull();
        result.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        result.Error!.Message.Should().Be("Invalid token.");
        result.RequestUrl.Should().Be($"{TestClient.BaseUrl}/projects");
    }

    [Fact]
    public async Task MissingPagination_IsAFailure()
    {
        using var http = new PagesHandler((HttpStatusCode.OK, """{"projects":[]}"""));
        using var client = TestClient.Create(http);

        var result = await client.ListProjectsAsync();

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(HttpStatusCode.OK);
        result.Error!.Message.Should().Contain("pagination");
    }

    private static (HttpStatusCode, string) Page(string? nextToken, params string[] names)
    {
        var projects = names.Select(name =>
            $$"""{"id":"{{Guid.NewGuid()}}","name":"{{name}}","is_active":true,"datacenter":{"id":"eu-01"},"environments":[]}""");
        var token = nextToken is null ? "null" : $"\"{nextToken}\"";

        return (HttpStatusCode.OK, $$"""{"projects":[{{string.Join(',', projects)}}],"pagination":{"continuation_token":{{token}} } }""");
    }

    /// <summary>Answers with the pages in order, fails after the last one, and records the tokens it was sent.</summary>
    private sealed class PagesHandler(params (HttpStatusCode Status, string Body)[] pages) : HttpMessageHandler
    {
        public List<string?> SentTokens { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var (status, body) = pages[SentTokens.Count];
            SentTokens.Add(request.Headers.TryGetValues("x-continuation", out var values) ? values.Single() : null);

            return Task.FromResult(new HttpResponseMessage(status)
            {
                RequestMessage = request,
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }
    }
}
