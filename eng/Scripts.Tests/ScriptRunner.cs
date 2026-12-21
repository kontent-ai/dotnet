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

    public static async Task<ScriptResult> RunAsync(string script, string workingDirectory, string[] args)
    {
        var path = Path.Combine(RepoRoot, "eng", "scripts", $"{script}.cs");
        var build = await Builds.GetOrAdd(path, p => new(() => DotnetAsync(RepoRoot, ["build", p]))).Value;
        Assert.True(build.ExitCode == 0, $"building {script} failed:\n{build.Output}{build.Error}");

        return await DotnetAsync(workingDirectory, ["run", path, "--no-build", "--", .. args]);
    }

    private static async Task<ScriptResult> DotnetAsync(string workingDirectory, string[] args)
    {
        var info = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        args.ToList().ForEach(info.ArgumentList.Add);
        info.Environment["DOTNET_NOLOGO"] = "1";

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
