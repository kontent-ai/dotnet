// Checks a folder of packed files against a product's entry in eng/products.json: one package and
// one symbol package per expected package ID, at the given version, and no other package files.
// Identity comes from each file's .nuspec, not its name. Prints the checked files, one per line -
// Publish pushes and attaches exactly that list.
//
//   dotnet run eng/scripts/check-packages.cs -- delivery 20.1.0 artifacts/publish/delivery

using System.IO.Compression;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;

if (args.Length != 3)
{
    Console.Error.WriteLine("usage: check-packages <product> <version> <folder>");
    return 1;
}

var (product, version, folder) = (args[0], args[1], args[2]);
var repoRoot = FindRepoRoot();
if (repoRoot is null) return Fail("not inside a git repository");
if (!Directory.Exists(folder)) return Fail($"folder '{folder}' does not exist");

using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(repoRoot, "eng", "products.json")));
if (!manifest.RootElement.TryGetProperty(product, out var entry))
    return Fail($"unknown product '{product}'");

string[] kinds = [".nupkg", ".snupkg"];
var expectedIds = entry.GetProperty("expectedPackages").EnumerateArray().Select(id => id.GetString()!).ToList();

var files = Directory.EnumerateFiles(folder)
    .Where(path => kinds.Contains(Path.GetExtension(path)))
    .Order(StringComparer.Ordinal)
    .Select(path => new PackedFile(path, ReadIdentity(path)))
    .ToList();

var slots = expectedIds
    .SelectMany(id => kinds.Select(kind => (Name: $"{id}.{version}{kind}", Files: files.Where(f => f.Is(id, version, kind)).ToList())))
    .ToList();

var problems = files.Where(f => f.Identity is null)
    .Select(f => $"{Path.GetFileName(f.Path)} is not a readable package")
    .Concat(files.Where(f => f.Identity is not null && !expectedIds.Any(id => f.Is(id, version, Path.GetExtension(f.Path))))
        .Select(f => $"Unexpected package: {Path.GetFileName(f.Path)} is {f.Identity!.Value.Id} {f.Identity.Value.Version}"))
    .Concat(slots.Where(s => s.Files.Count == 0).Select(s => $"Missing expected package: {s.Name}"))
    .Concat(slots.Where(s => s.Files.Count > 1)
        .Select(s => $"{s.Name} is packed more than once: {string.Join(", ", s.Files.Select(f => Path.GetFileName(f.Path)))}"))
    .ToList();

if (problems.Count > 0)
{
    problems.ForEach(Console.Error.WriteLine);
    return 1;
}

files.ForEach(f => Console.WriteLine(f.Path));
return 0;

static (string Id, string Version)? ReadIdentity(string path)
{
    try
    {
        using var zip = ZipFile.OpenRead(path);
        var nuspec = zip.Entries.SingleOrDefault(e => e.FullName == e.Name && e.Name.EndsWith(".nuspec", StringComparison.OrdinalIgnoreCase));
        if (nuspec is null) return null;

        using var stream = nuspec.Open();
        var metadata = XDocument.Load(stream).Root?.Elements().FirstOrDefault(e => e.Name.LocalName == "metadata");
        var id = metadata?.Elements().FirstOrDefault(e => e.Name.LocalName == "id")?.Value;
        var packageVersion = metadata?.Elements().FirstOrDefault(e => e.Name.LocalName == "version")?.Value;
        return id is null || packageVersion is null ? null : (id, packageVersion);
    }
    catch (Exception e) when (e is InvalidDataException or XmlException)
    {
        return null;
    }
}

static int Fail(string message)
{
    Console.Error.WriteLine($"check-packages: {message}");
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

// NuGet IDs and versions compare case-insensitively.
internal sealed record PackedFile(string Path, (string Id, string Version)? Identity)
{
    public bool Is(string id, string version, string kind) =>
        Identity is { } identity
        && string.Equals(identity.Id, id, StringComparison.OrdinalIgnoreCase)
        && string.Equals(identity.Version, version, StringComparison.OrdinalIgnoreCase)
        && System.IO.Path.GetExtension(Path) == kind;
}
