namespace Scripts.Tests;

// Each script finds the repository root on its own. Every one of them runs here from a nested
// folder, in a linked worktree and with no repository at all.
public sealed class RepositoryRootTests
{
    public static TheoryData<string, string[]> Scripts => new()
    {
        { "update-version", ["alpha", "patch"] },
        { "release-notes", ["alpha-v1.2.3"] },
        { "check-packages", ["alpha", "1.2.3", "../../artifacts"] },
        { "release-status", [] },
        { "dependency-floors", [] },
        { "sync-code-samples", ["../../samples", "--check"] },
    };

    [Theory]
    [MemberData(nameof(Scripts))]
    public async Task Worktree_IsARepositoryRoot(string script, string[] args)
    {
        using var feed = new FakeNuGetFeed(new Dictionary<string, string[]> { ["Kontent.Ai.Alpha"] = ["1.2.3"] });
        using var repo = Repo(feed);
        repo.MakeWorktree();

        var result = await repo.RunFromAsync("src/alpha", script, args);

        Assert.True(result.ExitCode == 0, $"{script} exited {result.ExitCode}:\n{result.Output}{result.Error}");
    }

    [Theory]
    [MemberData(nameof(Scripts))]
    public async Task NoRepository_Fails(string script, string[] args)
    {
        using var feed = new FakeNuGetFeed(new Dictionary<string, string[]>());
        using var repo = Repo(feed);
        repo.RemoveGit();

        var result = await repo.RunFromAsync("src/alpha", script, args);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("not inside a git repository", result.Error);
    }

    private static FixtureRepo Repo(FakeNuGetFeed feed)
    {
        const string changelog = """
            # Changelog

            ## Unreleased

            ### Fixed

            - **Fix another thing**

            ## 1.2.3 (2026-12-21)

            ### Fixed

            - **Fix a thing**
            """;
        var repo = new FixtureRepo(new FixtureProduct("alpha", "1.2.3", changelog, Packages: ["Kontent.Ai.Alpha"])) { NuGetFeed = feed.Url };
        repo.Write("Directory.Packages.props", """<Project><ItemGroup><PackageVersion Include="Kontent.Ai.Alpha" Version="1.2.3" /></ItemGroup></Project>""");
        repo.WritePackage("artifacts/Kontent.Ai.Alpha.1.2.3.nupkg", "Kontent.Ai.Alpha", "1.2.3");
        repo.WritePackage("artifacts/Kontent.Ai.Alpha.1.2.3.snupkg", "Kontent.Ai.Alpha", "1.2.3");
        repo.CreateDirectory("samples/net");
        return repo;
    }
}
