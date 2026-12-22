using System.Net;
using AwesomeAssertions;

namespace Kontent.Ai.Subscription.Tests;

public class SubscriptionResultTests
{
    private const string Url = "https://example.test/";
    private static readonly SubscriptionError Error = new() { Message = "Nope", Exception = new InvalidOperationException() };

    // No `!` on purpose: this stops compiling when the nullability annotations on IsSuccess go missing.
    [Fact]
    public void IsSuccess_TellsTheCompilerWhichPropertyIsSet()
    {
        static int Read(SubscriptionResult<string> result) => result.IsSuccess ? result.Value.Length : result.Error.Message.Length;
        static int ReadWithoutValue(SubscriptionResult result) => result.IsSuccess ? 0 : result.Error.Message.Length;

        Read(SubscriptionResult<string>.Success("value")).Should().Be(5);
        Read(SubscriptionResult<string>.Failure(Error)).Should().Be(4);
        ReadWithoutValue(SubscriptionResult.Failure(Error)).Should().Be(4);
    }

    [Fact]
    public void Success_CarriesWhatItWasGiven()
    {
        var withValue = SubscriptionResult<string>.Success("value", HttpStatusCode.OK, Url);
        var withoutValue = SubscriptionResult.Success(HttpStatusCode.NoContent, Url);

        withValue.Should().BeEquivalentTo(new { IsSuccess = true, Value = "value", Error = (SubscriptionError?)null, StatusCode = HttpStatusCode.OK, RequestUrl = Url });
        withoutValue.Should().BeEquivalentTo(new { IsSuccess = true, Error = (SubscriptionError?)null, StatusCode = HttpStatusCode.NoContent, RequestUrl = Url });
    }

    [Fact]
    public void Factories_RejectNull()
    {
        FluentActions.Invoking(() => SubscriptionResult<string>.Success(null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => SubscriptionResult<string>.Failure(null!)).Should().Throw<ArgumentNullException>();
        FluentActions.Invoking(() => SubscriptionResult.Failure(null!)).Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void EnsureSuccess_OnSuccess_ReturnsTheValue()
    {
        SubscriptionResult<string>.Success("value").EnsureSuccess().Should().Be("value");
        FluentActions.Invoking(() => SubscriptionResult.Success().EnsureSuccess()).Should().NotThrow();
    }

    [Fact]
    public void EnsureSuccess_OnFailure_ThrowsWithTheDetails()
    {
        Action withValue = () => SubscriptionResult<string>.Failure(Error, HttpStatusCode.NotFound, Url).EnsureSuccess();
        Action withoutValue = () => SubscriptionResult.Failure(Error, HttpStatusCode.NotFound, Url).EnsureSuccess();

        foreach (var act in new[] { withValue, withoutValue })
        {
            var exception = act.Should().Throw<SubscriptionException>().WithMessage("Subscription API request failed (NotFound): Nope").Which;
            exception.Error.Should().BeSameAs(Error);
            exception.StatusCode.Should().Be(HttpStatusCode.NotFound);
            exception.RequestUrl.Should().Be(Url);
            exception.InnerException.Should().BeSameAs(Error.Exception);
        }
    }

    [Fact]
    public void EnsureSuccess_WithoutAResponse_SaysSo()
    {
        var act = () => SubscriptionResult.Failure(Error).EnsureSuccess();

        act.Should().Throw<SubscriptionException>().WithMessage("*(no response)*").Which.StatusCode.Should().BeNull();
    }
}
