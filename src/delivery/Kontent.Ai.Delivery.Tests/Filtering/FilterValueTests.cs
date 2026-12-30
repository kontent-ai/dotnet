using System.Globalization;
using Kontent.Ai.Delivery.Api.Filtering;

namespace Kontent.Ai.Delivery.Tests.Filtering;

public class FilterValueTests
{
    [Fact]
    public void Serialize_String_IsNotUrlEncoded()
        => Assert.Equal("café & tea", FilterValueSerializer.Serialize("café & tea"));

    [Fact]
    public void Serialize_String_ThrowsOnNull()
        => Assert.Throws<ArgumentNullException>(() => FilterValueSerializer.Serialize((string)null!));

    [Fact]
    public void Serialize_Number_InvariantCulture()
    {
        var currentCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo("de-DE");
            Assert.Equal("42.5", FilterValueSerializer.Serialize(42.5));
        }
        finally
        {
            CultureInfo.CurrentCulture = currentCulture;
        }
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Serialize_DateTime_IsoFormat_TakingUnspecifiedAsUtc(DateTimeKind kind)
    {
        var date = new DateTime(2024, 8, 14, 10, 30, 0, kind);
        Assert.Equal("2024-08-14T10:30:00Z", FilterValueSerializer.Serialize(date));
    }

    // The API compares dates as text and writes up to seven digits, without trailing zeros.
    [Theory]
    [InlineData("2024-08-14T10:30:00.1234567Z")]
    [InlineData("2024-08-14T10:30:00.12Z")]
    public void Serialize_DateTime_KeepsTheFractionAsTheApiWritesIt(string date)
        => Assert.Equal(date, FilterValueSerializer.Serialize(DateTime.Parse(date, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)));

    // As text, a fraction comes before the whole second, so the API finds nothing between 10:30:00Z and 10:30:00.5Z.
    [Fact]
    public void SerializeRange_Date_ValidatesTheOrderTheApiCompares()
    {
        var date = new DateTime(2024, 8, 14, 10, 30, 0, DateTimeKind.Utc);

        Assert.Equal("2024-08-14T10:30:00.1Z,2024-08-14T10:30:00.5Z", FilterValueSerializer.SerializeRange(date.AddMilliseconds(100), date.AddMilliseconds(500)));
        Assert.Throws<ArgumentException>(() => FilterValueSerializer.SerializeRange(date.AddSeconds(1), date));
        Assert.Throws<ArgumentException>(() => FilterValueSerializer.SerializeRange(date, date.AddMilliseconds(500)));
    }

    [Fact]
    public void SerializeRange_Number_ValidatesBounds()
    {
        Assert.Equal("10,100", FilterValueSerializer.SerializeRange(10.0, 100.0));
        Assert.Throws<ArgumentException>(() => FilterValueSerializer.SerializeRange(100.0, 50.0));
    }

    [Fact]
    public void SerializeRange_String_ValidatesLexicographicOrder()
    {
        Assert.Equal("apple,zebra", FilterValueSerializer.SerializeRange("apple", "zebra"));
        Assert.Throws<ArgumentException>(() => FilterValueSerializer.SerializeRange("zebra", "apple"));
    }

    [Fact]
    public void FilterValueSerializer_DateRange_NormalizesUtcBeforeComparison()
    {
        var localLower = new DateTime(2024, 8, 14, 10, 30, 0, DateTimeKind.Local);
        var utcUpper = localLower.ToUniversalTime();

        var serialized = FilterValueSerializer.SerializeRange(localLower, utcUpper);

        var expected = utcUpper.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
        Assert.Equal($"{expected},{expected}", serialized);
    }
}
