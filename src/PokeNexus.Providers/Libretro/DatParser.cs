using System.Text.RegularExpressions;

namespace PokeNexus.Providers.Libretro;

public sealed record DatEntry(
    string GameName,
    string RomName,
    long Size,
    string Crc,
    string Md5,
    string Sha1);

public static class DatParser
{
    private static readonly Regex GameNameRx = new(@"name\s+""([^""]+)""", RegexOptions.Compiled);
    private static readonly Regex RomRx = new(
        @"rom\s+\(\s+name\s+""([^""]+)""\s+size\s+(\d+)\s+crc\s+([0-9A-Fa-f]+)\s+md5\s+([0-9A-Fa-f]+)\s+sha1\s+([0-9A-Fa-f]+)",
        RegexOptions.Compiled);

    public static List<DatEntry> Parse(string datPath)
    {
        var entries = new List<DatEntry>();
        var inGame = false;
        string gameName = "";

        foreach (var rawLine in File.ReadLines(datPath))
        {
            var line = rawLine.Trim();

            if (!inGame)
            {
                if (!line.StartsWith("game (", StringComparison.Ordinal)) continue;
                inGame = true;
                gameName = GameNameRx.Match(line).Groups[1].Value;
                continue;
            }

            if (line == ")")
            {
                inGame = false;
                continue;
            }

            var m = RomRx.Match(line);
            if (m.Success)
            {
                entries.Add(new DatEntry(
                    gameName,
                    m.Groups[1].Value,
                    long.Parse(m.Groups[2].Value),
                    m.Groups[3].Value.ToLowerInvariant(),
                    m.Groups[4].Value.ToLowerInvariant(),
                    m.Groups[5].Value.ToLowerInvariant()));
                continue;
            }

            var nameMatch = GameNameRx.Match(line);
            if (nameMatch.Success) gameName = nameMatch.Groups[1].Value;
        }

        return entries;
    }
}