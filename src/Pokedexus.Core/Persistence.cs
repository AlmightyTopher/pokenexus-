using System.Text.Json;
using System.Text.Json.Serialization;

namespace Pokedexus.Core;

public sealed class PersistedDocument<T> where T : new()
{
    public int SchemaVersion { get; set; }

    public T Data { get; set; } = new();

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? UnknownFields { get; set; }
}

public sealed record LoadResult<T>(T Data, Dictionary<string, JsonElement>? UnknownFields) where T : new();

public sealed class JsonStore<T> where T : new()
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        PropertyNameCaseInsensitive = true,
    };

    private readonly int _currentSchemaVersion;
    private readonly Func<T, int, T> _migrate;
    private readonly Func<T, string?>? _validate;

    public JsonStore(int currentSchemaVersion, Func<T, int, T>? migrate = null, Func<T, string?>? validate = null)
    {
        _currentSchemaVersion = currentSchemaVersion;
        _migrate = migrate ?? ((data, _) => data);
        _validate = validate;
    }

    public LoadResult<T> Load(string path)
    {
        if (!File.Exists(path)) return new LoadResult<T>(new T(), null);

        var doc = JsonSerializer.Deserialize<PersistedDocument<T>>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException($"{path}: empty or malformed document.");

        if (doc.SchemaVersion > _currentSchemaVersion)
            throw new InvalidDataException($"{path}: schema version {doc.SchemaVersion} is newer than supported {_currentSchemaVersion}. Refusing to load (downgrade).");

        if (doc.SchemaVersion < _currentSchemaVersion)
        {
            File.Copy(path, $"{path}.bak-{DateTime.UtcNow:yyyyMMddHHmmss}", overwrite: true);
            doc.Data = _migrate(doc.Data, doc.SchemaVersion);
            doc.SchemaVersion = _currentSchemaVersion;
            Save(path, doc.Data, doc.UnknownFields);
        }

        var error = _validate?.Invoke(doc.Data);
        if (error is not null)
            throw new InvalidDataException($"{path}: validation failed: {error}");

        return new LoadResult<T>(doc.Data, doc.UnknownFields);
    }

    public void Save(string path, T data, Dictionary<string, JsonElement>? unknownFields = null)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(new PersistedDocument<T> { SchemaVersion = _currentSchemaVersion, Data = data, UnknownFields = unknownFields }, JsonOptions));
        File.Move(temp, path, overwrite: true);
    }
}