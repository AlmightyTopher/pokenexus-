using System.IO;

namespace PokeNexus.App;

// Structured file logger with size-based rotation (1 MB -> .1). Logging must
// never throw: a broken log is not a reason to crash the launcher.
public static class Logger
{
    private static readonly object Gate = new();
    private static readonly string LogPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PokeNexus", "logs", "pokenexus.log");

    private const long MaxBytes = 1_000_000;

    public static void Info(string context, string message) => Write("INFO", context, message, null);
    public static void Warn(string context, string message) => Write("WARN", context, message, null);
    public static void Error(string context, string message, Exception? ex = null) => Write("ERROR", context, message, ex);

    private static void Write(string severity, string context, string message, Exception? ex)
    {
        try
        {
            lock (Gate)
            {
                var dir = Path.GetDirectoryName(LogPath)!;
                Directory.CreateDirectory(dir);
                RotateIfNeeded();
                var line = $"{DateTime.UtcNow:O} [{severity}] [{context}] {message}";
                if (ex is not null) line += Environment.NewLine + ex;
                File.AppendAllText(LogPath, line + Environment.NewLine);
            }
        }
        catch
        {
        }
    }

    private static void RotateIfNeeded()
    {
        if (!File.Exists(LogPath)) return;
        if (new FileInfo(LogPath).Length < MaxBytes) return;
        File.Copy(LogPath, LogPath + ".1", overwrite: true);
        File.WriteAllText(LogPath, "");
    }
}
