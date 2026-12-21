// Reports how far each cross-product floor in Directory.Packages.props lags nuget.org.
//
//   dotnet run eng/scripts/dependency-floors.cs
//
// Lagging is NOT an error - a floor is a minimum, and raising it forces every downstream
// consumer to upgrade, so this reports and leaves the decision to a human. Exits non-zero only
// when a floor names a version not on nuget.org at all, which breaks every restore in the repo.
//
// Ordering is nuget.org's own SemVer order, in which `beta-5` is a single alphanumeric
// identifier compared as text - so `9.0.0-beta-10` sorts BEFORE `9.0.0-beta-5`. The
// out-of-order pass below catches that rather than under-reporting it.
//
// KONTENT_NUGET_FEED replaces nuget.org's flat container URL. The script tests point it at a local feed.

using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

var repoRoot = FindRepoRoot();
if (repoRoot is null) { Console.Error.WriteLine("dependency-floors: not inside a git repository"); return 1; }

var products = JsonDocument.Parse(File.ReadAllText(Path.Combine(repoRoot, "eng", "products.json")));
var packagesProps = XDocument.Load(Path.Combine(repoRoot, "Directory.Packages.props"), LoadOptions.SetLineInfo);

// Which product ships each package, and which products consume that product. dependsOn is the
// declared cross-product graph, so this stays right as products are added without a second list.
var owner = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
foreach (var product in products.RootElement.EnumerateObject())
    foreach (var pkg in product.Value.GetProperty("expectedPackages").EnumerateArray())
        owner[pkg.GetString()!] = product.Name;

string[] ConsumersOf(string package) =>
    owner.TryGetValue(package, out var shippedBy)
        ? [.. products.RootElement.EnumerateObject()
            .Where(p => p.Value.GetProperty("dependsOn").EnumerateArray().Any(d => d.GetString() == shippedBy))
            .Select(p => p.Name)]
        : [];

// Every Kontent.Ai.* declaration is either checked or reported: a floor this script cannot read
// would otherwise drop out of the check unnoticed.
var declarations = packagesProps.Descendants()
    .Where(e => e.Name.LocalName == "PackageVersion")
    .Select(e => (Element: e, Id: (string?)e.Attribute("Include") ?? (string?)e.Attribute("Update") ?? ""))
    .Where(d => d.Id.StartsWith("Kontent.Ai.", StringComparison.OrdinalIgnoreCase))
    .ToList();

if (declarations.Count == 0)
{
    Console.Error.WriteLine("dependency-floors: no Kontent.Ai.* entries found in Directory.Packages.props");
    return 1;
}

var unreadable = declarations
    .Select(d => (d.Element, d.Id, Problem: ProblemWith(d.Element, d.Id)))
    .Where(d => d.Problem is not null)
    .Select(d => $"Directory.Packages.props:{((IXmlLineInfo)d.Element).LineNumber}: {d.Id} {d.Problem}")
    .ToList();
if (unreadable.Count > 0)
{
    unreadable.ForEach(u => Console.Error.WriteLine($"dependency-floors: {u}"));
    Console.Error.WriteLine("dependency-floors: declare each floor as <PackageVersion Include=\"<id>\" Version=\"<version>\" />, with no condition.");
    return 1;
}

var feed = Environment.GetEnvironmentVariable("KONTENT_NUGET_FEED") ?? "https://api.nuget.org/v3-flatcontainer/";
using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

var rows = new List<Row>();

foreach (var (id, floor) in declarations.Select(d => (d.Id, d.Element.Attribute("Version")!.Value)))
{
    var published = await PublishedVersions(id);
    if (published is null)
    {
        rows.Add(new Row(id, floor, "-", 0, "NOT ON NUGET", ConsumersOf(id)));
        continue;
    }

    var at = published.FindIndex(v => string.Equals(v, floor, StringComparison.OrdinalIgnoreCase));
    if (at < 0)
    {
        rows.Add(new Row(id, floor, published[^1], 0, "NOT ON NUGET", ConsumersOf(id)));
        continue;
    }

    // Everything nuget.org sorts after the floor, plus anything it sorts before but that is
    // really a later prerelease of the same core version (the `beta-10` case above).
    var newer = published.Skip(at + 1).ToList();
    newer.AddRange(published.Take(at).Where(v => IsLaterPrereleaseOutOfOrder(floor, v)));

    var status = newer.Count == 0 ? "current" : $"behind by {newer.Count}";
    rows.Add(new Row(id, floor, newer.Count == 0 ? floor : newer[^1], newer.Count, status, ConsumersOf(id)));
}

var broken = rows.Where(r => r.Status == "NOT ON NUGET").ToArray();

var wPackage = Math.Max(7, rows.Max(r => r.Package.Length));
var wFloor = Math.Max(5, rows.Max(r => r.Floor.Length));
var wLatest = Math.Max(6, rows.Max(r => r.Latest.Length));
Console.WriteLine($"{"package".PadRight(wPackage)}  {"floor".PadRight(wFloor)}  {"latest".PadRight(wLatest)}  status");
Console.WriteLine($"{new string('-', wPackage)}  {new string('-', wFloor)}  {new string('-', wLatest)}  ------");
foreach (var r in rows)
    Console.WriteLine($"{r.Package.PadRight(wPackage)}  {r.Floor.PadRight(wFloor)}  {r.Latest.PadRight(wLatest)}  {r.Status}");

var behind = rows.Where(r => r.BehindBy > 0).ToArray();
if (behind.Length > 0)
{
    Console.WriteLine();
    Console.WriteLine("Behind the latest published version:");
    foreach (var r in behind)
    {
        var consumers = r.Consumers.Length > 0 ? string.Join(", ", r.Consumers) : "nothing in this repo";
        Console.WriteLine($"  {r.Package} {r.Floor} -> {r.Latest} ({r.BehindBy} newer), consumed by {consumers}");
    }
    Console.WriteLine();
    Console.WriteLine("This is not automatically a problem - a floor is meant to lag. Raise one only when");
    Console.WriteLine("the consuming code actually needs the newer API, in its own PR, and remember that");
    Console.WriteLine("doing so forces every downstream consumer onto the newer version too.");
}

if (broken.Length > 0)
{
    Console.WriteLine();
    Console.WriteLine("Floors naming a version that is NOT on nuget.org:");
    foreach (var r in broken)
        Console.WriteLine($"  {r.Package} {r.Floor}");
    Console.WriteLine();
    Console.WriteLine("Every restore in the repo resolves these, so this breaks the build everywhere -");
    Console.WriteLine("including the release that would have published the missing version. Either publish");
    Console.WriteLine("it or put the floor back to a version that exists.");
    return 1;
}

if (behind.Length == 0)
    Console.WriteLine("\nEvery floor is at the latest published version.");

return 0;

async Task<List<string>?> PublishedVersions(string id)
{
    var url = $"{feed}{id.ToLowerInvariant()}/index.json";
    using var response = await http.GetAsync(url);
    // A package that has never shipped at all has no index.
    if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
    response.EnsureSuccessStatusCode();

    using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    return [.. doc.RootElement.GetProperty("versions").EnumerateArray().Select(v => v.GetString()!)];
}

string? ProblemWith(XElement element, string id) =>
    element.Attribute("Include") is null ? "uses Update instead of Include"
    : element.AncestorsAndSelf().Any(e => e.Attribute("Condition") is not null) ? "is conditional"
    : element.Attribute("Version") is not { } version ? "has no Version attribute"
    : version.Value.Contains("$(") ? "takes its version from a property"
    : !owner.ContainsKey(id) ? "is not shipped by any product in eng/products.json"
    : null;

// True when `candidate` is a later prerelease of the same core version than `floor` despite
// sorting earlier - i.e. same core, same label prefix, larger trailing number. Covers the
// `9.0.0-beta-10` vs `9.0.0-beta-5` trap that this repo's `<prefix>-<n>` labels will hit at 10.
static bool IsLaterPrereleaseOutOfOrder(string floor, string candidate)
{
    var (fCore, fPre) = Split(floor);
    var (cCore, cPre) = Split(candidate);
    if (fPre is null || cPre is null || !string.Equals(fCore, cCore, StringComparison.OrdinalIgnoreCase))
        return false;

    var f = Regex.Match(fPre, @"^(?<prefix>.*?)(?<num>\d+)$");
    var c = Regex.Match(cPre, @"^(?<prefix>.*?)(?<num>\d+)$");
    return f.Success && c.Success
        && string.Equals(f.Groups["prefix"].Value, c.Groups["prefix"].Value, StringComparison.OrdinalIgnoreCase)
        && int.Parse(c.Groups["num"].Value) > int.Parse(f.Groups["num"].Value);

    static (string Core, string? Pre) Split(string version)
    {
        var dash = version.IndexOf('-');
        return dash < 0 ? (version, null) : (version[..dash], version[(dash + 1)..]);
    }
}

static string? FindRepoRoot()
{
    var dir = Directory.GetCurrentDirectory();
    // .git is a folder in a clone and a file in a linked worktree.
    while (dir is not null && !Path.Exists(Path.Combine(dir, ".git")))
        dir = Path.GetDirectoryName(dir);
    return dir;
}

record Row(string Package, string Floor, string Latest, int BehindBy, string Status, string[] Consumers);
