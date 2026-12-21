namespace Scripts.Tests;

public sealed class DependencyFloorsTests
{
    private static readonly FixtureProduct[] Products =
    [
        new("alpha", "1.1.0", Packages: ["Kontent.Ai.Alpha"]),
        new("beta", "2.0.0", Packages: ["Kontent.Ai.Beta"]),
        new("gamma", "3.0.0", Packages: ["Kontent.Ai.Gamma"], DependsOn: ["alpha", "beta"]),
    ];

    private static readonly Dictionary<string, string[]> Published = new()
    {
        ["Kontent.Ai.Alpha"] = ["1.0.0", "1.1.0"],
        ["Kontent.Ai.Beta"] = ["2.0.0"],
    };

    [Fact]
    public async Task Floors_AreReadWhateverTheirLayout()
    {
        using var feed = new FakeNuGetFeed(Published);
        using var repo = FloorsRepo(feed, """
            <Project>
              <ItemGroup>
                <PackageVersion Version="1.0.0" Include="Kontent.Ai.Alpha" />
                <PackageVersion
                    Include="Kontent.Ai.Beta"
                    Version="2.0.0"></PackageVersion>
                <!-- <PackageVersion Include="Kontent.Ai.Gamma" Version="9.9.9" /> -->
                <PackageVersion Include="Some.Other.Package" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """);

        var result = await repo.RunAsync("dependency-floors");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Kontent.Ai.Alpha 1.0.0 -> 1.1.0 (1 newer), consumed by gamma", result.Output);
        Assert.Matches(@"Kontent\.Ai\.Beta\s+2\.0\.0\s+2\.0\.0\s+current", result.Output);
        Assert.DoesNotContain("9.9.9", result.Output);
        Assert.DoesNotContain("Some.Other.Package", result.Output);
    }

    [Fact]
    public async Task UnpublishedFloor_Fails()
    {
        using var feed = new FakeNuGetFeed(Published);
        using var repo = FloorsRepo(feed, """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Kontent.Ai.Alpha" Version="1.2.0" />
                <PackageVersion Include="Kontent.Ai.Gamma" Version="3.0.0" />
              </ItemGroup>
            </Project>
            """);

        var result = await repo.RunAsync("dependency-floors");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Floors naming a version that is NOT on nuget.org", result.Output);
        Assert.Contains("  Kontent.Ai.Alpha 1.2.0", result.Output);
        Assert.Contains("  Kontent.Ai.Gamma 3.0.0", result.Output);
    }

    [Theory]
    [InlineData("""<PackageVersion Update="Kontent.Ai.Alpha" Version="1.0.0" />""", "Kontent.Ai.Alpha uses Update instead of Include")]
    [InlineData("""<PackageVersion Include="Kontent.Ai.Alpha" Version="1.0.0" Condition="'$(X)' == 'y'" />""", "Kontent.Ai.Alpha is conditional")]
    [InlineData("""<PackageVersion Include="Kontent.Ai.Alpha"><Version>1.0.0</Version></PackageVersion>""", "Kontent.Ai.Alpha has no Version attribute")]
    [InlineData("""<PackageVersion Include="Kontent.Ai.Alpha" Version="$(AlphaFloor)" />""", "Kontent.Ai.Alpha takes its version from a property")]
    [InlineData("""<PackageVersion Include="Kontent.Ai.Unknown" Version="1.0.0" />""", "Kontent.Ai.Unknown is not shipped by any product in eng/products.json")]
    public async Task UnreadableFloor_FailsBeforeAskingTheFeed(string declaration, string error)
    {
        // No feed: a request would fail the run differently.
        using var repo = new FixtureRepo(Products);
        repo.Write("Directory.Packages.props", $"""
            <Project>
              <ItemGroup>
                <PackageVersion Include="Kontent.Ai.Beta" Version="2.0.0" />
                {declaration}
              </ItemGroup>
            </Project>
            """);

        var result = await repo.RunAsync("dependency-floors");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains($"dependency-floors: Directory.Packages.props:4: {error}", result.Error);
    }

    [Fact]
    public async Task ConditionalItemGroup_IsReported()
    {
        using var repo = new FixtureRepo(Products);
        repo.Write("Directory.Packages.props", """
            <Project>
              <ItemGroup Condition="'$(X)' == 'y'">
                <PackageVersion Include="Kontent.Ai.Alpha" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """);

        var result = await repo.RunAsync("dependency-floors");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("Directory.Packages.props:3: Kontent.Ai.Alpha is conditional", result.Error);
    }

    [Fact]
    public async Task NoFloors_Fails()
    {
        using var repo = new FixtureRepo(Products);
        repo.Write("Directory.Packages.props", """<Project><ItemGroup><PackageVersion Include="Some.Other.Package" Version="1.0.0" /></ItemGroup></Project>""");

        var result = await repo.RunAsync("dependency-floors");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("no Kontent.Ai.* entries found", result.Error);
    }

    private static FixtureRepo FloorsRepo(FakeNuGetFeed feed, string packagesProps)
    {
        var repo = new FixtureRepo(Products) { NuGetFeed = feed.Url };
        repo.Write("Directory.Packages.props", packagesProps);
        return repo;
    }
}
