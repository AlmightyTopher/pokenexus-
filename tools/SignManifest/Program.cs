using System.Security.Cryptography;
using System.Text.Json;

if (args.Length == 0) { Usage(); return 1; }

switch (args[0])
{
    case "keygen" when args.Length >= 2:
        Directory.CreateDirectory(args[1]);
        using (var k = ECDsa.Create(ECCurve.NamedCurves.nistP256))
        {
            File.WriteAllText(Path.Combine(args[1], "private.pem"), k.ExportPkcs8PrivateKeyPem());
            File.WriteAllText(Path.Combine(args[1], "public.pem"), k.ExportSubjectPublicKeyInfoPem());
        }
        Console.WriteLine($"keys written to {args[1]}");
        return 0;

    case "sign" when args.Length >= 4:
        using (var s = ECDsa.Create())
        {
            s.ImportFromPem(File.ReadAllText(args[1]));
            byte[] manifestBytes = File.ReadAllBytes(args[2]);
            string sig = Convert.ToBase64String(s.SignData(manifestBytes, HashAlgorithmName.SHA256));
            var doc = new SignedManifest(System.Text.Encoding.UTF8.GetString(manifestBytes), sig, "dev-2026-08-17");
            File.WriteAllText(args[3], JsonSerializer.Serialize(doc, new JsonSerializerOptions { WriteIndented = true }));
        }
        Console.WriteLine($"signed {args[2]} -> {args[3]}");
        return 0;

    case "verify" when args.Length >= 3:
        var wrapped = JsonSerializer.Deserialize<SignedManifest>(File.ReadAllText(args[2]))!;
        using (var v = ECDsa.Create())
        {
            v.ImportFromPem(File.ReadAllText(args[1]));
            bool ok = v.VerifyData(System.Text.Encoding.UTF8.GetBytes(wrapped.Manifest), Convert.FromBase64String(wrapped.Signature), HashAlgorithmName.SHA256);
            Console.WriteLine(ok ? "SIGNATURE OK" : "SIGNATURE INVALID");
            return ok ? 0 : 1;
        }

    default:
        Usage();
        return 1;
}

static void Usage()
{
    Console.WriteLine("SignManifest keygen <dir>");
    Console.WriteLine("SignManifest sign <private.pem> <manifest.json> <out.sig.json>");
    Console.WriteLine("SignManifest verify <public.pem> <sig.json>");
}

record SignedManifest(string Manifest, string Signature, string SigningKeyId);