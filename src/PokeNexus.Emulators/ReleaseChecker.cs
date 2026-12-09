using System.Net.Http;
using System.Text.Json;

namespace PokeNexus.Emulators;

// Queries the GitHub "latest release" tag for an emulator repo. Best-effort:
// any failure (offline, rate-limit, missing release) returns null, so update
// checking can never take down the launcher.
public static class ReleaseChecker
{
    public static async Task<string?> LatestVersionAsync(string repo, CancellationToken ct)
    {
        try
        {
            using var client = new HttpClient();
            client.DefaultRequestHeaders.UserAgent.ParseAdd("pokenexus-dev");
            var json = await client.GetStringAsync($"https://api.github.com/repos/{repo}/releases/latest", ct);
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.GetProperty("tag_name").GetString();
        }
        catch
        {
            return null;
        }
    }
}
