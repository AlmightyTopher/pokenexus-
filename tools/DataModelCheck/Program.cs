using PokeNexus.Core;

var failures = new List<string>();
void Check(bool cond, string name)
{
    Console.WriteLine($"{(cond ? "PASS" : "FAIL")}  {name}");
    if (!cond) failures.Add(name);
}

var dir = Path.Combine(Path.GetTempPath(), "pkx-datamodel-check");
if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
Directory.CreateDirectory(dir);

Check(!GameId.TryCreate("Pokemon Emerald", out _), "GameId rejects mixed case + space");
Check(!GameId.TryCreate("pokemon--emerald", out _), "GameId rejects double dash");
Check(!GameId.TryCreate("pokemon-emerald-", out _), "GameId rejects trailing dash");
Check(GameId.TryCreate("pokemon-emerald", out var emerald) && emerald.Value == "pokemon-emerald", "GameId accepts canonical kebab id");
Check(GameId.Create("ruby-sapphire").Value == "ruby-sapphire", "GameId.Create round trip");
var threw = false;
try { GameId.Create("Bad Id"); } catch (ArgumentException) { threw = true; }
Check(threw, "GameId.Create throws on invalid");

var catalog = new GameCatalog
{
    Games =
    [
        new(emerald, "Pokémon Emerald", GamePlatform.GameBoyAdvance),
        new(GameId.Create("pokemon-fire-red"), "Pokémon FireRed", GamePlatform.GameBoyAdvance),
        new(GameId.Create("pokemon-crystal"), "Pokémon Crystal", GamePlatform.GameBoyColor),
    ],
};
var catPath = Path.Combine(dir, "catalog.json");
var catStore = new JsonStore<GameCatalog>(GameCatalog.CurrentSchemaVersion);
catStore.Save(catPath, catalog);
var catRoundTrip = catStore.Load(catPath);
Check(catRoundTrip.Data.Games.Count == 3 && catRoundTrip.Data.Games[0].Id == emerald && catRoundTrip.Data.Games[0].Platform == GamePlatform.GameBoyAdvance, "Catalog save/load round trip");

var raw = File.ReadAllText(catPath);
Check(raw.Contains("GameBoyAdvance"), "Platform enum serialized as stable string");
Check(raw.Contains("SchemaVersion"), "Schema version persisted");

File.WriteAllText(catPath, raw.Replace("\"SchemaVersion\": 1,", "\"SchemaVersion\": 1,\n  \"futureTopLevelField\": \"preserved\","));
var withUnknown = catStore.Load(catPath);
catStore.Save(catPath, withUnknown.Data, withUnknown.UnknownFields);
Check(File.ReadAllText(catPath).Contains("futureTopLevelField"), "Unknown top-level field survives save/load");

var migPath = Path.Combine(dir, "migrate.json");
File.WriteAllText(migPath, "{\"SchemaVersion\": 0, \"Data\": {\"Games\": [{\"Id\": \"pokemon-emerald\", \"DisplayName\": \"Pokémon Emerald\", \"Platform\": \"GameBoyAdvance\"}]}}");
var migrated = new JsonStore<GameCatalog>(GameCatalog.CurrentSchemaVersion).Load(migPath);
var backup = Directory.GetFiles(dir, "migrate.json.bak-*");
Check(migrated.Data.Games.Count == 1 && File.ReadAllText(migPath).Contains("\"SchemaVersion\": 1"), "v0 → v1 migration promoted schema");
Check(backup.Length == 1, "Migration created byte backup of original");

var futurePath = Path.Combine(dir, "future.json");
File.WriteAllText(futurePath, "{\"SchemaVersion\": 99, \"Data\": {}}");
var refused = false;
try { new JsonStore<GameCatalog>(GameCatalog.CurrentSchemaVersion).Load(futurePath); }
catch (InvalidDataException) { refused = true; }
Check(refused, "Future schema version refused (no silent downgrade)");

var statePath = Path.Combine(dir, "state.json");
var state = new AppState
{
    Settings = new("http://127.0.0.1:8190", "0.1.1"),
    Library = [new RomAssociation(emerald, @"D:\ROMS\Emerald.gba", "abc123", "libretro-rdb", DateTimeOffset.UtcNow)],
};
var stateStore = new JsonStore<AppState>(AppState.CurrentSchemaVersion, validate: s => s.Settings.FeedUrl == "" ? "feed url missing" : null);
stateStore.Save(statePath, state);
var stateBack = stateStore.Load(statePath);
Check(stateBack.Data.Library.Count == 1 && stateBack.Data.Library[0].GameId == emerald && stateBack.Data.Library[0].IdentifiedBy == "libretro-rdb", "AppState (settings + ROM association) round trip");

var stateBad = Path.Combine(dir, "state-bad.json");
stateStore.Save(stateBad, new AppState());
var rejected = false;
try { stateStore.Load(stateBad); }
catch (InvalidDataException) { rejected = true; }
Check(rejected, "Load-time validation rejects invalid state");

var registry = new EmulatorRegistry
{
    Emulators =
    [
        new(GamePlatform.GameBoyAdvance, "com.pokenexus.emulator.mgba", "0.10.4", "\"{exe}\" \"{rom}\"", DependencyStatus.Working),
        new(GamePlatform.NintendoDS, "com.pokenexus.emulator.melonds", "0.9.5", "\"{exe}\" \"{rom}\"", DependencyStatus.Unverified),
    ],
};
var regPath = Path.Combine(dir, "registry.json");
var regStore = new JsonStore<EmulatorRegistry>(1);
regStore.Save(regPath, registry);
var regBack = regStore.Load(regPath);
Check(regBack.Data.For(GamePlatform.GameBoyAdvance)!.PackageId == "com.pokenexus.emulator.mgba" && regBack.Data.For(GamePlatform.GameBoyAdvance)!.Status == DependencyStatus.Working, "Emulator registry lookup + status enum round trip");
Check(regBack.Data.For(GamePlatform.Nintendo3DS) is null, "Registry lookup misses absent platform");

var regRaw = File.ReadAllText(regPath);
Check(regRaw.Contains("\"Working\"") && regRaw.Contains("\"Unverified\""), "Dependency statuses serialized as stable strings");

// Duplicate-launch protection: only one request may enter while busy, and a
// release must allow the next one. The concurrent case models key-repeat,
// held gamepad A, or rapid clicks arriving on top of each other.
var gate = new LaunchGate();
Check(gate.TryEnter(), "LaunchGate: first launch request enters");
Check(!gate.TryEnter(), "LaunchGate: duplicate launch request rejected while busy");
gate.Exit();
Check(gate.TryEnter(), "LaunchGate: next launch allowed after release");
gate.Exit();

var entered = 0;
var contended = new LaunchGate();
Parallel.For(0, 200, _ => { if (contended.TryEnter()) Interlocked.Increment(ref entered); });
Check(entered == 1, $"LaunchGate: exactly one of 200 concurrent launches enters (got {entered})");

// Feature toggles: defaults are all on; TrySet accepts known keys and rejects
// unknown ones without touching the settings.
var defaults = AppSettings.FactoryDefaults();
Check(
    defaults.Music && defaults.WhosThatPokemon && defaults.UpdateNotices && defaults.Notices
    && defaults.ControllerPrompt && defaults.RestoreLastGame && defaults.Intro,
    "AppSettings: factory defaults are all enabled");
defaults.TrySet("music", false);
Check(!defaults.Music, "AppSettings: TrySet applies a known key");
Check(!defaults.TrySet("does-not-exist", true), "AppSettings: TrySet rejects an unknown key");
Check(defaults.WhosThatPokemon, "AppSettings: rejected key left the other toggles untouched");

Console.WriteLine();
if (failures.Count > 0)
{
    Console.WriteLine($"FAILED: {failures.Count}");
    Environment.Exit(1);
}
Console.WriteLine("ALL CHECKS PASSED");