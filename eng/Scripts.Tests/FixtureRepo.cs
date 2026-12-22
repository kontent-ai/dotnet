using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Scripts.Tests;

// Packages default to the one package Fixture.<name>. A product without a version has never been released.
internal sealed record FixtureProduct(
    string Name,
    string? Version,
    string Changelog = FixtureProduct.DefaultChangelog,
    bool IsTool = false,
    string[]? Packages = null,
    string[]? DependsOn = null)
{
    public string[] ExpectedPackages => Packages ?? [$"Fixture.{Name}"];

    public const string DefaultChangelog = """
        # Changelog

        ## Unreleased

        ### Fixed

        - **Fix a thing**

        ## 1.0.0 (2026-01-01)

        ### Added

        - **First release**
        """;
}

// A throwaway repository holding only what the release scripts read: the product manifest,
// eng/Versions.props, each product's changelog and its first project file. The space in its path
// is deliberate: every script gets run from a path with one.
internal sealed class FixtureRepo : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("kontent scripts-");

    public FixtureRepo(params FixtureProduct[] products)
    {
        // The scripts take the nearest directory holding .git as the repository root, and global.json
        // keeps `dotnet run` on the SDK the scripts were built with.
        Directory.CreateDirectory(PathOf(".git"));
        File.Copy(Path.Combine(ScriptRunner.RepoRoot, "global.json"), PathOf("global.json"));

        Write("eng/products.json", JsonSerializer.Serialize(products.ToDictionary(p => p.Name, p => new
        {
            versionProperty = $"{p.Name}Version",
            changelog = ChangelogPath(p.Name),
            projects = new[] { ProjectPath(p.Name) },
            expectedPackages = p.ExpectedPackages,
            dependsOn = p.DependsOn ?? [],
        })));

        var properties = string.Concat(products.Where(p => p.Version is not null).Select(p => $"    <{p.Name}Version>{p.Version}</{p.Name}Version>\n"));
        Write("eng/Versions.props", $"<Project>\n  <PropertyGroup>\n{properties}  </PropertyGroup>\n</Project>\n");

        foreach (var product in products)
        {
            Write(ChangelogPath(product.Name), product.Changelog);
            Write(ProjectPath(product.Name), product.IsTool
                ? "<Project><PropertyGroup><PackAsTool>true</PackAsTool></PropertyGroup></Project>"
                : "<Project />");
        }
    }

    public string Read(string relativePath) => File.ReadAllText(PathOf(relativePath));

    public string Changelog(string product) => Read(ChangelogPath(product));

    public string Version(string product) =>
        Regex.Match(Read("eng/Versions.props"), $"<{product}Version>([^<]*)<").Groups[1].Value;

    // Where the scripts that read nuget.org look instead: a FakeNuGetFeed's URL.
    public string? NuGetFeed { get; set; }

    public Task<ScriptResult> RunAsync(string script, params string[] args) => RunFromAsync(".", script, args);

    public Task<ScriptResult> RunFromAsync(string relativeDirectory, string script, params string[] args)
    {
        var directory = PathOf(relativeDirectory);
        Directory.CreateDirectory(directory);
        return ScriptRunner.RunAsync(script, directory, args, NuGetFeed);
    }

    // A linked worktree's .git is a file pointing at the main repository's git directory.
    public void MakeWorktree()
    {
        Directory.Delete(PathOf(".git"));
        Write(".git", "gitdir: /elsewhere/.git/worktrees/fixture\n");
    }

    public void RemoveGit() => Directory.Delete(PathOf(".git"));

    public void CreateDirectory(string relativePath) => Directory.CreateDirectory(PathOf(relativePath));

    public void Write(string relativePath, string content)
    {
        var path = PathOf(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content.ReplaceLineEndings("\n"));
    }

    // A package as far as the scripts read one: a zip with its .nuspec at the root.
    public void WritePackage(string relativePath, string id, string version)
    {
        var path = PathOf(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        using var nuspec = new StreamWriter(zip.CreateEntry($"{id}.nuspec").Open());
        nuspec.Write($"""<package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd"><metadata><id>{id}</id><version>{version}</version></metadata></package>""");
    }

    public void Dispose() => _root.Delete(recursive: true);

    private static string ChangelogPath(string product) => $"src/{product}/CHANGELOG.md";

    private static string ProjectPath(string product) => $"src/{product}/{product}.csproj";

    private string PathOf(string relativePath) => Path.Combine(_root.FullName, relativePath);
}
