using System.Text.Json;
using AwesomeAssertions;
using Kontent.Ai.Delivery.SharedModels;

namespace Kontent.Ai.Delivery.Tests.QueryParameters;

public class IncludeTotalCountTests
{
    [Theory]
    [InlineData("", null)]
    [InlineData("\"total_count\": 28,", 28)]
    public void Pagination_IsDeserialized_WithAndWithoutTotalCount(string totalCountJson, int? totalCount)
    {
        var result = JsonSerializer.Deserialize<Pagination>($$"""{ "skip": 20, "limit": 10, "count": 8, {{totalCountJson}} "next_page": "nextPage" }""");

        result.Should().BeEquivalentTo(new Pagination { Skip = 20, Limit = 10, Count = 8, TotalCount = totalCount, NextPageUrl = "nextPage" });
    }
}
