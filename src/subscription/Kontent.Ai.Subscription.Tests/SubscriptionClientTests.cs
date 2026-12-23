using System.IO.Pipelines;
using System.Net;
using AwesomeAssertions;
using Kontent.Ai.Subscription.Models;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Subscription.Tests;

public sealed class SubscriptionClientTests : IDisposable
{
    private readonly MockHttpMessageHandler _http = new();

    public void Dispose() => _http.Dispose();

    [Fact]
    public async Task ListDatacenters_ReturnsThem()
    {
        _http.Expect(HttpMethod.Get, TestClient.DatacentersUrl)
            .WithHeaders("Authorization", $"Bearer {TestClient.ApiKey}")
            .RespondJson(HttpStatusCode.OK, """[{"id":"us-01","name":"East US"},{"id":"eu-01","name":"Netherlands"}]""");
        using var client = TestClient.Create(_http);

        var result = await client.ListDatacentersAsync();

        result.EnsureSuccess().Should().Equal(
            new DatacenterModel { Id = "us-01", Name = "East US" },
            new DatacenterModel { Id = "eu-01", Name = "Netherlands" });
        result.StatusCode.Should().Be(HttpStatusCode.OK);
        result.RequestUrl.Should().Be(TestClient.DatacentersUrl);
        _http.VerifyNoOutstandingExpectation();
    }

    [Fact]
    public async Task ApiError_FillsInEveryField()
    {
        _http.When("*").RespondJson(HttpStatusCode.BadRequest, """
            {
              "request_id": "request-1",
              "error_code": 5,
              "message": "The provided request body is invalid.",
              "validation_errors": [{ "message": "Provide a name.", "path": "name", "line": 2, "position": 7 }]
            }
            """);
        using var client = TestClient.Create(_http);

        var result = await client.ListDatacentersAsync();

        result.IsSuccess.Should().BeFalse();
        result.Value.Should().BeNull();
        result.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        result.Error.Should().BeEquivalentTo(new
        {
            RequestId = "request-1",
            ErrorCode = 5,
            Message = "The provided request body is invalid.",
            ValidationErrors = new[] { new ValidationError { Message = "Provide a name.", Path = "name", Line = 2, Position = 7 } },
        });
        result.Error.Exception.Should().BeOfType<Refit.ApiException>();
    }

    [Fact]
    public async Task ApiErrorWithoutValidationErrors_LeavesThemEmpty()
    {
        _http.When("*").RespondJson(HttpStatusCode.Unauthorized, """{"request_id":"request-1","error_code":1,"message":"Bad key"}""");
        using var client = TestClient.Create(_http);

        (await client.ListDatacentersAsync()).Error!.ValidationErrors.Should().BeEmpty();
    }

    [Theory]
    [InlineData("application/json", """{"error":"blocked by the proxy"}""")]
    [InlineData("text/html", "<html>blocked by the proxy</html>")]
    public async Task ErrorThatIsNotFromTheApi_KeepsTheStatusAndTheBody(string contentType, string body)
    {
        _http.When("*").Respond(HttpStatusCode.Forbidden, contentType, body);
        using var client = TestClient.Create(_http);

        var result = await client.ListDatacentersAsync();

        result.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        result.Error!.Message.Should().Contain("403").And.Contain(body);
    }

    [Theory]
    [InlineData("[{", "*(200), but its response could not be read: *")]
    [InlineData("""[{"id":"eu-01"}]""", "*(200), but its response could not be read: *")]
    [InlineData("", "*(200), but *")]
    [InlineData("null", "*(200), but the response carried no value.")]
    public async Task UnreadableSuccess_IsAFailureThatKeepsTheStatus(string body, string message)
    {
        _http.When("*").RespondJson(HttpStatusCode.OK, body);
        using var client = TestClient.Create(_http);

        var result = await client.ListDatacentersAsync();

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().Be(HttpStatusCode.OK);
        result.Error!.Message.Should().Match(message);
    }

    [Fact]
    public async Task LostResponse_IsAFailureWithoutAStatus()
    {
        _http.When("*").Throw(new HttpRequestException("Connection lost"));
        using var client = TestClient.Create(_http);

        var result = await client.ListDatacentersAsync();

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().BeNull();
        result.Error!.Message.Should().Be("Connection lost");
    }

    [Fact]
    public async Task Timeout_IsAFailureWithoutAStatus()
    {
        using var hanging = new HangingHandler();
        using var client = TestClient.Create(
            hanging,
            subscription => subscription.Options.Configure(o => o.Timeout = TimeSpan.FromMilliseconds(50)));

        var result = await client.ListDatacentersAsync();

        result.IsSuccess.Should().BeFalse();
        result.StatusCode.Should().BeNull();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cancellation_Throws(bool whileReadingTheBody)
    {
        using var hanging = new HangingHandler(whileReadingTheBody);
        using var client = TestClient.Create(hanging);
        using var cancellation = new CancellationTokenSource();

        var call = client.ListDatacentersAsync(cancellation.Token);
        await hanging.Reached.WaitAsync(TimeSpan.FromSeconds(10));
        await cancellation.CancelAsync();

        await FluentActions.Awaiting(() => call).Should().ThrowAsync<OperationCanceledException>();
    }

    /// <summary>Never answers, or answers with headers and a body that never arrives.</summary>
    private sealed class HangingHandler(bool sendHeaders = false) : HttpMessageHandler
    {
        private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task Reached => _reached.Task;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            _reached.TrySetResult();
            if (!sendHeaders)
            {
                await new TaskCompletionSource().Task.WaitAsync(cancellationToken);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                RequestMessage = request,
                Content = new StreamContent(new Pipe().Reader.AsStream()),
            };
        }
    }
}
