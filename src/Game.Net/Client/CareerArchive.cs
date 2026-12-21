using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kunio.Game.Core;
using Kunio.Game.Net.Messages;

namespace Kunio.Game.Net.Client
{
    // One file per season and a rollback copy, local to the participant.
    public sealed class CareerArchive
    {
        private readonly ClassicPrgRom _rom;
        private readonly string _directory;
        private byte[]? _last;
        public bool Failed { get; private set; }

        public CareerArchive(ClassicPrgRom rom, string directory)
        {
            _rom = rom;
            _directory = directory;
        }

        public void Store(ReadOnlySpan<byte> checkpoint)
        {
            if (_last != null && checkpoint.SequenceEqual(_last)) return;
            try
            {
                var book = CareerBook.Decode(_rom, checkpoint);
                string file = Path.Combine(_directory, book.Id.ToString("N") + ".bin");
                Directory.CreateDirectory(_directory);
                var bytes = checkpoint.ToArray();
                if (!File.Exists(file) || new FileInfo(file).Length != bytes.Length ||
                    !checkpoint.SequenceEqual(File.ReadAllBytes(file)))
                {
                    string temp = file + ".tmp";
                    File.WriteAllBytes(temp, bytes);
                    if (File.Exists(file)) File.Replace(temp, file, file + ".bak");
                    else File.Move(temp, file);
                }
                _last = bytes;
                Failed = false;
            }
            catch (Exception e) when (FileError(e)) { Failed = true; }
        }

        public List<(CareerBook Book, byte[] Bytes, bool Backup)> List()
        {
            var result = new List<(CareerBook, byte[], bool)>();
            if (!Directory.Exists(_directory)) return result;
            try
            {
                foreach (var file in new DirectoryInfo(_directory).GetFiles("*.bin*").OrderByDescending(f => f.LastWriteTimeUtc))
                {
                    bool backup = file.Name.EndsWith(".bin.bak", StringComparison.Ordinal);
                    if (!backup && file.Extension != ".bin") continue;
                    try
                    {
                        if (file.Length > CareerBook.Limit) continue;
                        byte[] bytes = File.ReadAllBytes(file.FullName);
                        var book = CareerBook.Decode(_rom, bytes);
                        if (file.Name.StartsWith(book.Id.ToString("N"), StringComparison.Ordinal)) result.Add((book, bytes, backup));
                    }
                    catch (Exception e) when (FileError(e)) { } // An unreadable slot must not hide the rest.
                }
            }
            catch (Exception e) when (FileError(e)) { Failed = true; }
            return result;
        }

        private static bool FileError(Exception e) => e is IOException || e is UnauthorizedAccessException ||
            e is FormatException || e is ArgumentException || e is InvalidOperationException;
    }
}
