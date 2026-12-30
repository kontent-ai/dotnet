using RichardSzalay.MockHttp;
using System.Text.Json.Nodes;

namespace Kontent.Ai.Management.Tests.Base;

/// <summary>Holds the raw request body captured by <see cref="MockHttpExtensions.CaptureBody"/>.</summary>
internal sealed class CapturedBody
{
    public string? Value { get; set; }
}

internal static class MockHttpExtensions
{
    /// <summary>
    /// Captures the request body into <paramref name="body"/> as the expectation is matched, so a test can assert
    /// what the SDK actually sent. Replaces the hand-rolled sync-over-async <c>.With(...)</c> capture block.
    /// </summary>
    public static MockedRequest CaptureBody(this MockedRequest request, out CapturedBody body)
    {
        var captured = new CapturedBody();
        body = captured;
        return request.With(r =>
        {
            captured.Value = r.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
            return true;
        });
    }

    /// <summary>
    /// Expects one GET per page, in order, each after the first carrying the continuation token of the page before it.
    /// </summary>
    public static void ExpectPages(this MockHttpMessageHandler mock, string url, params string[] pages)
    {
        string? token = null;
        foreach (var page in pages)
        {
            var request = mock.Expect(HttpMethod.Get, url);
            if (token is not null)
            {
                request.WithHeaders("x-continuation", token);
            }

            request.Respond("application/json", page);
            token = (string?)JsonNode.Parse(page)!["pagination"]!["continuation_token"];
        }
    }
}
