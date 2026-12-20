using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Kunio.Game.Update
{
    /// <summary>One file of a package: its path inside the component's folder, its size and SHA-256 (docs/UPDATES.md §3).</summary>
    public sealed class PackageFile
    {
        private readonly byte[] _sha256;

        public PackageFile(string path, long size, ReadOnlySpan<byte> sha256)
        {
            if (!PackagePaths.Valid(path)) throw new ArgumentException($"Bad package path: {path}", nameof(path));
            if (size < 0) throw new ArgumentOutOfRangeException(nameof(size));
            if (sha256.Length != 32) throw new ArgumentException("SHA-256 is 32 bytes.", nameof(sha256));
            Path = path;
            Size = size;
            _sha256 = sha256.ToArray();
        }

        public string Path { get; }
        public long Size { get; }
        public ReadOnlySpan<byte> Sha256 => _sha256;
        public string Sha256Hex => PackageManifest.Hex(_sha256);
    }

    /// <summary>The result of <see cref="PackageManifest.Verify"/>: files absent from the folder and files whose size or SHA-256
    /// differs. A package is complete only when both lists are empty (docs/UPDATES.md §3).</summary>
    public sealed class PackageCheck
    {
        public PackageCheck(IReadOnlyList<string> missing, IReadOnlyList<string> wrong)
        {
            Missing = missing;
            Wrong = wrong;
        }

        public IReadOnlyList<string> Missing { get; }
        public IReadOnlyList<string> Wrong { get; }
        public bool Complete => Missing.Count == 0 && Wrong.Count == 0;
    }

    /// <summary>
    /// E30.f: a release component's <c>manifest.json</c> (docs/UPDATES.md §3): format 1, component, game version, protocol, simulation
    /// version, platform, entry file, the files (path, size, SHA-256) and <c>signatures</c> (kept byte-for-byte as compact JSON objects
    /// for publisher verification, §8). Parsing is strict: UTF-8 without a BOM, no comments or trailing commas, no unknown, missing or
    /// duplicate properties, integers only, paths by <see cref="PackagePaths"/>. The manifest's identity is the SHA-256 of its bytes.
    /// </summary>
    public sealed class PackageManifest
    {
        public const int Format = 1;
        public const int MaxBytes = 1 << 20;            // a 212-file client manifest is ≈ 30 KB
        public const int MaxFiles = ushort.MaxValue;    // PackageRequest addresses a file by U16 (1..n; 0 = the manifest), §4
        public const int MaxNameLength = 64;

        public const string Client = "client";
        public const string Editor = "editor";
        public const string ServerWindowsX64 = "server-windows-x64";
        public const string ServerLinuxX64 = "server-linux-x64";

        private static readonly string[] Properties =
            { "format", "component", "version", "protocol", "simulation", "platform", "entry", "files", "signatures" };
        private static readonly string[] FileProperties = { "path", "size", "sha256" };

        private readonly byte[] _sha256;

        public PackageManifest(string component, string version, int protocol, int simulation, string platform, string entry,
            IEnumerable<PackageFile> files, IEnumerable<string>? signatures = null)
        {
            Component = component;
            Version = version;
            Protocol = protocol;
            Simulation = simulation;
            Platform = platform;
            Entry = entry;
            Files = files.ToList();
            Signatures = (signatures ?? Array.Empty<string>()).Select(CompactSignature).ToList();
            string? error = Check();
            if (error != null) throw new ArgumentException(error);
            _sha256 = Hash(ToBytes());
        }

        private PackageManifest(string component, string version, int protocol, int simulation, string platform, string entry,
            List<PackageFile> files, List<string> signatures, byte[] sha256)
        {
            Component = component;
            Version = version;
            Protocol = protocol;
            Simulation = simulation;
            Platform = platform;
            Entry = entry;
            Files = files;
            Signatures = signatures;
            _sha256 = sha256;
        }

        public string Component { get; }
        /// <summary>The game version (Hello's, docs/UPDATES.md §1); it names <c>versions/&lt;v&gt;/</c>, so it is one path segment.</summary>
        public string Version { get; }
        public int Protocol { get; }
        public int Simulation { get; }
        public string Platform { get; }
        /// <summary>The file to start (one of <see cref="Files"/>).</summary>
        public string Entry { get; }
        public IReadOnlyList<PackageFile> Files { get; }
        /// <summary>Each signature object as compact JSON; see PublisherTrust (docs/UPDATES.md §8), written back unchanged.</summary>
        public IReadOnlyList<string> Signatures { get; }
        /// <summary>SHA-256 of the manifest's bytes (the parsed ones, or <see cref="ToBytes"/> for a built one): its identity in UpdateOffer.</summary>
        public ReadOnlySpan<byte> Sha256 => _sha256;
        public string Sha256Hex => Hex(_sha256);

        /// <summary>The manifest's file name in the component's folder: <c>manifest.json</c> for the client (a client knows its version
        /// from it, §7), <c>manifest.&lt;component&gt;.json</c> for the others (the editor shares <c>game/</c> with the client, both
        /// servers share <c>server/</c>).</summary>
        public static string FileName(string component) => component == Client ? "manifest.json" : $"manifest.{component}.json";

        /// <summary>True for a top-level manifest file name (<c>manifest.json</c>, <c>manifest.*.json</c>): never part of a package.</summary>
        public static bool IsManifestFileName(string path) =>
            path == "manifest.json" || path.StartsWith("manifest.", StringComparison.Ordinal) && path.EndsWith(".json", StringComparison.Ordinal)
            && path.IndexOf('/') < 0;

        public static byte[] Hash(ReadOnlySpan<byte> bytes) => SHA256.HashData(bytes);

        public static string Hex(ReadOnlySpan<byte> bytes) => Convert.ToHexString(bytes).ToLowerInvariant();

        /// <summary>Builds a manifest from files on disk (sizes and SHA-256 read from <paramref name="dir"/>), files sorted by path.</summary>
        public static PackageManifest FromFolder(string dir, string component, string version, int protocol, int simulation,
            string platform, string entry, IEnumerable<string> paths)
        {
            var files = new List<PackageFile>();
            foreach (string path in paths.Distinct(StringComparer.Ordinal).OrderBy(p => p, StringComparer.Ordinal))
            {
                if (!PackagePaths.Valid(path)) throw new ArgumentException($"Bad package path: {path}");
                string full = FullPath(dir, path);
                using FileStream stream = File.OpenRead(full);
                files.Add(new PackageFile(path, stream.Length, SHA256.HashData(stream)));
            }
            return new PackageManifest(component, version, protocol, simulation, platform, entry, files);
        }

        /// <summary>Checks <paramref name="dir"/> against the manifest: every file present with its size and SHA-256.</summary>
        public PackageCheck Verify(string dir)
        {
            var missing = new List<string>();
            var wrong = new List<string>();
            foreach (PackageFile file in Files)
            {
                string full = FullPath(dir, file.Path);
                if (!File.Exists(full)) { missing.Add(file.Path); continue; }
                using FileStream stream = File.OpenRead(full);
                if (stream.Length != file.Size || !SHA256.HashData(stream).AsSpan().SequenceEqual(file.Sha256)) wrong.Add(file.Path);
            }
            return new PackageCheck(missing, wrong);
        }

        /// <summary>The manifest as UTF-8 JSON (no BOM, '\n' line ends, one file per line): the same bytes on every platform.</summary>
        public byte[] ToBytes()
        {
            var s = new StringBuilder();
            s.Append("{\n");
            s.Append("  \"format\": ").Append(Format).Append(",\n");
            s.Append("  \"component\": \"").Append(Component).Append("\",\n");
            s.Append("  \"version\": \"").Append(Version).Append("\",\n");
            s.Append("  \"protocol\": ").Append(Protocol).Append(",\n");
            s.Append("  \"simulation\": ").Append(Simulation).Append(",\n");
            s.Append("  \"platform\": \"").Append(Platform).Append("\",\n");
            s.Append("  \"entry\": \"").Append(Entry).Append("\",\n");
            s.Append("  \"files\": [\n");
            for (int i = 0; i < Files.Count; i++)
            {
                PackageFile f = Files[i];
                s.Append("    { \"path\": \"").Append(f.Path).Append("\", \"size\": ").Append(f.Size)
                    .Append(", \"sha256\": \"").Append(f.Sha256Hex).Append("\" }").Append(i + 1 < Files.Count ? ",\n" : "\n");
            }
            s.Append("  ],\n");
            if (Signatures.Count == 0) s.Append("  \"signatures\": []\n");
            else
            {
                s.Append("  \"signatures\": [\n");
                for (int i = 0; i < Signatures.Count; i++) s.Append("    ").Append(Signatures[i]).Append(i + 1 < Signatures.Count ? ",\n" : "\n");
                s.Append("  ]\n");
            }
            s.Append("}\n");
            return Encoding.UTF8.GetBytes(s.ToString());     // every value is checked ASCII without quotes or backslashes
        }

        public static PackageManifest Load(string file) => Parse(File.ReadAllBytes(file));

        public static PackageManifest Parse(ReadOnlySpan<byte> bytes) =>
            TryParse(bytes, out PackageManifest? manifest, out string? error) ? manifest! : throw new FormatException(error);

        public static bool TryParse(ReadOnlySpan<byte> bytes, out PackageManifest? manifest, out string? error)
        {
            manifest = null;
            error = null;
            if (bytes.Length > MaxBytes) { error = $"manifest is larger than {MaxBytes} bytes"; return false; }
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) { error = "manifest starts with a BOM"; return false; }
            try
            {
                var utf8 = new UTF8Encoding(false, true);
                utf8.GetString(bytes);                       // invalid UTF-8 throws
                using JsonDocument doc = JsonDocument.Parse(bytes.ToArray(), new JsonDocumentOptions
                { AllowTrailingCommas = false, CommentHandling = JsonCommentHandling.Disallow, MaxDepth = 16 });
                error = Read(doc.RootElement, Hash(bytes), out manifest);
                return error == null;
            }
            catch (Exception e) when (e is JsonException || e is DecoderFallbackException || e is ArgumentException)
            {
                error = e.Message;
                return false;
            }
        }

        private static string? Read(JsonElement root, byte[] sha256, out PackageManifest? manifest)
        {
            manifest = null;
            if (root.ValueKind != JsonValueKind.Object) return "manifest is not a JSON object";
            string? error = Properties0(root, Properties, "manifest", out Dictionary<string, JsonElement> p);
            if (error != null) return error;
            if (!Int(p["format"], out long format) || format != Format) return $"format is not {Format}";
            if (!Str(p["component"], out string component)) return "component is not a string";
            if (!Str(p["version"], out string version)) return "version is not a string";
            if (!Int(p["protocol"], out long protocol) || protocol < 0 || protocol > ushort.MaxValue) return "protocol is not a U16";
            if (!Int(p["simulation"], out long simulation) || simulation < 0 || simulation > ushort.MaxValue) return "simulation is not a U16";
            if (!Str(p["platform"], out string platform)) return "platform is not a string";
            if (!Str(p["entry"], out string entry)) return "entry is not a string";
            if (p["files"].ValueKind != JsonValueKind.Array) return "files is not an array";
            var files = new List<PackageFile>();
            foreach (JsonElement f in p["files"].EnumerateArray())
            {
                if (f.ValueKind != JsonValueKind.Object) return "a file is not an object";
                error = Properties0(f, FileProperties, "file", out Dictionary<string, JsonElement> fp);
                if (error != null) return error;
                if (!Str(fp["path"], out string path) || !PackagePaths.Valid(path)) return $"bad file path: {fp["path"].GetRawText()}";
                if (!Int(fp["size"], out long size) || size < 0) return $"{path}: bad size";
                if (!Str(fp["sha256"], out string hex) || !TryHex(hex, out byte[] hash)) return $"{path}: sha256 is not 64 lower-case hex digits";
                files.Add(new PackageFile(path, size, hash));
            }
            if (p["signatures"].ValueKind != JsonValueKind.Array) return "signatures is not an array";
            var signatures = new List<string>();
            foreach (JsonElement s in p["signatures"].EnumerateArray())
            {
                if (s.ValueKind != JsonValueKind.Object) return "a signature is not an object";
                signatures.Add(Compact(s));
            }
            var m = new PackageManifest(component, version, (int)protocol, (int)simulation, platform, entry, files, signatures, sha256);
            error = m.Check();
            if (error == null) manifest = m;
            return error;
        }

        /// <summary>The rules every manifest keeps (built or parsed); null when it does.</summary>
        private string? Check()
        {
            if (!Name(Component)) return $"bad component: {Component}";
            if (!PackagePaths.ValidVersion(Version)) return $"bad version: {Version}";
            if (Protocol < 0 || Protocol > ushort.MaxValue) return "protocol is not a U16";
            if (Simulation < 0 || Simulation > ushort.MaxValue) return "simulation is not a U16";
            if (!Name(Platform)) return $"bad platform: {Platform}";
            if (Files.Count == 0) return "no files";
            if (Files.Count > MaxFiles) return $"more than {MaxFiles} files";
            string? clash = PackagePaths.Clash(Files.Select(f => f.Path));
            if (clash != null) return clash;
            if (Files.Any(f => IsManifestFileName(f.Path))) return "a manifest lists a manifest file";
            if (!Files.Any(f => f.Path == Entry)) return $"entry {Entry} is not one of the files";
            return null;
        }

        /// <summary>A component or platform name: 1..64 of a-z, 0-9, '-'.</summary>
        private static bool Name(string? s) =>
            !string.IsNullOrEmpty(s) && s!.Length <= MaxNameLength && s.All(c => c >= 'a' && c <= 'z' || c >= '0' && c <= '9' || c == '-');

        private static string? Properties0(JsonElement obj, string[] names, string what, out Dictionary<string, JsonElement> found)
        {
            found = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (JsonProperty prop in obj.EnumerateObject())
            {
                if (Array.IndexOf(names, prop.Name) < 0) return $"{what}: unknown property {prop.Name}";
                if (found.ContainsKey(prop.Name)) return $"{what}: duplicate property {prop.Name}";
                found[prop.Name] = prop.Value;
            }
            foreach (string name in names) if (!found.ContainsKey(name)) return $"{what}: missing property {name}";
            return null;
        }

        private static bool Int(JsonElement e, out long value)
        {
            value = 0;
            if (e.ValueKind != JsonValueKind.Number) return false;
            string raw = e.GetRawText();
            return raw.All(c => c >= '0' && c <= '9' || c == '-') && e.TryGetInt64(out value);   // no fraction or exponent
        }

        private static bool Str(JsonElement e, out string value)
        {
            value = e.ValueKind == JsonValueKind.String ? e.GetString()! : "";
            return e.ValueKind == JsonValueKind.String;
        }

        private static bool TryHex(string hex, out byte[] bytes)
        {
            bytes = Array.Empty<byte>();
            if (hex.Length != 64 || hex.Any(c => !(c >= '0' && c <= '9' || c >= 'a' && c <= 'f'))) return false;
            bytes = Convert.FromHexString(hex);
            return true;
        }

        private static string CompactSignature(string json)
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) throw new ArgumentException("A signature is a JSON object.");
            return Compact(doc.RootElement);
        }

        private static string Compact(JsonElement e)
        {
            using var stream = new MemoryStream();
            using (var writer = new Utf8JsonWriter(stream)) e.WriteTo(writer);     // no indentation: no platform line ends
            return Encoding.UTF8.GetString(stream.ToArray());
        }

        private static string FullPath(string dir, string path)
        {
            string root = System.IO.Path.GetFullPath(dir);
            string full = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, path.Replace('/', System.IO.Path.DirectorySeparatorChar)));
            string prefix = root.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar) + System.IO.Path.DirectorySeparatorChar;
            if (!full.StartsWith(prefix, System.IO.Path.DirectorySeparatorChar == '\\' ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                throw new ArgumentException($"{path} is outside {dir}");    // cannot happen for a valid path; kept as in ModTransfer
            return full;
        }
    }

    /// <summary>
    /// Package path rules (docs/UPDATES.md §3; as net-mods, E25.w, <c>ModFile.ValidPath</c>, but release files keep their case):
    /// relative, '/'-separated segments of ASCII letters, digits, '.', '_', '-', '+'; no empty, "." or ".." segment, none ending in '.'
    /// (Windows drops it), no Windows device name (CON, NUL, COM1, …); at most 240 characters. In one package no two paths are equal
    /// ignoring case and no path is another's folder, so every file lands in its own place on Windows and Linux alike.
    /// </summary>
    public static class PackagePaths
    {
        public const int MaxLength = 240;

        private static readonly string[] Devices =
            { "con", "prn", "aux", "nul", "com1", "com2", "com3", "com4", "com5", "com6", "com7", "com8", "com9",
              "lpt1", "lpt2", "lpt3", "lpt4", "lpt5", "lpt6", "lpt7", "lpt8", "lpt9" };

        public static bool Valid(string? path)
        {
            if (string.IsNullOrEmpty(path) || path!.Length > MaxLength) return false;
            foreach (string segment in path.Split('/')) if (!ValidSegment(segment)) return false;
            return true;
        }

        /// <summary>A version names a folder (<c>versions/&lt;v&gt;/</c>): one valid segment of at most 64 characters.</summary>
        public static bool ValidVersion(string? version) =>
            !string.IsNullOrEmpty(version) && version!.Length <= PackageManifest.MaxNameLength && ValidSegment(version);

        private static bool ValidSegment(string segment)
        {
            if (segment.Length == 0 || segment == "." || segment == ".." || segment.EndsWith(".", StringComparison.Ordinal)) return false;
            foreach (char c in segment)
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '.' || c == '_' || c == '-' || c == '+'))
                    return false;
            int dot = segment.IndexOf('.');
            string stem = (dot < 0 ? segment : segment.Substring(0, dot)).ToLowerInvariant();
            return Array.IndexOf(Devices, stem) < 0;
        }

        /// <summary>The first clash among the paths (equal ignoring case, or one is another's folder); null when there is none.</summary>
        public static string? Clash(IEnumerable<string> paths)
        {
            var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths)
            {
                if (!files.Add(path)) return $"duplicate path (ignoring case): {path}";
                for (int i = path.IndexOf('/'); i >= 0; i = path.IndexOf('/', i + 1)) folders.Add(path.Substring(0, i));
            }
            string? both = files.FirstOrDefault(folders.Contains);
            return both == null ? null : $"{both} is both a file and a folder";
        }
    }
}
