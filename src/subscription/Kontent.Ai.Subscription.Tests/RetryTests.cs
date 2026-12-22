using System.Net;
using System.Reflection;
using AwesomeAssertions;
using Kontent.Ai.Subscription.Api;
using Kontent.Ai.Subscription.Models;
using Refit;

namespace Kontent.Ai.Subscription.Tests;

/// <summary>
/// Which calls the client resends.
/// </summary>
public sealed class RetryTests
{
    private const int Once = 1;
    private const int WithRetries = 4;

    private static readonly Guid ProjectId = Guid.Parse("a7d24131-b0c5-4dda-ad78-c0b409951493");
    private static readonly UserIdentifier User = UserIdentifier.ById("usr_1");

    // Repeating any of these has no further effect, or finishes what the first attempt did not.
    private static readonly string[] PutsThatAreSafeToRepeat =
    [
        nameof(ISubscriptionApi.UpdateProjectAsync),
        nameof(ISubscriptionApi.ActivateUserByIdAsync),
        nameof(ISubscriptionApi.ActivateUserByEmailAsync),
        nameof(ISubscriptionApi.DeactivateUserByIdAsync),
        nameof(ISubscriptionApi.DeactivateUserByEmailAsync),
    ];

    private static readonly Dictionary<string, Func<ISubscriptionClient, Task<HttpStatusCode?>>> Calls = new()
    {
        ["create"] = async client => (await client.CreateProjectAsync(new() { Name = "Name", Datacenter = new() { Id = "eu-01" } })).StatusCode,
        ["delete"] = async client => (await client.DeleteProjectAsync(ProjectId)).StatusCode,
        ["update"] = async client => (await client.UpdateProjectAsync(ProjectId, new() { Name = "Name" })).StatusCode,
        ["archive"] = async client => (await client.ArchiveProjectAsync(ProjectId)).StatusCode,
        ["restore"] = async client => (await client.RestoreProjectAsync(ProjectId)).StatusCode,
        ["activate"] = async client => (await client.ActivateUserAsync(User)).StatusCode,
        ["deactivate"] = async client => (await client.DeactivateUserAsync(User)).StatusCode,
    };

    [Fact]
    public void EveryPut_IsClassifiedForRetry()
        => typeof(ISubscriptionApi).GetMethods()
            .Where(method => method.GetCustomAttribute<HttpMethodAttribute>()?.Method == HttpMethod.Put)
            .Select(method => method.Name)
            .Except(ServiceCollectionExtensions.EndpointIdempotency.Keys)
            .Should().BeEquivalentTo(PutsThatAreSafeToRepeat, "the client resends any other PUT after a server error");

    [Theory]
    [InlineData("create", HttpStatusCode.ServiceUnavailable, Once)]
    [InlineData("create", HttpStatusCode.RequestTimeout, Once)]
    [InlineData("create", HttpStatusCode.TooManyRequests, WithRetries)]
    [InlineData("delete", HttpStatusCode.ServiceUnavailable, Once)]
    [InlineData("delete", HttpStatusCode.TooManyRequests, WithRetries)]
    [InlineData("update", HttpStatusCode.ServiceUnavailable, WithRetries)]
    [InlineData("archive", HttpStatusCode.InternalServerError, Once)]
    [InlineData("archive", HttpStatusCode.TooManyRequests, WithRetries)]
    [InlineData("restore", HttpStatusCode.InternalServerError, Once)]
    [InlineData("restore", HttpStatusCode.TooManyRequests, WithRetries)]
    [InlineData("activate", HttpStatusCode.ServiceUnavailable, WithRetries)]
    [InlineData("deactivate", HttpStatusCode.ServiceUnavailable, WithRetries)]
    public async Task ErrorStatus_IsRetriedOnlyWhereARepeatIsSafe(string call, HttpStatusCode status, int expectedRequests)
    {
        using var http = new FailingHandler(() => new HttpResponseMessage(status));
        using var client = TestClient.Create(http);

        (await Calls[call](client)).Should().Be(status);

        http.Requests.Should().Be(expectedRequests);
    }

    [Theory]
    [InlineData("create", HttpRequestError.ResponseEnded, Once)]
    [InlineData("create", HttpRequestError.ConnectionError, WithRetries)]
    [InlineData("delete", HttpRequestError.ResponseEnded, Once)]
    [InlineData("delete", HttpRequestError.ConnectionError, WithRetries)]
    [InlineData("archive", HttpRequestError.ResponseEnded, Once)]
    [InlineData("archive", HttpRequestError.ConnectionError, WithRetries)]
    [InlineData("restore", HttpRequestError.ResponseEnded, Once)]
    [InlineData("restore", HttpRequestError.ConnectionError, WithRetries)]
    [InlineData("update", HttpRequestError.ResponseEnded, WithRetries)]
    public async Task LostRequest_IsRetriedOnlyWhereARepeatIsSafe(string call, HttpRequestError error, int expectedRequests)
    {
        using var http = new FailingHandler(() => throw new HttpRequestException(error));
        using var client = TestClient.Create(http);

        (await Calls[call](client)).Should().BeNull();

        http.Requests.Should().Be(expectedRequests);
    }

    private sealed class FailingHandler(Func<HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Requests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            var response = respond();
            response.RequestMessage = request;
            return Task.FromResult(response);
        }
    }
}
