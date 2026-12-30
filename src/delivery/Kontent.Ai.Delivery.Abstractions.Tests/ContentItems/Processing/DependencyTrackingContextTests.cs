namespace Kontent.Ai.Delivery.Abstractions.Tests.ContentItems.Processing;

public class DependencyTrackingContextTests
{
    [Fact]
    public void EachKindIsRecordedUnderItsOwnKey()
    {
        var assetId = Guid.NewGuid();
        var context = new DependencyTrackingContext();

        context.TrackItem("my_article");
        context.TrackItemType("article");
        context.TrackAsset(assetId);
        context.TrackTaxonomy("personas");

        Assert.Equal(
            [$"asset_{assetId}", "item_my_article", "taxonomy_personas", "type_article"],
            context.GetDependencies().Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankCodenamesAreIgnored(string? codename)
    {
        var context = new DependencyTrackingContext();

        context.TrackItem(codename);
        context.TrackItemType(codename);
        context.TrackTaxonomy(codename);

        Assert.Empty(context.GetDependencies());
    }

    [Fact]
    public void CodenamesDifferingOnlyInCasingCountOnce()
    {
        var context = new DependencyTrackingContext();

        context.TrackItemType("article");
        context.TrackItemType("ARTICLE");

        Assert.Equal(["type_article"], context.GetDependencies());
    }
}
