using System.Text.Json;
using System.Text.Json.Serialization;

namespace PokeNexus.Core;

public enum GamePlatform
{
    GameBoy,
    GameBoyColor,
    GameBoyAdvance,
    NintendoDS,
    Nintendo3DS,
    Switch,
}

[JsonConverter(typeof(GameIdJsonConverter))]
public readonly record struct GameId(string Value)
{
    public static GameId Create(string value)
    {
        if (!TryCreate(value, out var id))
            throw new ArgumentException($"Invalid game id '{value}': must be lowercase kebab-case (e.g. 'pokemon-emerald').", nameof(value));
        return id;
    }

    public static bool TryCreate(string value, out GameId id)
    {
        id = default;
        if (string.IsNullOrEmpty(value)) return false;
        if (!char.IsAsciiLetterLower(value[0]) && !char.IsAsciiDigit(value[0])) return false;
        foreach (var c in value)
        {
            if (!char.IsAsciiLetterLower(c) && !char.IsAsciiDigit(c) && c != '-') return false;
        }
        if (value[^1] == '-' || value.Contains("--", StringComparison.Ordinal)) return false;
        id = new GameId(value);
        return true;
    }

    public override string ToString() => Value;
}

public sealed class GameIdJsonConverter : JsonConverter<GameId>
{
    public override GameId Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => GameId.Create(reader.GetString()!);

    public override void Write(Utf8JsonWriter writer, GameId value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.Value);
}