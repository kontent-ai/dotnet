using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace Scripts.Tests;

// Serves NuGet's flat container index, GET /<id>/index.json, on loopback for the scripts that read
// nuget.org. A package it does not list answers 404, as nuget.org does for one that never shipped,
// and one named as failing answers 503.
// A raw socket rather than HttpListener, which needs a URL reservation on Windows without admin rights.
internal sealed class FakeNuGetFeed : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly Dictionary<string, string[]> _versions;
    private readonly HashSet<string> _failing;

    public FakeNuGetFeed(IReadOnlyDictionary<string, string[]> versions, params string[] failing)
    {
        _failing = failing.ToHashSet(StringComparer.OrdinalIgnoreCase);
        _versions = versions.ToDictionary(p => p.Key.ToLowerInvariant(), p => p.Value);
        _listener.Start();
        _ = ServeAsync();
    }

    public string Url => $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/";

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        _stop.Dispose();
    }

    private async Task ServeAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            try
            {
                using var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                await RespondAsync(client.GetStream());
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }
        }
    }

    private async Task RespondAsync(NetworkStream stream)
    {
        using var reader = new StreamReader(stream, leaveOpen: true);
        var requestLine = await reader.ReadLineAsync() ?? "";
        while (!string.IsNullOrEmpty(await reader.ReadLineAsync()))
        {
            // Headers: nothing here depends on them.
        }

        var id = requestLine.Split(' ') is [_, var path, ..] && path.Trim('/').Split('/') is [var package, "index.json"]
            ? package
            : null;
        var (status, body) = id switch
        {
            not null when _failing.Contains(id) => ("503 Service Unavailable", ""),
            not null when _versions.TryGetValue(id, out var versions) => ("200 OK", JsonSerializer.Serialize(new { versions })),
            _ => ("404 Not Found", ""),
        };

        var content = Encoding.UTF8.GetBytes(body);
        var head = $"HTTP/1.1 {status}\r\nContent-Type: application/json\r\nContent-Length: {content.Length}\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(head), _stop.Token);
        await stream.WriteAsync(content, _stop.Token);
    }
}
