// Reshapes one CHANGELOG.md entry into GitHub Release notes: drops the version heading,
// promotes the entry's "###" sections to "##", appends an install snippet.
//
//   dotnet run eng/scripts/release-notes.cs -- management-v9.0.0-beta-5
//
// Exits non-zero when the changelog has no heading for the version or the entry is empty - the
// Publish workflow runs it before pushing, so that is what stops a release with no notes.

using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

if (args.Length != 1)
{
    Console.Error.WriteLine("usage: release-notes <product>-v<version>");
    return 1;
}

var tag = args[0];
var repoRoot = FindRepoRoot();
if (repoRoot is null) return Fail("not inside a git repository");

var m = Regex.Match(tag, @"^(?<product>.+)-v(?<version>.+)$");
if (!m.Success) return Fail($"tag '{tag}' is not in <product>-v<version> form");

var product = m.Groups["product"].Value;
var version = m.Groups["version"].Value;

using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(repoRoot, "eng", "products.json")));
if (!doc.RootElement.TryGetProperty(product, out var entry))
    return Fail($"unknown product '{product}'");

var changelogRel = entry.GetProperty("changelog").GetString()!;
var changelog = File.ReadAllText(Path.Combine(repoRoot, changelogRel));

// Capture from this version's heading up to the next "## " heading (or end of file).
var section = Regex.Match(
    changelog,
    $@"^##\s+{Regex.Escape(version)}(?:\s[^\n]*)?\n(?<body>.*?)(?=^##\s|\z)",
    RegexOptions.Multiline | RegexOptions.Singleline);

if (!section.Success)
    return Fail($"{changelogRel} has no '## {version}' heading");

var body = section.Groups["body"].Value.Trim();
if (body.Length == 0)
    return Fail($"the '## {version}' entry in {changelogRel} is empty");

// A new stable major is the one release whose page is read by people who never saw a prerelease,
// and the sections below the heading only describe the delta since the last one - often nothing.
// The overview is the prose above the first "###"; requiring it here is the only check that the
// entry was written for that audience. Patches, minors and prereleases are exempt.
if (Regex.IsMatch(version, @"^\d+\.0\.0$") && body.StartsWith("###", StringComparison.Ordinal))
    return Fail(
        $"the '## {version}' entry in {changelogRel} is a new stable major with no overview. " +
        "Add prose above the first '###' saying what the release is, what a consumer upgrading from " +
        "the previous stable major has to do, and where the upgrade guide is. See RELEASING.md.");

// Promote the entry's own headings one level: "### Fixes" reads better as "## Fixes" on a
// release page. Fenced code blocks are skipped so shell comments are not rewritten.
var output = new StringBuilder();
var inFence = false;
foreach (var line in body.Replace("\r\n", "\n").Split('\n'))
{
    if (line.TrimStart().StartsWith("```", StringComparison.Ordinal)) inFence = !inFence;
    output.AppendLine(!inFence && line.StartsWith("###", StringComparison.Ordinal) ? line[1..] : line);
}

// Repository links in a changelog entry point at main, which is right in the repository and wrong
// on a release page: main moves on, so a published page would come to describe a later major. The
// tag is immutable and exists before the first package is pushed, so the page keeps pointing at the
// docs that shipped with it.
var rendered = output.ToString().Replace(
    "https://github.com/kontent-ai/dotnet/blob/main/",
    $"https://github.com/kontent-ai/dotnet/blob/{tag}/",
    StringComparison.Ordinal);
output.Clear();
output.Append(rendered);

// Pinned to this version: an older release page must not install a newer major, and a
// prerelease page must name its own prerelease. A tool package installs as a tool.
var primaryPackage = entry.GetProperty("expectedPackages")[0].GetString()!;
var primaryProject = File.ReadAllText(Path.Combine(repoRoot, entry.GetProperty("projects")[0].GetString()!));
var install = primaryProject.Contains("<PackAsTool>true</PackAsTool>", StringComparison.OrdinalIgnoreCase)
    ? $"dotnet tool install -g {primaryPackage} --version {version}"
    : $"dotnet add package {primaryPackage} --version {version}";

output.AppendLine();
output.AppendLine("## Installation");
output.AppendLine();
output.AppendLine("```bash");
output.AppendLine(install);
output.AppendLine("```");
output.AppendLine();
output.AppendLine($"**Full changelog**: [`{changelogRel}`](https://github.com/kontent-ai/dotnet/blob/{tag}/{changelogRel})");

Console.Write(output.ToString());
return 0;

static int Fail(string message)
{
    Console.Error.WriteLine($"release-notes: {message}");
    return 1;
}

static string? FindRepoRoot()
{
    var dir = Directory.GetCurrentDirectory();
    // .git is a folder in a clone and a file in a linked worktree.
    while (dir is not null && !Path.Exists(Path.Combine(dir, ".git")))
        dir = Path.GetDirectoryName(dir);
    return dir;
}
