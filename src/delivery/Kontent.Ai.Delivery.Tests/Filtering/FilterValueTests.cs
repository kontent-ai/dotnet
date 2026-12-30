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
