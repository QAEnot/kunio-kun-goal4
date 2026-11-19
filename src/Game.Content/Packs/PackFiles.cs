using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;

namespace Kunio.Game.Content.Packs
{
    /// <summary>Read access to the files of one pack, folder or zip form (docs/CONTENT_PACKS.md §1).</summary>
    public abstract class PackFiles
    {
        public const int MaxEntries = 4096;
        public const long MaxTotalBytes = 64L * 1024 * 1024;

        private static readonly Regex PathPattern = new Regex("^[A-Za-z0-9._-]+(/[A-Za-z0-9._-]+)*$", RegexOptions.CultureInvariant);

        /// <summary>Human-readable location for messages.</summary>
        public abstract string Location { get; }

        /// <summary>The bytes of <paramref name="path"/>, or null when the pack has no such file.</summary>
        public abstract byte[]? Read(string path);

        /// <summary>Folder form when <paramref name="path"/> is a directory, zip form otherwise.</summary>
        public static PackFiles Open(string path)
        {
            if (Directory.Exists(path)) return new FolderFiles(path);
            if (File.Exists(path)) return new ZipFiles(File.ReadAllBytes(path), path);
            throw new PackValidationException(PackError.ManifestMissing, null, null, $"no pack folder or .kpack file at '{path}'");
        }

        /// <summary>The path rules of §1; throws <see cref="PackError.InvalidPath"/>.</summary>
        public static void CheckPath(string? packId, string path)
        {
            bool ok = path.Length > 0 && path.Length <= 200 && PathPattern.IsMatch(path);
            if (ok)
                foreach (string part in path.Split('/'))
                    if (part == "." || part == "..") ok = false;
            if (!ok) throw new PackValidationException(PackError.InvalidPath, packId, path, "path breaks the pack path rules (relative, '/', [A-Za-z0-9._-], no '..', at most 200 characters)");
        }

        private sealed class FolderFiles : PackFiles
        {
            private readonly string _root;
            public FolderFiles(string root) { _root = Path.GetFullPath(root); }
            public override string Location => _root;

            public override byte[]? Read(string path)
            {
                CheckPath(null, path);
                string full = Path.GetFullPath(Path.Combine(_root, path.Replace('/', Path.DirectorySeparatorChar)));
                if (!full.StartsWith(_root, StringComparison.Ordinal)) throw new PackValidationException(PackError.InvalidPath, null, path, "path leaves the pack folder");
                if (!File.Exists(full)) return null;
                if (new FileInfo(full).Length > MaxTotalBytes) throw new PackValidationException(PackError.LimitExceeded, null, path, "file larger than 64 MiB");
                return File.ReadAllBytes(full);
            }
        }

        private sealed class ZipFiles : PackFiles
        {
            private readonly Dictionary<string, byte[]> _entries = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            private readonly string _location;

            public ZipFiles(byte[] archive, string location)
            {
                _location = location;
                ZipArchive zip;
                try { zip = new ZipArchive(new MemoryStream(archive, false), ZipArchiveMode.Read); }
                catch (InvalidDataException e) { throw new PackValidationException(PackError.ManifestInvalid, null, null, $"'{location}' is not a zip archive: {e.Message}"); }
                using (zip)
                {
                    if (zip.Entries.Count > MaxEntries) throw new PackValidationException(PackError.LimitExceeded, null, null, $"more than {MaxEntries} zip entries");
                    long total = 0;
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        if (entry.FullName.EndsWith("/", StringComparison.Ordinal)) continue;   // directory entry
                        CheckPath(null, entry.FullName);
                        if (_entries.ContainsKey(entry.FullName)) throw new PackValidationException(PackError.InvalidPath, null, entry.FullName, "duplicate zip entry");
                        total += entry.Length;
                        if (total > MaxTotalBytes) throw new PackValidationException(PackError.LimitExceeded, null, entry.FullName, "more than 64 MiB uncompressed");
                        using var stream = entry.Open();
                        using var copy = new MemoryStream((int)entry.Length);
                        stream.CopyTo(copy);
                        _entries.Add(entry.FullName, copy.ToArray());
                    }
                }
            }

            public override string Location => _location;

            public override byte[]? Read(string path)
            {
                CheckPath(null, path);
                return _entries.TryGetValue(path, out byte[]? bytes) ? bytes : null;
            }
        }
    }
}
