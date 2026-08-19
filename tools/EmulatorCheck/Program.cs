using System.Diagnostics;
using Pokedexus.Core;
using Pokedexus.Emulators;

var failures = new List<string>();
void Check(bool cond, string name)
{
    Console.WriteLine($"{(cond ? "PASS" : "FAIL")}  {name}");
    if (!cond) failures.Add(name);
}

var depsRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "dependencies"));
var mgba = new MgbaAdapter();
var exePath = await mgba.EnsureInstalledAsync(depsRoot, CancellationToken.None);
Check(File.Exists(exePath), $"mGBA installed and located ({Path.GetFileName(exePath)})");

var (versionOut, versionExit) = await mgba.GetVersionAsync(exePath, CancellationToken.None);
Check(versionExit == 0 && versionOut.Contains("0.10.5"), $"Capability check: --version exits 0 and reports 0.10.5 (got: {versionOut.Trim()})");

var archive = Path.Combine(depsRoot, "mgba", "mGBA-0.10.5-win64.7z");
var archiveHash = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(archive)));
Check(archiveHash == MgbaAdapter.ArchiveSha256, $"Cached archive SHA256 matches pinned value ({archiveHash[..16]}...)");

var registryPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Pokedexus", "emulators.json");
var store = new JsonStore<EmulatorRegistry>(1);
var registry = store.Load(registryPath).Data;
var def = new EmulatorDefinition(GamePlatform.GameBoyAdvance, MgbaAdapter.PackageId, MgbaAdapter.Version, $"\"{{exe}}\" \"{{rom}}\"", DependencyStatus.Working);
registry.Emulators.RemoveAll(e => e.Platform == GamePlatform.GameBoyAdvance);
registry.Emulators.Add(def);
store.Save(registryPath, registry, null);
var reloaded = store.Load(registryPath).Data.For(GamePlatform.GameBoyAdvance);
Check(reloaded is not null && reloaded!.Status == DependencyStatus.Working && reloaded.ExpectedVersion == MgbaAdapter.Version, $"Registered in emulator registry ({registryPath})");

var sw = Stopwatch.StartNew();
var launchTask = mgba.LaunchAndWaitAsync(exePath, null, CancellationToken.None);
await Task.Delay(4000);
Check(!launchTask.IsCompleted, "mGBA process stays alive while running (spawn OK)");
var process = Process.GetProcessesByName("mGBA").FirstOrDefault();
Check(process is not null, "mGBA process observed while running");
process?.CloseMainWindow();
var exitCode = await launchTask;
sw.Stop();
Check(launchTask.IsCompletedSuccessfully && exitCode == 0, $"Launch -> wait-for-exit plumbing proven (exit {exitCode} after {sw.ElapsedMilliseconds} ms)");

var testRoms = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "test-roms"));
var rom = Directory.Exists(testRoms)
    ? Directory.EnumerateFiles(testRoms, "*.gba", SearchOption.AllDirectories).FirstOrDefault()
    : null;
if (rom is not null)
{
    var romExit = await mgba.LaunchAndWaitAsync(exePath, rom, CancellationToken.None);
    Check(romExit == 0, "Launched configured GBA game, emulator exited cleanly");
    Console.WriteLine($"    launched: {rom}");
}
else
{
    Console.WriteLine("SKIP  real-game launch (no ROM in data/test-roms)");
}

Console.WriteLine();
if (failures.Count > 0)
{
    Console.WriteLine($"FAILED: {failures.Count}");
    Environment.Exit(1);
}
Console.WriteLine("ALL CHECKS PASSED");