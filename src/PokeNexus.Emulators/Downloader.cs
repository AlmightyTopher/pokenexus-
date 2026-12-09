using System.Net.Http;

namespace PokeNexus.Emulators;

// Shared download with basic retry (3 attempts, 1s/2s backoff). Transient HTTP
// failures on a ~20-40 MB emulator archive should not require a manual retry.
public static class Downloader
{
    public static async Task DownloadAsync(string url, string path, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                using var client = new HttpClient();
                client.DefaultRequestHeaders.UserAgent.ParseAdd("pokenexus-dev");
                ct.ThrowIfCancellationRequested();
                await using var stream = await client.GetStreamAsync(url, ct);
                await using var file = File.Create(path);
                await stream.CopyToAsync(file, ct);
                return;
            }
            catch (Exception) when (attempt < 3 && !ct.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromSeconds(attempt), ct);
            }
        }
    }
}
