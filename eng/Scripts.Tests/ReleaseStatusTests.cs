namespace Scripts.Tests;

public sealed class ReleaseStatusTests
{
    private static readonly FixtureProduct[] Products =
    [
        new("alpha", "1.2.3"),
        new("beta", "2.0.0-rc.1"),
        new("gamma", "3.0.0", Packages: ["Fixture.gamma", "Fixture.gamma.Extra"]),
    ];

    private static readonly Dictionary<string, string[]> Published = new()
    {
        ["Fixture.alpha"] = ["1.2.2", "1.2.3"],
        ["Fixture.beta"] = ["1.0.0"],
        ["Fixture.gamma"] = ["3.0.0"],
    };

    [Fact]
    public async Task Order_ListsWhatPublishHasToDo()
    {
        using var feed = new FakeNuGetFeed(Published);
        using var repo = new FixtureRepo(Products) { NuGetFeed = feed.Url };

        var result = await repo.RunAsync("release-status", "--order");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            new[]
            {
                "beta\t2.0.0-rc.1\tbeta-v2.0.0-rc.1\tFixture.beta 2.0.0-rc.1\tPREPARED, NOT PUBLISHED\tprerelease",
                "gamma\t3.0.0\tgamma-v3.0.0\tFixture.gamma 3.0.0\tPARTIALLY PUBLISHED\t",
            },
            result.Output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public async Task Order_WithPublished_ListsEveryProduct()
    {
        using var feed = new FakeNuGetFeed(Published);
        using var repo = new FixtureRepo(Products) { NuGetFeed = feed.Url };

        var result = await repo.RunAsync("release-status", "--order", "--include-published");

        Assert.Equal(0, result.ExitCode);
        Assert.StartsWith("alpha\t1.2.3\talpha-v1.2.3\tFixture.alpha 1.2.3\tpublished\t", result.Output);
    }

    [Fact]
    public async Task Report_NamesThePendingProducts()
    {
        using var feed = new FakeNuGetFeed(Published);
        using var repo = new FixtureRepo(Products) { NuGetFeed = feed.Url };

        var result = await repo.RunAsync("release-status");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("missing: Fixture.gamma.Extra", result.Output);
        Assert.Contains("beta 2.0.0-rc.1 - publish it with the Publish workflow", result.Output);
        Assert.DoesNotContain("alpha 1.2.3 - publish", result.Output);
    }

    [Theory]
    [InlineData("--order")]
    [InlineData("--order", "--include-published")]
    public async Task Order_LeavesOutAProductThatNeverShipped(params string[] args)
    {
        using var feed = new FakeNuGetFeed(Published);
        using var repo = new FixtureRepo([.. Products, new("delta", null)]) { NuGetFeed = feed.Url };

        var result = await repo.RunAsync("release-status", args);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("beta\t2.0.0-rc.1\t", result.Output);
        Assert.DoesNotContain("delta", result.Output);
    }

    [Fact]
    public async Task Report_DoesNotCallAProductThatNeverShippedPending()
    {
        using var feed = new FakeNuGetFeed(Published);
        using var repo = new FixtureRepo(new("alpha", "1.2.3"), new("delta", null)) { NuGetFeed = feed.Url };

        var result = await repo.RunAsync("release-status");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("NOT YET RELEASED", result.Output);
        Assert.DoesNotContain("Prepared but not on NuGet", result.Output);
    }

    [Fact]
    public async Task Order_FailsWithoutAVersionWhenAnyPackageShipped()
    {
        using var feed = new FakeNuGetFeed(Published);
        using var repo = new FixtureRepo(new FixtureProduct("gamma", null, Packages: ["Fixture.gamma.Extra", "Fixture.gamma"]))
        {
            NuGetFeed = feed.Url,
        };

        var result = await repo.RunAsync("release-status", "--order");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("a product has no declared version", result.Error);
    }

    // A hotfix from a commit that listed delta before its first release, run after that release.
    [Fact]
    public async Task Order_ForNamedProducts_IgnoresAnotherThatShippedSince()
    {
        using var feed = new FakeNuGetFeed(new Dictionary<string, string[]>(Published) { ["Fixture.delta"] = ["1.0.0-beta.1"] });
        using var repo = new FixtureRepo([.. Products, new("delta", null)]) { NuGetFeed = feed.Url };

        var everything = await repo.RunAsync("release-status", "--order", "--include-published");
        var hotfix = await repo.RunAsync("release-status", "--order", "--include-published", "beta", "alpha");

        Assert.Equal(1, everything.ExitCode);
        Assert.Contains("a product has no declared version: delta", everything.Error);
        Assert.Equal(0, hotfix.ExitCode);
        Assert.Equal(
            new[] { "alpha", "beta" },
            hotfix.Output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Select(row => row.Split('\t')[0]));
    }

    [Theory]
    [InlineData("delta", "a product has no declared version: delta")]
    [InlineData("omega", "unknown product 'omega'")]
    public async Task Order_ForANamedProductItCannotPublish_Fails(string product, string error)
    {
        using var feed = new FakeNuGetFeed(Published);
        using var repo = new FixtureRepo([.. Products, new("delta", null)]) { NuGetFeed = feed.Url };

        var result = await repo.RunAsync("release-status", "--order", "alpha", product);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(error, result.Error);
        Assert.Empty(result.Output);
    }

    [Fact]
    public async Task Order_FailsWhenTheFeedCannotSayWhetherAProductShipped()
    {
        using var feed = new FakeNuGetFeed(Published, failing: "Fixture.delta");
        using var repo = new FixtureRepo(new FixtureProduct("delta", null)) { NuGetFeed = feed.Url };

        var result = await repo.RunAsync("release-status", "--order");

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("503", result.Error);
    }

    [Fact]
    public async Task Order_FailsWithoutADeclaredVersion()
    {
        using var feed = new FakeNuGetFeed(Published);
        using var repo = new FixtureRepo(Products) { NuGetFeed = feed.Url };
        repo.Write("eng/Versions.props", "<Project><PropertyGroup><alphaVersion>1.2.3</alphaVersion></PropertyGroup></Project>");

        var result = await repo.RunAsync("release-status", "--order");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("a product has no declared version", result.Error);
        Assert.Empty(result.Output);
    }
}
