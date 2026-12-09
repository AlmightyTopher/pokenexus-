using System.Text.RegularExpressions;
using PokeNexus.Core;

namespace PokeNexus.App;

public static class ThreeDsTitleIdMap
{
    // 3DS title IDs are region-specific; these are the USA application (base-game)
    // IDs for the mainline Pokémon titles. Updates (0004000E...), DLC (0004008C...),
    // and demos are deliberately NOT listed — they aren't the playable base game.
    private static readonly (string TitleId, GameId Id)[] BaseGames =
    [
        ("0004000000055D00", GameId.Create("pokemon-x")),
        ("0004000000055E00", GameId.Create("pokemon-y")),
        ("000400000011C400", GameId.Create("pokemon-omega-ruby")),
        ("000400000011C500", GameId.Create("pokemon-alpha-sapphire")),
        ("0004000000164800", GameId.Create("pokemon-sun")),
        ("0004000000175E00", GameId.Create("pokemon-moon")),
        ("00040000001B5000", GameId.Create("pokemon-ultra-sun")),
        ("00040000001B5100", GameId.Create("pokemon-ultra-moon")),
    ];

    private static readonly Regex TitleIdRx = new(@"([0-9A-Fa-f]{16})", RegexOptions.Compiled);

    public static bool HasTitleId(string fileName) => TitleIdRx.IsMatch(fileName);

    public static GameId? BaseGame(string fileName)
    {
        var m = TitleIdRx.Match(fileName);
        if (!m.Success) return null;
        var tid = m.Groups[1].Value.ToUpperInvariant();
        foreach (var (id, gameId) in BaseGames)
            if (tid == id) return gameId;
        return null;
    }
}
