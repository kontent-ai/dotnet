// Reports, per product, whether the version declared in eng/Versions.props is on nuget.org.
//
//   dotnet run eng/scripts/release-status.cs [-- --order [--include-published] [<product>...]]
//
// Prepared-but-unpublished is a legitimate but invisible state, so the reporting modes exit 0
// unless they cannot do the job. --order is the exception: it fails when a product that has shipped
// has no version. One that never shipped has none until Prepare release gives it its first, and
// --order leaves it out.
//
// Naming products limits the run to them, and each must then have a version. A maintenance branch
// needs this: it can list a product that got its first version after the branch's commit.
//
// --order emits the rows the Publish workflow works through, alphabetical, tab-separated:
//   <product>\t<version>\t<tag>\t<release title>\t<NuGet status>\t<"prerelease"|"">
// --include-published lets the workflow also find unfinished GitHub releases.
//
// KONTENT_NUGET_FEED replaces nuget.org's flat container URL. The script tests point it at a local feed.

using System.Text.Json;
using System.Text.RegularExpressions;

var asOrder = args.Contains("--order");
var includePublished = args.Contains("--include-published");
var named = args.Where(a => !a.StartsWith("--", StringComparison.Ordinal)).ToArray();

var repoRoot = FindRepoRoot();
if (repoRoot is null) { Console.Error.WriteLine("release-status: not inside a git repository"); return 1; }

var products = JsonDocument.Parse(File.ReadAllText(Path.Combine(repoRoot, "eng", "products.json")));
var versionsXml = File.ReadAllText(Path.Combine(repoRoot, "eng", "Versions.props"));

if (named.FirstOrDefault(n => !products.RootElement.TryGetProperty(n, out _)) is { } unknown)
{
    Console.Error.WriteLine($"release-status: unknown product '{unknown}'");
    return 1;
}

var feed = Environment.GetEnvironmentVariable("KONTENT_NUGET_FEED") ?? "https://api.nuget.org/v3-flatcontainer/";
using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

var rows = new List<Row>();

foreach (var product in products.RootElement.EnumerateObject().Where(p => named.Length == 0 || named.Contains(p.Name)))
{
    var versionProperty = product.Value.GetProperty("versionProperty").GetString()!;
    var declared = Regex.Match(versionsXml, $@"<{versionProperty}>([^<]*)</{versionProperty}>").Groups[1].Value;
    var packages = product.Value.GetProperty("expectedPackages")
        .EnumerateArray().Select(p => p.GetString()!).ToArray();

    var shipped = new Dictionary<string, string[]>();
    foreach (var id in packages) shipped[id] = await PublishedVersions(id);

    if (declared.Length == 0)
    {
        var everShipped = shipped.Values.Any(versions => versions.Length > 0);
        rows.Add(new Row(product.Name, "?", everShipped ? "NO VERSION PROPERTY" : "NOT YET RELEASED", []));
        continue;
    }

    var unpublished = packages.Where(id => !shipped[id].Contains(declared, StringComparer.OrdinalIgnoreCase)).ToArray();

    // Partial is worth calling out separately: it usually means a publish run died part-way,
    // which is a different problem from "prepared but never released".
    var state = unpublished.Length switch
    {
        0 => "published",
        var n when n == packages.Length => "PREPARED, NOT PUBLISHED",
        _ => "PARTIALLY PUBLISHED",
    };
    rows.Add(new Row(product.Name, declared, state, unpublished));
}

if (asOrder)
{
    var undeclared = rows.Where(r => r.Status == "NO VERSION PROPERTY" || (named.Length > 0 && r.Status == "NOT YET RELEASED"))
        .Select(r => r.Product).ToArray();
    if (undeclared.Length > 0)
    {
        Console.Error.WriteLine($"release-status: a product has no declared version: {string.Join(", ", undeclared)}");
        return 1;
    }
    // Alphabetical, so the same repository state always produces the same batch. Every product
    // builds against its siblings' published floors, so none has to ship before another.
    var ordered = rows.Where(r => r.Status != "NOT YET RELEASED" && (includePublished || r.Status != "published"))
        .OrderBy(r => r.Product, StringComparer.Ordinal);

    foreach (var r in ordered)
    {
        var title = $"{products.RootElement.GetProperty(r.Product).GetProperty("expectedPackages")[0].GetString()} {r.Version}";
        var prerelease = r.Version.Contains('-') ? "prerelease" : "";
        Console.WriteLine($"{r.Product}\t{r.Version}\t{r.Product}-v{r.Version}\t{title}\t{r.Status}\t{prerelease}");
    }

    return 0;
}

var wProduct = Math.Max(7, rows.Max(r => r.Product.Length));
var wVersion = Math.Max(7, rows.Max(r => r.Version.Length));
Console.WriteLine($"{"product".PadRight(wProduct)}  {"version".PadRight(wVersion)}  status");
Console.WriteLine($"{new string('-', wProduct)}  {new string('-', wVersion)}  ------");
foreach (var r in rows)
{
    Console.WriteLine($"{r.Product.PadRight(wProduct)}  {r.Version.PadRight(wVersion)}  {r.Status}");
    foreach (var id in r.UnpublishedPackages.Where(_ => r.Status == "PARTIALLY PUBLISHED"))
        Console.WriteLine($"{new string(' ', wProduct + wVersion + 4)}missing: {id}");
}

var pending = rows.Where(r => r.Status is not ("published" or "NOT YET RELEASED")).ToArray();
if (pending.Length > 0)
{
    Console.WriteLine();
    Console.WriteLine("Prepared but not on NuGet:");
    foreach (var r in pending)
        Console.WriteLine($"  {r.Product} {r.Version} - publish it with the Publish workflow, " +
                          "or revert the bump in eng/Versions.props and fold the changelog entry back under '## Unreleased'.");
}

return 0;

async Task<string[]> PublishedVersions(string id)
{
    var url = $"{feed}{id.ToLowerInvariant()}/index.json";
    using var response = await http.GetAsync(url);
    // A package that has never shipped at all has no index.
    if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return [];
    response.EnsureSuccessStatusCode();

    using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    return [.. doc.RootElement.GetProperty("versions").EnumerateArray().Select(v => v.GetString()!)];
}

static string? FindRepoRoot()
{
    var dir = Directory.GetCurrentDirectory();
    // .git is a folder in a clone and a file in a linked worktree.
    while (dir is not null && !Path.Exists(Path.Combine(dir, ".git")))
        dir = Path.GetDirectoryName(dir);
    return dir;
}

record Row(string Product, string Version, string Status, IReadOnlyList<string> UnpublishedPackages);
