// Bumps a product's version in eng/Versions.props and promotes its changelog's
// "## Unreleased" section to the new version. Leaves both files unstaged.
//
//   dotnet run eng/scripts/update-version.cs -- <product> <major|minor|patch|x.y.z>
//   dotnet run eng/scripts/update-version.cs -- aspnetcore 1.0.0-preview.1

#:package NuGet.Versioning

using System.Numerics;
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
if (!match.Success) { Console.Error.WriteLine($"{versionProperty} not found in eng/Versions.props"); return 1; }

if (!NuGetVersion.TryParseStrict(match.Groups[2].Value, out var current) || current.HasMetadata)
{
    Console.Error.WriteLine($"Invalid {versionProperty} in eng/Versions.props: '{match.Groups[2].Value}'");
    return 1;
}

var next = NextVersion(current, bump);
if (next is null) return 1;

if (!NuGetVersion.TryParseStrict(next, out var candidate) || candidate.HasMetadata)
{
    Console.Error.WriteLine($"'{next}' must be major.minor.patch with an optional prerelease label and no build metadata.");
    return 1;
}

var order = VersionComparer.VersionRelease.Compare(candidate, current);
if (order <= 0)
{
    Console.Error.WriteLine(order == 0
        ? $"NuGet considers '{next}' and '{current}' the same version."
        : $"NuGet sorts '{next}' below '{current}'. Choose a higher explicit version.");
    return 1;
}

// A dotted counter sorts numerically. A suffix such as beta-9 sorts as text.
if (candidate.IsPrerelease)
{
    var label = candidate.ReleaseLabels.Last();
    var suffix = Regex.Match(label, @"[0-9]+$");
    if (suffix.Success && suffix.Index > 0 && (bump != "prerelease" || suffix.Value == "9"))
        Console.Error.WriteLine($"warning: NuGet compares '{label}' as text. Prefer a dotted counter such as rc.1.");
}

// --- rewrite eng/Versions.props ----------------------------------------------
// Braces are required: a bare "$1" followed by a digit would be read as group $10.
File.WriteAllText(versionsPath, propRegex.Replace(versionsXml, $"${{1}}{next}${{3}}", 1));

// --- promote the changelog ----------------------------------------------------
var changelog = File.ReadAllText(changelogPath);
if (!changelog.Contains("## Unreleased"))
{
    Console.Error.WriteLine($"no '## Unreleased' heading in {changelogPath}");
    return 1;
}

var body = Regex.Match(changelog, @"## Unreleased\s*\n(.*?)(?=\n## |\z)", RegexOptions.Singleline).Groups[1].Value.Trim();
if (body.Length == 0)
    Console.Error.WriteLine("warning: '## Unreleased' is empty - releasing with no changelog entries");

var today = DateTime.UtcNow.ToString("yyyy-MM-dd");
// Every prerelease entry in these changelogs carries this marker, so a reader scanning the file
// can tell at a glance which versions are not GA. Keep generated headings consistent with that.
var heading = $"## {next} ({today})" + (candidate.IsPrerelease ? "  _(prerelease)_" : "");
changelog = changelog.Replace("## Unreleased", $"## Unreleased\n\n{heading}", StringComparison.Ordinal);
File.WriteAllText(changelogPath, changelog);

Console.WriteLine($"{product}: {current} -> {next}");
Console.WriteLine($"  eng/Versions.props   {versionProperty} updated");
Console.WriteLine($"  {entry.GetProperty("changelog").GetString()}  '## Unreleased' promoted to '{heading}'");
Console.WriteLine();
Console.WriteLine($"Review and commit. The Publish workflow tags {product}-v{next} when it ships.");
return 0;

static string? NextVersion(NuGetVersion current, string bump)
{
    switch (bump)
    {
        case "prerelease":
        case "release":
            if (!current.IsPrerelease)
            {
                Console.Error.WriteLine($"'{current}' is already stable. Use an explicit version to start a prerelease.");
                return null;
            }
            var core = current.Version.ToString(3);
            if (bump == "release") return core;

            // Keep existing label styles such as preview.1, beta-4 and rc1.
            var suffix = Regex.Match(current.Release, @"[0-9]+$");
            if (!suffix.Success)
            {
                Console.Error.WriteLine($"'{current}' has no trailing number to increment. Use an explicit version.");
                return null;
            }
            return $"{core}-{current.Release[..suffix.Index]}{BigInteger.Parse(suffix.Value) + 1}";

        case "major" or "minor" or "patch":
            if (current.IsPrerelease)
            {
                Console.Error.WriteLine($"'{current}' is a prerelease. Use 'prerelease', 'release' or an explicit version.");
                return null;
            }
            return bump switch
            {
                "major" => $"{current.Major + 1L}.0.0",
                "minor" => $"{current.Major}.{current.Minor + 1L}.0",
                _ => $"{current.Major}.{current.Minor}.{current.Patch + 1L}",
            };

        default:
            return bump;
    }
}

static string? FindRepoRoot()
{
    var dir = Directory.GetCurrentDirectory();
    while (dir is not null && !Directory.Exists(Path.Combine(dir, ".git")))
        dir = Path.GetDirectoryName(dir);
    return dir;
}
