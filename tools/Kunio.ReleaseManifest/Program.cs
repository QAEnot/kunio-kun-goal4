// E30.f: writes and checks release components' manifests (docs/UPDATES.md §3) with this build's versions.
//   Kunio.ReleaseManifest versions
//       prints "game <v>", "protocol <n>", "simulation <n>" (Hello.CurrentGameVersion, Hello.CurrentProtocol, SimulationVersion.Current)
//   Kunio.ReleaseManifest write <dir> --component <name> --platform <name> --entry <path> [--file <path>]... [--exclude <path>]...
//       writes <dir>/manifest.json (client) or <dir>/manifest.<component>.json. With --file: exactly those files; without: every file
//       under <dir> except the excluded paths (a path excludes itself and everything under it) and top-level manifest*.json files.
//   Kunio.ReleaseManifest verify <dir> <manifest>
//       checks the folder against the manifest; exit code 1 when a file is missing or differs.
using System.Security.Cryptography;
using Kunio.Game.Core;
using Kunio.Game.Net.Messages;
using Kunio.Game.Update;

return Run(args);

static int Run(string[] args)
{
    try
    {
        if (args.Length == 3 && args[0] == "publisher")
        {
            using var key = ECDsa.Create();
            key.ImportFromPem(File.ReadAllText(args[1]));
            string id = PublisherTrust.Fingerprint(key);
            Directory.CreateDirectory(args[2]);
            File.WriteAllText(Path.Combine(args[2], id + ".pem"), key.ExportSubjectPublicKeyInfoPem());
            Console.WriteLine(id);
            return 0;
        }
        if (args.Length == 1 && args[0] == "versions")
        {
            Console.WriteLine($"game {Hello.CurrentGameVersion}");
            Console.WriteLine($"protocol {Hello.CurrentProtocol}");
            Console.WriteLine($"simulation {SimulationVersion.Current}");
            return 0;
        }
        if (args.Length >= 2 && args[0] == "write") return Write(args[1], args.Skip(2).ToArray());
        if (args.Length == 3 && args[0] == "verify")
        {
            PackageManifest manifest = PackageManifest.Load(args[2]);
            PackageCheck check = manifest.Verify(args[1]);
            foreach (string path in check.Missing) Console.WriteLine($"missing {path}");
            foreach (string path in check.Wrong) Console.WriteLine($"differs {path}");
            Console.WriteLine($"{manifest.Component} {manifest.Version}: {manifest.Files.Count} files, " +
                (check.Complete ? "complete" : $"{check.Missing.Count} missing, {check.Wrong.Count} differ"));
            return check.Complete ? 0 : 1;
        }
        Console.Error.WriteLine("usage: versions | publisher <key.pem> <output-dir> | write <dir> [--sign-key <private.pem>] --component <c> --platform <p> --entry <path> [--file <path>]... [--exclude <path>]... | verify <dir> <manifest>");
        return 2;
    }
    catch (Exception e) when (e is CryptographicException || e is ArgumentException || e is FormatException || e is IOException || e is UnauthorizedAccessException)
    {
        Console.Error.WriteLine(e.Message);
        return 1;
    }
}

static int Write(string dir, string[] options)
{
    string? component = null, platform = null, entry = null, signingKey = null;
    var only = new List<string>();
    var exclude = new List<string>();
    for (int i = 0; i < options.Length; i++)
    {
        string value = i + 1 < options.Length ? options[i + 1] : throw new ArgumentException($"{options[i]} needs a value");
        switch (options[i])
        {
            case "--component": component = value; break;
            case "--platform": platform = value; break;
            case "--sign-key": signingKey = value; break;
            case "--entry": entry = value; break;
            case "--file": only.Add(value); break;
            case "--exclude": exclude.Add(value.TrimEnd('/')); break;
            default: throw new ArgumentException($"unknown option {options[i]}");
        }
        i++;
    }
    if (component == null || platform == null || entry == null) throw new ArgumentException("--component, --platform and --entry are required");
    string root = Path.GetFullPath(dir);
    IEnumerable<string> paths = only.Count > 0
        ? only
        : Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(root, f).Replace('\\', '/'))
            .Where(p => !PackageManifest.IsManifestFileName(p))
            .Where(p => !exclude.Any(x => p == x || p.StartsWith(x + "/", StringComparison.Ordinal)));
    PackageManifest manifest = PackageManifest.FromFolder(root, component, Hello.CurrentGameVersion, Hello.CurrentProtocol,
        SimulationVersion.Current, platform, entry, paths);
    if (signingKey != null)
    {
        if (Path.GetFullPath(signingKey).StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase)) throw new ArgumentException("Store the signing key outside the package.");
        using var key = ECDsa.Create();
        key.ImportFromPem(File.ReadAllText(signingKey));
        manifest = PublisherTrust.Sign(manifest, key);
        Console.WriteLine($"Publisher {PublisherTrust.Fingerprint(key)}");
    }
    string file = Path.Combine(root, PackageManifest.FileName(component));
    File.WriteAllBytes(file, manifest.ToBytes());
    long size = manifest.Files.Sum(f => f.Size);
    Console.WriteLine($"Manifest: {component} {manifest.Version} (protocol {manifest.Protocol}, simulation {manifest.Simulation}): " +
        $"{manifest.Files.Count} files, {size / 1048576.0:0.0} MB, sha256 {manifest.Sha256Hex.Substring(0, 12)} -> {file}");
    return 0;
}
