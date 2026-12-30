using System.Net;
using Kontent.Ai.Delivery.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Refit;
using RichardSzalay.MockHttp;

namespace Kontent.Ai.Delivery.Tests.ErrorHandling;

/// <summary>
/// Tests for API error handling and error response parsing.
/// Verifies the SDK correctly handles various HTTP error codes and
/// parses structured Kontent.ai error responses.
/// </summary>
public sealed class ApiErrorTests
{
    private static readonly KeyValuePair<string, string>[] TraceHeader = [new("X-Trace", "trace-1")];

    private readonly Guid _guid = Guid.NewGuid();
    private string BaseUrl => $"https://deliver.kontent.ai/{_guid}";

    private IDeliveryClient CreateClient(MockHttpMessageHandler mockHttp)
    {
        var services = new ServiceCollection();
        var options = new DeliveryOptions { EnvironmentId = _guid.ToString() };
        services.AddDeliveryClient(options, d =>
        {
            d.HttpClient.ConfigurePrimaryHttpMessageHandler(() => mockHttp);
            d.TuneRetry(retry => retry.Delay = TimeSpan.FromMilliseconds(1));
        });
        return services.BuildServiceProvider().GetRequiredService<IDeliveryClient>();
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    public async Task KontentError_IsReportedWithItsStatusAndDetails(HttpStatusCode statusCode)
    {
        var mock = new MockHttpMessageHandler();
        mock.When($"{BaseUrl}/items/some_item").Respond(statusCode, TraceHeader, "application/json", """
            {
                "message": "The requested content item 'some_item' was not found.",
                "request_id": "req-abc-123-xyz",
                "error_code": 100,
                "specific_code": 1
            }
            """);

        var result = await CreateClient(mock).GetItem<IDynamicElements>("some_item").ExecuteAsync();

        Assert.False(result.IsSuccess);
        Assert.Equal(statusCode, result.StatusCode);
        Assert.NotNull(result.Error);
        Assert.Equal("The requested content item 'some_item' was not found.", result.Error.Message);
        Assert.Equal("req-abc-123-xyz", result.Error.RequestId);
        Assert.Equal(100, result.Error.ErrorCode);
        Assert.Equal(1, result.Error.SpecificCode);
        Assert.Contains($"{(int)statusCode}", Assert.IsType<ApiException>(result.Error.Exception).Message);
        Assert.Equal(["trace-1"], result.ResponseHeaders!.GetValues("X-Trace"));
    }

    [Theory]
    [InlineData("text/plain", "Bad Gateway - upstream server unavailable")]
    [InlineData("text/html", "<html><body><h1>502 Bad Gateway</h1><p>nginx</p></body></html>")]
    [InlineData("application/json", "{ invalid json }")]
    public async Task NonJsonError_IsReportedWithItsRawBody(string contentType, string body)
    {
        var mock = new MockHttpMessageHandler();
        mock.When($"{BaseUrl}/items/some_item").Respond(HttpStatusCode.BadGateway, contentType, body);

        var result = await CreateClient(mock).GetItem<IDynamicElements>("some_item").ExecuteAsync();

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.BadGateway, result.StatusCode);
        Assert.Contains("Raw response:", result.Error!.Message);
        Assert.Contains(body, result.Error.Message);
    }

    [Fact]
    public async Task LongErrorBody_IsTruncated()
    {
        var mock = new MockHttpMessageHandler();
        mock.When($"{BaseUrl}/items/some_item")
            .Respond(HttpStatusCode.BadGateway, "text/html", $"<html><body>{new string('x', 1000)}</body></html>");

        var result = await CreateClient(mock).GetItem<IDynamicElements>("some_item").ExecuteAsync();

        Assert.False(result.IsSuccess);
        Assert.Contains("(truncated)", result.Error!.Message);
        Assert.True(result.Error.Message.Length < 700);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadGateway, """{"error":"upstream unavailable"}""")]
    [InlineData(HttpStatusCode.NotFound, """{"error_code":100,"request_id":"req-no-message"}""")]
    public async Task ErrorResponse_NonEnvelopeJson_IsReportedWithItsStatusAndBody(HttpStatusCode statusCode, string body)
    {
        var mock = new MockHttpMessageHandler();
        mock.When($"{BaseUrl}/items/some_item").Respond(statusCode, "application/json", body);

        var result = await CreateClient(mock).GetItem<IDynamicElements>("some_item").ExecuteAsync();

        Assert.False(result.IsSuccess);
        Assert.Equal(statusCode, result.StatusCode);
        Assert.NotNull(result.Error);
        Assert.Contains($"{(int)statusCode}", result.Error.Message);
        Assert.Contains(body, result.Error.Message);
        Assert.Null(result.Error.RequestId);
        Assert.Null(result.Error.ErrorCode);
    }

    [Theory]
    [InlineData("application/json", """{"item":{"system":{"name":"Unpublished"}""", "JSON")]
    [InlineData("text/html", "<html><body>Unpublished</body></html>", "'<'")]
    public async Task UnreadableSuccess_IsReportedWithItsCauseAndWithoutItsBody(string contentType, string body, string cause)
    {
        var mock = new MockHttpMessageHandler();
        mock.When($"{BaseUrl}/items/some_item").Respond(TraceHeader, contentType, body);

        var result = await CreateClient(mock).GetItem<IDynamicElements>("some_item").ExecuteAsync();

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.StartsWith("The Delivery API returned a success status but its response body could not be read: ", result.Error!.Message);
        Assert.Contains(cause, result.Error.Message);
        Assert.DoesNotContain("Unpublished", result.Error.Message);
        Assert.Equal(body, Assert.IsType<ApiException>(result.Error.Exception).Content);
        Assert.Equal(["trace-1"], result.ResponseHeaders!.GetValues("X-Trace"));
    }

    [Fact]
    public async Task ItemWithIncompleteSystem_IsReportedWithItsCauseAndWithoutItsContent()
    {
        var mock = new MockHttpMessageHandler();
        mock.When($"{BaseUrl}/items/some_item")
            .Respond("application/json", """{"item":{"system":{"name":"Unpublished"},"elements":{}},"modular_content":{}}""");

        var result = await CreateClient(mock).GetItem<IDynamicElements>("some_item").ExecuteAsync();

        Assert.False(result.IsSuccess);
        Assert.Equal(HttpStatusCode.OK, result.StatusCode);
        Assert.StartsWith("The content could not be mapped to its model. ", result.Error!.Message);
        Assert.Contains("'id'", result.Error.Message);
        Assert.DoesNotContain("Unpublished", result.Error.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.OK)]
    public async Task EmptyBody_IsAFailureWithItsStatus(HttpStatusCode statusCode)
    {
        var mock = new MockHttpMessageHandler();
        mock.When($"{BaseUrl}/items/some_item").Respond(statusCode, "application/json", string.Empty);

        var result = await CreateClient(mock).GetItem<IDynamicElements>("some_item").ExecuteAsync();

        Assert.False(result.IsSuccess);
        Assert.Equal(statusCode, result.StatusCode);
        Assert.NotNull(result.Error);
    }

    [Fact]
    public async Task BodyOverRefitsDefaultLimit_IsRead()
    {
        var padding = new string(' ', (int)new RefitSettings().MaxResponseContentLength!);
        var mock = new MockHttpMessageHandler();
        mock.When($"{BaseUrl}/languages").Respond(
            "application/json",
            """{"languages":[],"pagination":{"skip":0,"limit":0,"count":0,"next_page":""}}""" + padding);

        var result = await CreateClient(mock).GetLanguages().ExecuteAsync();

        Assert.True(result.IsSuccess, result.Error?.Message);
    }
}
