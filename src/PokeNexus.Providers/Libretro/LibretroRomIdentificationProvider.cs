using System.Security.Cryptography;
using PokeNexus.Core;

namespace PokeNexus.Providers.Libretro;

public static class FileHash
{
    public static string Sha1OfFile(string path)
    {
        using var fs = File.OpenRead(path);
        return Convert.ToHexStringLower(SHA1.HashData(fs));
    }
}

public sealed class LibretroRomIdentificationProvider : IRomIdentificationProvider
{
    private static readonly (string Key, GameId Id)[] NameKeys =
    [
        ("ULTRA SUN", GameId.Create("pokemon-ultra-sun")),
        ("ULTRA MOON", GameId.Create("pokemon-ultra-moon")),
        ("OMEGA RUBY", GameId.Create("pokemon-omega-ruby")),
        ("ALPHA SAPPHIRE", GameId.Create("pokemon-alpha-sapphire")),
        ("HEARTGOLD", GameId.Create("pokemon-heart-gold")),
        ("SOULSILVER", GameId.Create("pokemon-soul-silver")),
        ("BLACK 2", GameId.Create("pokemon-black-2")),
        ("WHITE 2", GameId.Create("pokemon-white-2")),
        ("BLACK VERSION 2", GameId.Create("pokemon-black-2")),
        ("WHITE VERSION 2", GameId.Create("pokemon-white-2")),
        ("EMERALD", GameId.Create("pokemon-emerald")),
        ("FIRERED", GameId.Create("pokemon-fire-red")),
        ("LEAFGREEN", GameId.Create("pokemon-leaf-green")),
        ("RUBY", GameId.Create("pokemon-ruby")),
        ("SAPPHIRE", GameId.Create("pokemon-sapphire")),
        ("GOLD", GameId.Create("pokemon-gold")),
        ("SILVER", GameId.Create("pokemon-silver")),
        ("CRYSTAL", GameId.Create("pokemon-crystal")),
        ("RED", GameId.Create("pokemon-red")),
        ("BLUE", GameId.Create("pokemon-blue")),
        ("YELLOW", GameId.Create("pokemon-yellow")),
        ("DIAMOND", GameId.Create("pokemon-diamond")),
        ("PEARL", GameId.Create("pokemon-pearl")),
        ("PLATINUM", GameId.Create("pokemon-platinum")),
        ("BLACK", GameId.Create("pokemon-black")),
        ("WHITE", GameId.Create("pokemon-white")),
        ("X", GameId.Create("pokemon-x")),
        ("Y", GameId.Create("pokemon-y")),
        ("SUN", GameId.Create("pokemon-sun")),
        ("MOON", GameId.Create("pokemon-moon")),
    ];

    private readonly Dictionary<string, GameId> _bySha1 = new(StringComparer.Ordinal);

    public LibretroRomIdentificationProvider(IEnumerable<DatEntry> entries)
    {
        foreach (var e in entries)
        {
            if (e.Sha1.Length == 0) continue;
            var id = Map(e.GameName);
            if (id is not null) _bySha1[e.Sha1] = id.Value;
        }
    }

    public int IndexedCount => _bySha1.Count;

    public GameId? IdentifyBySha1(string sha1)
        => _bySha1.TryGetValue(sha1.ToLowerInvariant(), out var id) ? id : null;

    public Task<IReadOnlyList<GameId>> IdentifyAsync(string romPath, string sha1, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var hash = sha1.Length > 0 ? sha1.ToLowerInvariant() : FileHash.Sha1OfFile(romPath);
        var id = IdentifyBySha1(hash);
        return Task.FromResult<IReadOnlyList<GameId>>(id is null ? [] : [id.Value]);
    }

    private static readonly string[] SpinOffMarkers =
        ["MYSTERY", "PINBALL", "BOX", "CAMPAIGN", "MANAPHY", "RANGER", "TROZEI"];

    public static GameId? Map(string gameName)
    {
        var tokens = gameName.ToUpperInvariant()
            .Replace(" - ", " ")
            .Split([' ', '(', ')', ',', '.'], StringSplitOptions.RemoveEmptyEntries);

        if (!tokens.Contains("POKEMON") && !tokens.Contains("POCKET")) return null;
        if (SpinOffMarkers.Any(tokens.Contains)) return null;

        foreach (var (key, id) in NameKeys)
        {
            if (ContainsConsecutive(tokens, key.Split(' '))) return id;
        }
        return null;
    }

    private static bool ContainsConsecutive(string[] tokens, string[] keyTokens)
    {
        if (keyTokens.Length > tokens.Length) return false;
        for (var i = 0; i <= tokens.Length - keyTokens.Length; i++)
        {
            var match = true;
            for (var j = 0; j < keyTokens.Length; j++)
            {
                if (tokens[i + j] != keyTokens[j]) { match = false; break; }
            }
            if (match) return true;
        }
        return false;
    }
}