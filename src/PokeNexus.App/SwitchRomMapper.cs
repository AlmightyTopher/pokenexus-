using System.Text.RegularExpressions;
using PokeNexus.Core;

namespace PokeNexus.App;

public static class SwitchRomMapper
{
    private static readonly (string TitleId, GameId Id)[] TitleIds =
    [
        ("0100ABF008968000", GameId.Create("pokemon-sword")),
        ("01008DB008C2C000", GameId.Create("pokemon-shield")),
        ("010003F003A34000", GameId.Create("pokemon-lets-go-pikachu")),
        ("0100187003A36000", GameId.Create("pokemon-lets-go-eevee")),
        ("0100000011D90000", GameId.Create("pokemon-brilliant-diamond")),
        ("010018E011D92000", GameId.Create("pokemon-shining-pearl")),
        ("01001F5010DFA000", GameId.Create("pokemon-legends-arceus")),
        ("0100A3D008C5C000", GameId.Create("pokemon-scarlet")),
        ("01008F6008C5E000", GameId.Create("pokemon-violet")),
    ];

    private static readonly (string Token, GameId Id)[] NameTokens =
    [
        ("Z-A", GameId.Create("pokemon-legends-z-a")),
        ("ZA", GameId.Create("pokemon-legends-z-a")),
        ("PIKACHU", GameId.Create("pokemon-lets-go-pikachu")),
        ("EEVEE", GameId.Create("pokemon-lets-go-eevee")),
        ("LEGENDS", GameId.Create("pokemon-legends-arceus")),
        ("ARCEUS", GameId.Create("pokemon-legends-arceus")),
        ("SCARLET", GameId.Create("pokemon-scarlet")),
        ("VIOLET", GameId.Create("pokemon-violet")),
        ("SWORD", GameId.Create("pokemon-sword")),
        ("SHIELD", GameId.Create("pokemon-shield")),
        ("BRILLIANT", GameId.Create("pokemon-brilliant-diamond")),
        ("SHINING", GameId.Create("pokemon-shining-pearl")),
    ];

    private static readonly Regex TitleIdRx = new(@"\[([0-9A-Fa-f]{16})\]", RegexOptions.Compiled);

    public static GameId? Match(string fileName)
    {
        var m = TitleIdRx.Match(fileName);
        if (m.Success)
        {
            var tid = m.Groups[1].Value.ToUpperInvariant();
            foreach (var (id, gameId) in TitleIds)
                if (tid == id) return gameId;
            // A title ID that isn't a base game is an update/DLC — skip it.
            return null;
        }

        var upper = fileName.ToUpperInvariant();
        if (upper.Contains("UPD", StringComparison.Ordinal)) return null;
        foreach (var (token, gameId) in NameTokens)
            if (upper.Contains(token, StringComparison.Ordinal)) return gameId;

        return null;
    }

    // Maps an update NSP/XCI back to its base game (never returns the update as
    // a playable title). Title-ID updates end in "800"; name-based ones carry UPD.
    public static GameId? MatchUpdate(string fileName)
    {
        var m = TitleIdRx.Match(fileName);
        if (m.Success)
        {
            var tid = m.Groups[1].Value.ToUpperInvariant();
            if (!tid.EndsWith("800", StringComparison.Ordinal)) return null;
            var baseTid = tid[..^3] + "000";
            foreach (var (id, gameId) in TitleIds)
                if (id == baseTid) return gameId;
            return null;
        }

        var upper = fileName.ToUpperInvariant();
        if (!upper.Contains("UPD", StringComparison.Ordinal)) return null;
        foreach (var (token, gameId) in NameTokens)
            if (upper.Contains(token, StringComparison.Ordinal)) return gameId;
        return null;
    }
}
