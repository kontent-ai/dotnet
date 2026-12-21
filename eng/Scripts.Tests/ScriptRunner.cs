using System.Collections.Concurrent;
using System.Diagnostics;

namespace Scripts.Tests;

internal sealed record ScriptResult(int ExitCode, string Output, string Error);

// Builds each script once, then runs it with --no-build as the release workflows do, so the
// output holds only what the script itself writes.
internal static class ScriptRunner
{
    public static readonly string RepoRoot = FindRepoRoot();

    private static readonly ConcurrentDictionary<string, Lazy<Task<ScriptResult>>> Builds = new();

    public static async Task<ScriptResult> RunAsync(string script, string workingDirectory, string[] args, string? nugetFeed = null)
    {
        var path = Path.Combine(RepoRoot, "eng", "scripts", $"{script}.cs");
        var build = await Builds.GetOrAdd(path, p => new(() => DotnetAsync(RepoRoot, ["build", p]))).Value;
        Assert.True(build.ExitCode == 0, $"building {script} failed:\n{build.Output}{build.Error}");

        // --file, or a project in the working directory is run instead of the script.
        return await DotnetAsync(workingDirectory, ["run", "--file", path, "--no-build", "--", .. args], nugetFeed);
    }

    // Without a fake feed, the scripts that read nuget.org get an address that refuses connections,
    // so no test depends on the live feed.
    private static async Task<ScriptResult> DotnetAsync(string workingDirectory, string[] args, string? nugetFeed = null)
    {
        var info = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        args.ToList().ForEach(info.ArgumentList.Add);
        info.Environment["DOTNET_NOLOGO"] = "1";
        info.Environment["KONTENT_NUGET_FEED"] = nugetFeed ?? "http://127.0.0.1:9/";

        using var process = Process.Start(info)!;
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();

        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }

        return new(process.ExitCode, await output, await error);
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "global.json")))
            dir = Path.GetDirectoryName(dir) ?? throw new InvalidOperationException("no global.json above the test assembly");
        return dir;
    }
}
