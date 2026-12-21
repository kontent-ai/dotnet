namespace Scripts.Tests;

public sealed class ReleaseNotesTests
{
    private const string Changelog = """
        # Changelog

        ## Unreleased

        ## 1.2.3 (2026-12-21)

        ### Fixed

        - **Fix a thing**

          See the [guide](https://github.com/kontent-ai/dotnet/blob/main/docs/guide.md).

        ```sh
        ### a shell comment, not a heading
        ```

        ## 1.2.3-rc.1 (2026-12-01)  _(prerelease)_

        ### Added

        - **Prerelease feature**

        ## 1.2.2 (2026-11-01)

        ## 1.2.1 (2026-10-01)

        - **Older fix**
        """;

    [Fact]
    public async Task Entry_RendersAsReleaseNotes()
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", "1.2.3", Changelog));

        var result = await repo.RunAsync("release-notes", "alpha-v1.2.3");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("""
            ## Fixed

            - **Fix a thing**

              See the [guide](https://github.com/kontent-ai/dotnet/blob/alpha-v1.2.3/docs/guide.md).

            ```sh
            ### a shell comment, not a heading
            ```

            ## Installation

            ```bash
            dotnet add package Fixture.alpha --version 1.2.3
            ```

            **Full changelog**: [`src/alpha/CHANGELOG.md`](https://github.com/kontent-ai/dotnet/blob/alpha-v1.2.3/src/alpha/CHANGELOG.md)

            """, result.Output, ignoreLineEndingDifferences: true);
    }

    [Fact]
    public async Task ToolPackage_InstallsAsTool()
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", "1.2.3", Changelog, IsTool: true));

        var result = await repo.RunAsync("release-notes", "alpha-v1.2.3");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("dotnet tool install -g Fixture.alpha --version 1.2.3", result.Output);
    }

    [Theory]
    [InlineData("alpha-v9.9.9", "has no '## 9.9.9' heading")]
    [InlineData("alpha-v1.2.2", "the '## 1.2.2' entry in src/alpha/CHANGELOG.md is empty")]
    [InlineData("gamma-v1.0.0", "unknown product 'gamma'")]
    [InlineData("alpha1.2.3", "is not in <product>-v<version> form")]
    public async Task InvalidRequest_Fails(string tag, string error)
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", "1.2.3", Changelog));

        var result = await repo.RunAsync("release-notes", tag);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(error, result.Error);
        Assert.Empty(result.Output);
    }

    [Theory]
    [InlineData("2.0.0", "### Breaking changes\n\n- **Drop a thing**", false)]
    [InlineData("2.0.0", "The second major, on .NET 10.\n\n### Breaking changes\n\n- **Drop a thing**", true)]
    [InlineData("2.0.0-rc.1", "### Breaking changes\n\n- **Drop a thing**", true)]
    [InlineData("1.3.0", "### Added\n\n- **Add a thing**", true)]
    public async Task StableMajor_RequiresOverview(string version, string entry, bool renders)
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", version, $"# Changelog\n\n## {version} (2026-12-21)\n\n{entry}\n"));

        var result = await repo.RunAsync("release-notes", $"alpha-v{version}");

        Assert.Equal(renders ? 0 : 1, result.ExitCode);
        Assert.Equal(!renders, result.Error.Contains("is a new stable major with no overview"));
    }
}
