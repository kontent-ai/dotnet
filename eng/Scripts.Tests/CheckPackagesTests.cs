namespace Scripts.Tests;

public sealed class CheckPackagesTests
{
    private const string Folder = "artifacts";

    [Fact]
    public async Task CompleteSet_ListsEveryPackageFile()
    {
        using var repo = CompleteSet();
        repo.Write($"{Folder}/notes.md", "Not a package.");

        var result = await repo.RunAsync("check-packages", "alpha", "1.2.3", Folder);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(
            new[] { Path.Combine(Folder, "Fixture.alpha.1.2.3.nupkg"), Path.Combine(Folder, "Fixture.alpha.1.2.3.snupkg") },
            result.Output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public async Task IdAndVersion_CompareIgnoringCase()
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", "1.2.3-rc.1"));
        repo.WritePackage($"{Folder}/Fixture.alpha.1.2.3-rc.1.nupkg", "FIXTURE.ALPHA", "1.2.3-RC.1");
        repo.WritePackage($"{Folder}/Fixture.alpha.1.2.3-rc.1.snupkg", "FIXTURE.ALPHA", "1.2.3-RC.1");

        var result = await repo.RunAsync("check-packages", "alpha", "1.2.3-rc.1", Folder);

        Assert.Equal(0, result.ExitCode);
    }

    [Theory]
    [InlineData("Fixture.beta.1.2.3.nupkg", "Fixture.beta", "1.2.3", "Unexpected package: Fixture.beta.1.2.3.nupkg is Fixture.beta 1.2.3")]
    [InlineData("Fixture.beta.1.2.3.snupkg", "Fixture.beta", "1.2.3", "Unexpected package: Fixture.beta.1.2.3.snupkg is Fixture.beta 1.2.3")]
    [InlineData("Fixture.alpha.1.2.4.nupkg", "Fixture.alpha", "1.2.4", "Unexpected package: Fixture.alpha.1.2.4.nupkg is Fixture.alpha 1.2.4")]
    [InlineData("renamed.nupkg", "Fixture.alpha", "1.2.3", "Fixture.alpha.1.2.3.nupkg is packed more than once: Fixture.alpha.1.2.3.nupkg, renamed.nupkg")]
    [InlineData("broken.nupkg", null, null, "broken.nupkg is not a readable package")]
    public async Task ExtraFile_Fails(string file, string? id, string? version, string error)
    {
        using var repo = CompleteSet();
        if (id is null) repo.Write($"{Folder}/{file}", "not a zip");
        else repo.WritePackage($"{Folder}/{file}", id, version!);

        await AssertFailsAsync(repo, error);
    }

    [Theory]
    [InlineData(".nupkg", ".snupkg")]
    [InlineData(".snupkg", ".nupkg")]
    public async Task MissingFile_Fails(string present, string missing)
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", "1.2.3"));
        repo.WritePackage($"{Folder}/Fixture.alpha.1.2.3{present}", "Fixture.alpha", "1.2.3");

        await AssertFailsAsync(repo, $"Missing expected package: Fixture.alpha.1.2.3{missing}");
    }

    [Fact]
    public async Task FileName_IsNotTheIdentity()
    {
        using var repo = new FixtureRepo(new FixtureProduct("alpha", "1.2.3"));
        repo.WritePackage($"{Folder}/Fixture.alpha.1.2.3.nupkg", "Fixture.alpha", "1.2.4");
        repo.WritePackage($"{Folder}/Fixture.alpha.1.2.3.snupkg", "Fixture.alpha", "1.2.3");

        await AssertFailsAsync(repo,
            "Unexpected package: Fixture.alpha.1.2.3.nupkg is Fixture.alpha 1.2.4",
            "Missing expected package: Fixture.alpha.1.2.3.nupkg");
    }

    [Fact]
    public async Task UnknownProduct_Fails()
    {
        using var repo = CompleteSet();

        var result = await repo.RunAsync("check-packages", "beta", "1.2.3", Folder);

        Assert.Equal(1, result.ExitCode);
        Assert.Contains("unknown product 'beta'", result.Error);
    }

    private static FixtureRepo CompleteSet()
    {
        var repo = new FixtureRepo(new FixtureProduct("alpha", "1.2.3"));
        repo.WritePackage($"{Folder}/Fixture.alpha.1.2.3.nupkg", "Fixture.alpha", "1.2.3");
        repo.WritePackage($"{Folder}/Fixture.alpha.1.2.3.snupkg", "Fixture.alpha", "1.2.3");
        return repo;
    }

    // A failed check prints no list, so Publish has nothing to push.
    private static async Task AssertFailsAsync(FixtureRepo repo, params string[] errors)
    {
        var result = await repo.RunAsync("check-packages", "alpha", "1.2.3", Folder);

        Assert.Equal(1, result.ExitCode);
        Assert.All(errors, error => Assert.Contains(error, result.Error));
        Assert.Empty(result.Output);
    }
}
