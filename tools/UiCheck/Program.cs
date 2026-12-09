using System.Diagnostics;
using System.Text.Json;

var repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

var failures = new List<string>();
void Check(bool cond, string name)
{
    Console.WriteLine($"{(cond ? "PASS" : "FAIL")}  {name}");
    if (!cond) failures.Add(name);
}

Check(File.Exists(Path.Combine(repoRoot, "web", "PokeNexus.UI", "dist", "index.html")), "UI dist exists");

Console.WriteLine("Building App (also builds UI when sources changed)...");
var build = Process.Start(new ProcessStartInfo("dotnet", $"build \"{Path.Combine(repoRoot, "src", "PokeNexus.App", "PokeNexus.App.csproj")}\" -v q")
{
    UseShellExecute = false,
    RedirectStandardOutput = true,
    RedirectStandardError = true,
})!;
var buildOut = await build.StandardOutput.ReadToEndAsync();
var buildErr = await build.StandardError.ReadToEndAsync();
await build.WaitForExitAsync();
Console.WriteLine(buildOut.TrimEnd());
if (buildErr.Length > 0) Console.WriteLine(buildErr.TrimEnd());
Check(build.ExitCode == 0, "App build succeeded");

if (build.ExitCode != 0)
{
    Console.WriteLine("\nFAILED: build");
    Environment.Exit(1);
}

var exe = Path.Combine(repoRoot, "src", "PokeNexus.App", "bin", "Debug", "net10.0-windows", "PokeNexus.exe");
var evidence = Path.Combine(Path.GetTempPath(), "pokenexus-uitest-evidence.json");
if (File.Exists(evidence)) File.Delete(evidence);
Check(File.Exists(exe), $"App exe exists ({Path.GetFileName(exe)})");
if (!File.Exists(exe))
{
    Console.WriteLine("\nFAILED: exe missing");
    Environment.Exit(1);
}

Console.WriteLine($"Running UI gate: {exe} --uitest --out {evidence}");
var stopwatch = Stopwatch.StartNew();
var run = Process.Start(new ProcessStartInfo(exe, $"--uitest --out \"{evidence}\"") { UseShellExecute = false })!;
await run.WaitForExitAsync();
stopwatch.Stop();

Console.WriteLine($"App exited with code {run.ExitCode} after {stopwatch.Elapsed.TotalSeconds:F1}s");

Check(File.Exists(evidence), "Evidence JSON written");
if (!File.Exists(evidence))
{
    Console.WriteLine("\nFAILED: no evidence");
    Environment.Exit(1);
}

var doc = JsonDocument.Parse(File.ReadAllText(evidence));
var root = doc.RootElement;
Console.WriteLine();
Console.WriteLine($"appVersion      {root.GetProperty("appVersion").GetString()}");
Console.WriteLine($"games           {root.GetProperty("gameCount").GetInt32()}");
Console.WriteLine($"firstFront      {root.GetProperty("firstFront").GetInt32()}");
Console.WriteLine($"targetIndex     {root.GetProperty("targetIndex").GetInt32()}");
Console.WriteLine($"targetId        {root.GetProperty("targetId").GetString()}");
Console.WriteLine($"emulatorExit    {root.GetProperty("emulatorExitCode").GetInt32()}");
Console.WriteLine($"completedUtc    {root.GetProperty("completedUtc").GetString()}");
Console.WriteLine();
foreach (var step in root.GetProperty("steps").EnumerateArray())
    Console.WriteLine($"  [{(step.GetProperty("ok").GetBoolean() ? "PASS" : "FAIL")}] {step.GetProperty("name").GetString()} ({step.GetProperty("elapsedMs").GetInt32()} ms) - {step.GetProperty("detail").GetString()}");

var passed = root.GetProperty("passed").GetBoolean();
Check(passed, "Gate passed");
Check(run.ExitCode == (passed ? 0 : 1), "App exit code matches gate result");

Console.WriteLine();
if (failures.Count > 0)
{
    Console.WriteLine($"FAILED: {failures.Count}");
    Environment.Exit(1);
}
Console.WriteLine("ALL CHECKS PASSED");