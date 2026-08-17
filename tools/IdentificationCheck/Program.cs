using System.Security.Cryptography;
using System.Text;
using Pokedexus.Core;
using Pokedexus.Providers.Libretro;

var failures = new List<string>();
void Check(bool cond, string name)
{
    Console.WriteLine($"{(cond ? "PASS" : "FAIL")}  {name}");
    if (!cond) failures.Add(name);
}

var datPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "data", "dat", "Nintendo - Game Boy Advance.dat"));
var entries = DatParser.Parse(datPath);
Check(entries.Count > 1000, $"DAT parsed ({entries.Count} entries, expected >1000)");

var emerald = entries.FirstOrDefault(e => e.GameName.Contains("Emerald Version (USA", StringComparison.Ordinal));
Check(emerald is not null && emerald.Sha1.Length == 40, $"Emerald (USA) entry present with SHA1 ({emerald?.Sha1 ?? "MISSING"})");

var provider = new LibretroRomIdentificationProvider(entries);
Check(provider.IndexedCount > 0, $"Provider indexed {provider.IndexedCount} hash->id entries");
Check(provider.IndexedCount == entries.Count(e => e.Sha1.Length == 40 && LibretroRomIdentificationProvider.Map(e.GameName) is not null), "Every SHA1 entry with a canonical name indexed");

Check(provider.IdentifyBySha1(emerald!.Sha1) == GameId.Create("pokemon-emerald"), "Emerald (USA) SHA1 -> pokemon-emerald");
Check(provider.IdentifyBySha1("0000000000000000000000000000000000000000") is null, "Unknown SHA1 -> no identity");

var fireRed = entries.FirstOrDefault(e => e.GameName.Contains("FireRed Version (USA", StringComparison.Ordinal));
Check(fireRed is not null && provider.IdentifyBySha1(fireRed!.Sha1) == GameId.Create("pokemon-fire-red"), "FireRed (USA) SHA1 -> pokemon-fire-red");

var jpEmerald = entries.FirstOrDefault(e => e.GameName.StartsWith("Pocket Monsters - Emerald", StringComparison.Ordinal));
Check(jpEmerald is not null && provider.IdentifyBySha1(jpEmerald!.Sha1) == GameId.Create("pokemon-emerald"), "Pocket Monsters - Emerald (Japan) SHA1 -> pokemon-emerald");

var mappedNames = entries.Where(e => e.Sha1.Length == 40 && LibretroRomIdentificationProvider.Map(e.GameName) is not null).Select(e => e.GameName).Distinct().Order().ToList();
Check(mappedNames.Count >= 5 && mappedNames.Count <= 40, $"Canonical-name mapping hits {mappedNames.Count} distinct DAT titles (expected 5..40)");
mappedNames.ForEach(n => Console.WriteLine($"    mapped: {n}"));

var xniq = entries.FirstOrDefault(e => e.GameName.Contains("xniq", StringComparison.OrdinalIgnoreCase));
Check(xniq is null || LibretroRomIdentificationProvider.Map(xniq!.GameName) is null, "Non-Pokemon title ('xniq') not falsely mapped (single-letter X rule)");
var zoids = entries.FirstOrDefault(e => e.GameName.Contains("Zoids", StringComparison.OrdinalIgnoreCase));
Check(zoids is null || LibretroRomIdentificationProvider.Map(zoids!.GameName) is null, "Non-Pokemon title ('Zoids') not falsely mapped");

var knownVector = "hello world";
var vectorFile = Path.Combine(Path.GetTempPath(), "pkx-id-check.txt");
File.WriteAllText(vectorFile, knownVector);
var expected = Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(knownVector)));
var actual = FileHash.Sha1OfFile(vectorFile);
Check(actual == expected, "SHA-1 matches independent computation (known vector)");
File.Delete(vectorFile);

var unknownRom = Path.Combine(Path.GetTempPath(), "pkx-id-check.bin");
File.WriteAllBytes(unknownRom, RandomNumberGenerator.GetBytes(512 * 1024));
var result = provider.IdentifyAsync(unknownRom, "", CancellationToken.None).Result;
Check(result.Count == 0, "Random ROM bytes -> hash computed, no identity (empty result)");
File.Delete(unknownRom);

Console.WriteLine();
if (failures.Count > 0)
{
    Console.WriteLine($"FAILED: {failures.Count}");
    Environment.Exit(1);
}
Console.WriteLine("ALL CHECKS PASSED");