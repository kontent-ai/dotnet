// Bumps a product's version in eng/Versions.props and promotes its changelog's
// "## Unreleased" section to the new version. Leaves both files unstaged.
//
//   dotnet run eng/scripts/update-version.cs -- <product> <major|minor|patch|x.y.z>
//   dotnet run eng/scripts/update-version.cs -- aspnetcore 1.0.0-preview.1

#:package NuGet.Versioning

using System.Text.Json;
using System.Text.RegularExpressions;
using NuGet.Versioning;

if (args.Length != 2)
{
    Console.Error.WriteLine("usage: update-version <product> <major|minor|patch|prerelease|release|explicit-version>");
    return 1;
}

var (product, bump) = (args[0], args[1]);

var repoRoot = FindRepoRoot();
if (repoRoot is null) { Console.Error.WriteLine("not inside a git repository"); return 1; }

var productsPath = Path.Combine(repoRoot, "eng", "products.json");
var versionsPath = Path.Combine(repoRoot, "eng", "Versions.props");

using var doc = JsonDocument.Parse(File.ReadAllText(productsPath));
if (!doc.RootElement.TryGetProperty(product, out var entry))
{
    Console.Error.WriteLine($"unknown product '{product}'. Known: {string.Join(", ", doc.RootElement.EnumerateObject().Select(p => p.Name))}");
    return 1;
}

var versionProperty = entry.GetProperty("versionProperty").GetString()!;
var changelogPath = Path.Combine(repoRoot, entry.GetProperty("changelog").GetString()!);

// --- read the current version -------------------------------------------------
var versionsXml = File.ReadAllText(versionsPath);
var propRegex = new Regex($@"(<{versionProperty}>)([^<]*)(</{versionProperty}>)");
var match = propRegex.Match(versionsXml);
// A product has no property until its first release.
var current = match.Success ? NuGetVersion.Parse(match.Groups[2].Value) : null;
var next = current is null ? FirstVersion(product, bump) : NextVersion(current, bump);
if (next is null || (current is not null && !Advances(next, current)))
{
    Console.Error.WriteLine($"cannot apply '{bump}' to '{current?.ToString() ?? product}'");
    return 1;
}

// A number glued into a label compares as text, so beta-10 sorts below beta-9. A dotted counter
// such as rc.10 compares as a number.
var label = next.ReleaseLabels.LastOrDefault() ?? "";
var suffix = Regex.Match(label, @"[0-9]+$");
if (suffix.Success && suffix.Index > 0)
{
    var prefix = label[..suffix.Index];
    if (bump != "prerelease")
    {
        Console.Error.WriteLine($"warning: '{label}' glues its number into one label, so '{prefix}10' would sort before '{prefix}2'.");
        Console.Error.WriteLine($"         Prefer a dotted label - '{prefix.TrimEnd('-', '.')}.{suffix.Value.TrimStart('0').PadLeft(1, '0')}' compares the number numerically.");
    }
    else if (suffix.Value.All(digit => digit == '9'))
    {
        Console.Error.WriteLine($"warning: '{label}' is the last label of this form that sorts correctly - the next one would sort before it.");
        Console.Error.WriteLine($"         Release it next, or continue with a dotted counter such as '{label}.1'.");
    }
}

// --- check the changelog before writing anything -------------------------------
var changelog = File.ReadAllText(changelogPath);
if (!changelog.Contains("## Unreleased"))
{
    Console.Error.WriteLine($"no '## Unreleased' heading in {changelogPath}");
    return 1;
}

var body = Regex.Match(changelog, @"^## Unreleased[^\n]*\n(.*?)(?=^##\s|\z)", RegexOptions.Multiline | RegexOptions.Singleline).Groups[1].Value.Trim();
if (body.Length == 0)
    Console.Error.WriteLine("warning: '## Unreleased' is empty - releasing with no changelog entries");

// --- rewrite eng/Versions.props ----------------------------------------------
// Braces are required: a bare "$1" followed by a digit would be read as group $10.
File.WriteAllText(versionsPath, current is null
    ? new Regex("</PropertyGroup>").Replace(versionsXml, $"  <{versionProperty}>{next}</{versionProperty}>\n  </PropertyGroup>", 1)
    : propRegex.Replace(versionsXml, $"${{1}}{next}${{3}}", 1));

// --- promote the changelog ----------------------------------------------------
var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
// Every prerelease entry in these changelogs carries this marker, so a reader scanning the file
// can tell at a glance which versions are not GA. Keep generated headings consistent with that.
var heading = $"## {next} ({today})" + (next.IsPrerelease ? "  _(prerelease)_" : "");
changelog = changelog.Replace("## Unreleased", $"## Unreleased\n\n{heading}", StringComparison.Ordinal);
File.WriteAllText(changelogPath, changelog);

Console.WriteLine(current is null ? $"{product}: {next}, its first version" : $"{product}: {current} -> {next}");
Console.WriteLine($"  eng/Versions.props   {versionProperty} {(current is null ? "added" : "updated")}");
Console.WriteLine($"  {entry.GetProperty("changelog").GetString()}  '## Unreleased' promoted to '{heading}'");
Console.WriteLine();
Console.WriteLine($"Review and commit. The Publish workflow tags {product}-v{next} when it ships.");
return 0;

static NuGetVersion? FirstVersion(string product, string bump)
{
    if (bump is not ("major" or "minor" or "patch" or "prerelease" or "release")) return ExplicitVersion(bump);

    Console.Error.WriteLine($"{product} has no version yet. Give its first one explicitly, such as 1.0.0-beta.1.");
    return null;
}

static NuGetVersion? NextVersion(NuGetVersion current, string bump)
{
    var stable = new NuGetVersion(current.Major, current.Minor, current.Patch);

    switch (bump)
    {
        case "prerelease":
            if (!current.IsPrerelease)
            {
                Console.Error.WriteLine($"'{current}' is already stable. Use an explicit version to start a prerelease.");
                return null;
            }
            // Keep existing label styles such as preview.1, beta-4 and rc1.
            var suffix = Regex.Match(current.Release, @"[0-9]+$");
            if (!suffix.Success)
            {
                Console.Error.WriteLine($"prerelease suffix '{current.Release}' has no trailing number to increment. Use an explicit version.");
                return null;
            }
            return NuGetVersion.Parse($"{stable}-{current.Release[..suffix.Index]}{int.Parse(suffix.Value) + 1}");

        case "release":
            if (!current.IsPrerelease)
            {
                Console.Error.WriteLine($"'{current}' is already stable - nothing to promote.");
                return null;
            }
            return stable;

        case "major" or "minor" or "patch":
            if (current.IsPrerelease)
            {
                Console.Error.WriteLine($"'{current}' is a prerelease. Use 'prerelease' ({current} -> next), 'release' (-> {stable}), or an explicit version.");
                return null;
            }
            return bump switch
            {
                "major" => new NuGetVersion(current.Major + 1, 0, 0),
                "minor" => new NuGetVersion(current.Major, current.Minor + 1, 0),
                _ => new NuGetVersion(current.Major, current.Minor, current.Patch + 1),
            };

        default:
            return ExplicitVersion(bump);
    }
}

static NuGetVersion? ExplicitVersion(string version)
{
    if (NuGetVersion.TryParseStrict(version, out var requested) && !requested.HasMetadata)
        return requested;

    Console.Error.WriteLine($"'{version}' is not a valid version. Expected major.minor.patch with an " +
                            "optional prerelease label - 9.0.0, 9.0.0-rc.1, 0.17.0-preview.2.");
    if (version.Contains('+'))
        Console.Error.WriteLine("Build metadata (+...) is not part of a NuGet package identity - drop it.");
    return null;
}

// A version below the current one still publishes, but nuget.org never offers it as the newest.
static bool Advances(NuGetVersion next, NuGetVersion current)
{
    var order = VersionComparer.VersionRelease.Compare(next, current);
    if (order > 0) return true;

    Console.Error.WriteLine(order == 0
        ? $"'{next}' is already the current version - nothing to bump."
        : $"'{next}' sorts below the current '{current}', so releasing it would leave '{current}' as the newest " +
          "version on nuget.org. If the current value is wrong and was never published, correct eng/Versions.props " +
          "directly rather than bumping to it.");
    return false;
}

static string? FindRepoRoot()
{
    var dir = Directory.GetCurrentDirectory();
    // .git is a folder in a clone and a file in a linked worktree.
    while (dir is not null && !Path.Exists(Path.Combine(dir, ".git")))
        dir = Path.GetDirectoryName(dir);
    return dir;
}
