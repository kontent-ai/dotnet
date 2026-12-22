using System.Text.RegularExpressions;

namespace Scripts.Tests;

public sealed class UpdateVersionTests
{
    [Theory]
    [InlineData("1.2.3", "major", "2.0.0")]
    [InlineData("1.2.3", "minor", "1.3.0")]
    [InlineData("1.2.3", "patch", "1.2.4")]
    [InlineData("1.2.3-rc.1", "release", "1.2.3")]
    [InlineData("1.2.3-rc.9", "prerelease", "1.2.3-rc.10")]
    [InlineData("1.2.3-preview.1", "prerelease", "1.2.3-preview.2")]
    [InlineData("1.2.3-beta-4", "prerelease", "1.2.3-beta-5")]
    [InlineData("1.2.3-rc1", "prerelease", "1.2.3-rc2")]
    [InlineData("1.2.3", "2.0.0-rc.1", "2.0.0-rc.1")]
    [InlineData("1.2.3-rc9", "1.2.3-rc9.1", "1.2.3-rc9.1")]
    public async Task Bump_WritesVersionAndPromotesUnreleased(string current, string bump, string expected)
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", current));

        var result = await repo.RunAsync("update-version", "alpha", bump);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(expected, repo.Version("alpha"));
        var marker = expected.Contains('-') ? "  _(prerelease)_" : "";
        Assert.Matches(
            $@"## Unreleased\n\n## {Regex.Escape(expected)} \(\d{{4}}-\d{{2}}-\d{{2}}\){Regex.Escape(marker)}\n\n### Fixed\n",
            repo.Changelog("alpha"));
    }

    [Theory]
    [InlineData("1.2.3", "release", "is already stable - nothing to promote")]
    [InlineData("1.2.3", "prerelease", "is already stable. Use an explicit version")]
    [InlineData("1.2.3-rc.1", "patch", "is a prerelease. Use 'prerelease'")]
    [InlineData("1.2.3-rc.1", "major", "is a prerelease. Use 'prerelease'")]
    [InlineData("1.2.3-preview", "prerelease", "has no trailing number to increment")]
    [InlineData("1.2.3", "1.2.3", "is already the current version")]
    [InlineData("1.2.3-rc.1", "1.2.3-RC.1", "is already the current version")]
    [InlineData("1.2.3", "1.2.2", "sorts below the current")]
    [InlineData("1.2.3-beta-9", "prerelease", "sorts below the current")]
    [InlineData("1.2.3-beta-9", "1.2.3-beta-10", "sorts below the current")]
    [InlineData("1.2.3", "1.3", "is not a valid version")]
    [InlineData("1.2.3", "1.3.0.0", "is not a valid version")]
    [InlineData("1.2.3", "01.3.0", "is not a valid version")]
    [InlineData("1.2.3", "1.3.0-rc_1", "is not a valid version")]
    [InlineData("1.2.3", "1.3.0+build.5", "Build metadata (+...) is not part of a NuGet package identity")]
    public async Task InvalidBump_FailsWithoutWriting(string current, string bump, string error)
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", current));
        var versions = repo.Read("eng/Versions.props");
        var changelog = repo.Changelog("alpha");

        var result = await repo.RunAsync("update-version", "alpha", bump);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(error, result.Error);
        Assert.Equal(versions, repo.Read("eng/Versions.props"));
        Assert.Equal(changelog, repo.Changelog("alpha"));
    }

    [Theory]
    [InlineData("1.2.3-beta-8", "prerelease", "1.2.3-beta-9", "is the last label of this form that sorts correctly")]
    [InlineData("1.2.3-rc8", "prerelease", "1.2.3-rc9", "continue with a dotted counter such as 'rc9.1'")]
    [InlineData("1.2.3", "1.3.0-beta-1", "1.3.0-beta-1", "glues its number into one label")]
    [InlineData("1.2.3", "1.3.0-rc01", "1.3.0-rc01", "Prefer a dotted label - 'rc.1'")]
    public async Task GluedNumberLabel_WarnsButBumps(string current, string bump, string expected, string warning)
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", current));

        var result = await repo.RunAsync("update-version", "alpha", bump);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains(warning, result.Error);
        Assert.Equal(expected, repo.Version("alpha"));
    }

    [Fact]
    public async Task Bump_LeavesOtherProductsAlone()
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", "1.2.3"), new FixtureProduct("beta", "1.2.3"));
        var changelog = repo.Changelog("beta");

        var result = await repo.RunAsync("update-version", "alpha", "minor");

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("1.3.0", repo.Version("alpha"));
        Assert.Equal("1.2.3", repo.Version("beta"));
        Assert.Equal(changelog, repo.Changelog("beta"));
    }

    [Theory]
    [InlineData("1.0.0-beta.1")]
    [InlineData("0.0.0-beta.1")]
    [InlineData("1.0.0")]
    public async Task FirstVersion_AddsThePropertyAndPromotesUnreleased(string version)
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", "1.2.3"), new FixtureProduct("delta", null));

        var result = await repo.RunAsync("update-version", "delta", version);

        Assert.Equal(0, result.ExitCode);
        Assert.Contains($"delta: {version}, its first version", result.Output);
        Assert.Equal(
            $"<Project>\n  <PropertyGroup>\n    <alphaVersion>1.2.3</alphaVersion>\n    <deltaVersion>{version}</deltaVersion>\n  </PropertyGroup>\n</Project>\n",
            repo.Read("eng/Versions.props"));
        Assert.Matches($@"## Unreleased\n\n## {Regex.Escape(version)} \(", repo.Changelog("delta"));
    }

    [Fact]
    public async Task FirstVersion_IsAddedOnce()
    {
        using var repo = new FixtureRepo(new FixtureProduct("delta", null));
        repo.Write("eng/Versions.props", "<Project>\n  <PropertyGroup>\n  </PropertyGroup>\n  <PropertyGroup>\n  </PropertyGroup>\n</Project>\n");

        var result = await repo.RunAsync("update-version", "delta", "1.0.0-beta.1");

        Assert.Equal(0, result.ExitCode);
        Assert.Single(Regex.Matches(repo.Read("eng/Versions.props"), "<deltaVersion>"));
    }

    [Theory]
    [InlineData("major", "delta has no version yet. Give its first one explicitly")]
    [InlineData("minor", "delta has no version yet. Give its first one explicitly")]
    [InlineData("patch", "delta has no version yet. Give its first one explicitly")]
    [InlineData("prerelease", "delta has no version yet. Give its first one explicitly")]
    [InlineData("release", "delta has no version yet. Give its first one explicitly")]
    [InlineData("1.0", "is not a valid version")]
    [InlineData("1.0.0+build.5", "Build metadata (+...) is not part of a NuGet package identity")]
    public async Task InvalidFirstVersion_FailsWithoutWriting(string bump, string error)
    {
        using var repo = new FixtureRepo(new FixtureProduct("delta", null));
        var versions = repo.Read("eng/Versions.props");
        var changelog = repo.Changelog("delta");

        var result = await repo.RunAsync("update-version", "delta", bump);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains(error, result.Error);
        Assert.Equal(versions, repo.Read("eng/Versions.props"));
        Assert.Equal(changelog, repo.Changelog("delta"));
    }

    [Fact]
    public async Task EmptyUnreleased_WarnsButBumps()
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", "1.2.3", "# Changelog\n\n## Unreleased\n\n## 1.2.3 (2026-01-01)\n\n- **Old**\n"));

        var result = await repo.RunAsync("update-version", "alpha", "patch");

        Assert.Equal(0, result.ExitCode);
        Assert.Contains("'## Unreleased' is empty", result.Error);
        Assert.Equal("1.2.4", repo.Version("alpha"));
    }

    [Fact]
    public async Task MissingUnreleased_FailsWithoutWriting()
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", "1.2.3", "# Changelog\n\n## 1.2.3 (2026-01-01)\n\n- **Old**\n"));

        var result = await repo.RunAsync("update-version", "alpha", "patch");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("no '## Unreleased' heading", result.Error);
        Assert.Equal("1.2.3", repo.Version("alpha"));
    }

    [Fact]
    public async Task UnknownProduct_Fails()
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", "1.2.3"));

        var result = await repo.RunAsync("update-version", "gamma", "patch");

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("unknown product 'gamma'. Known: alpha", result.Error);
    }
}
