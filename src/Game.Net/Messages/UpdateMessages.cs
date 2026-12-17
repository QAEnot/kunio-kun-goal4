using System;
using System.Collections.Generic;

namespace Kunio.Game.Net.Messages
{
    /// <summary>E30.b: one package the server holds (docs/UPDATES.md §3): S name (<c>client</c>, <c>editor</c>,
    /// <c>server-windows-x64</c>, …), S version, S platform, U64 deflated size, H32 SHA-256 of its manifest.json.</summary>
    public sealed class PackageOffer
    {
        public const int HashSize = 32;
        private readonly byte[] _manifest;

        public PackageOffer(string name, string version, string platform, ulong size, ReadOnlySpan<byte> manifestSha256)
        {
            Name = Wire.CheckString(name, nameof(name));
            Version = Wire.CheckString(version, nameof(version));
            Platform = Wire.CheckString(platform, nameof(platform));
            Size = size;
            _manifest = Wire.CheckBytes(manifestSha256, HashSize, nameof(manifestSha256));
        }

        public string Name { get; }
        public string Version { get; }
        public string Platform { get; }
        public ulong Size { get; }
        public ReadOnlySpan<byte> ManifestSha256 => _manifest;
    }

    /// <summary>0x50 S→C (E30.b, frozen): S game version, U16 protocol, U16 simulation version, B count (0..8), count ×
    /// <see cref="PackageOffer"/>, B can watch (0 info only, 1 full), tail. Sent after Welcome to a client that cannot play.</summary>
    public sealed class UpdateOffer : FrozenMessage
    {
        public const int MaxPackages = 8;
        private readonly PackageOffer[] _packages;

        public UpdateOffer(string gameVersion, ushort protocol, ushort simulationVersion, IReadOnlyList<PackageOffer> packages,
            bool canWatchFully, MessageTail? tail = null) : base(tail)
        {
            GameVersion = Wire.CheckString(gameVersion, nameof(gameVersion));
            if (packages is null) throw new ArgumentNullException(nameof(packages));
            Wire.Range(packages.Count, 0, MaxPackages, nameof(packages));
            _packages = new PackageOffer[packages.Count];
            for (int i = 0; i < packages.Count; i++) _packages[i] = packages[i] ?? throw new ArgumentNullException(nameof(packages));
            Protocol = protocol;
            SimulationVersion = simulationVersion;
            CanWatchFully = canWatchFully;
        }

        public override MessageType Type => MessageType.UpdateOffer;
        public string GameVersion { get; }
        public ushort Protocol { get; }
        public ushort SimulationVersion { get; }
        public IReadOnlyList<PackageOffer> Packages => _packages;
        public bool CanWatchFully { get; }

        private protected override void WritePrefix(ref SpanWriter w)
        {
            w.String(GameVersion);
            w.U16(Protocol);
            w.U16(SimulationVersion);
            w.U8((byte)_packages.Length);
            foreach (PackageOffer p in _packages)
            {
                w.String(p.Name);
                w.String(p.Version);
                w.String(p.Platform);
                w.U64(p.Size);
                w.Bytes(p.ManifestSha256);
            }

            w.U8(CanWatchFully ? (byte)1 : (byte)0);
        }

        internal static UpdateOffer ReadBody(ref SpanReader r)
        {
            string version = r.String();
            ushort protocol = r.U16(), simulation = r.U16();
            int count = r.U8();
            if (count > MaxPackages) throw new FormatException($"At most {MaxPackages} packages.");
            var packages = new PackageOffer[count];
            for (int i = 0; i < count; i++)
            {
                string name = r.String(), v = r.String(), platform = r.String();
                packages[i] = new PackageOffer(name, v, platform, r.U64(), r.Bytes(PackageOffer.HashSize));
            }

            byte watch = r.U8();
            if (watch > 1) throw new FormatException("Can watch is 0 or 1.");
            return new UpdateOffer(version, protocol, simulation, packages, watch == 1, MessageTail.Read(ref r));
        }
    }

    /// <summary>0x51 C→S (E30.b, frozen): B package mask (bit i = <see cref="UpdateOffer.Packages"/>[i]; 0 declines: the client
    /// watches), tail.</summary>
    public sealed class UpdateChoice : FrozenMessage
    {
        public UpdateChoice(int mask, MessageTail? tail = null) : base(tail)
        {
            Wire.Range(mask, 0, 255, nameof(mask));
            Mask = (byte)mask;
        }

        public override MessageType Type => MessageType.UpdateChoice;
        public byte Mask { get; }
        public bool Declined => Mask == 0;

        private protected override void WritePrefix(ref SpanWriter w) => w.U8(Mask);

        internal static UpdateChoice ReadBody(ref SpanReader r) => new UpdateChoice(r.U8(), MessageTail.Read(ref r));
    }

    /// <summary>0x52 C→S (E30.b, frozen): B package (index in the offer, 0..7), U16 file (0 = manifest.json, 1..n its files in
    /// order), U32 offset into the file's deflated stream, tail.</summary>
    public sealed class PackageRequest : FrozenMessage
    {
        public PackageRequest(int package, int file, uint offset, MessageTail? tail = null) : base(tail)
        {
            Wire.Range(package, 0, UpdateOffer.MaxPackages - 1, nameof(package));
            Wire.Range(file, 0, ushort.MaxValue, nameof(file));
            Package = (byte)package;
            File = (ushort)file;
            Offset = offset;
        }

        public override MessageType Type => MessageType.PackageRequest;
        public byte Package { get; }
        public ushort File { get; }
        public uint Offset { get; }

        private protected override void WritePrefix(ref SpanWriter w)
        {
            w.U8(Package);
            w.U16(File);
            w.U32(Offset);
        }

        internal static PackageRequest ReadBody(ref SpanReader r) => new PackageRequest(r.U8(), r.U16(), r.U32(), MessageTail.Read(ref r));
    }

    /// <summary>0x53 S→C (E30.b, frozen): B package, U16 file, U32 offset, U16 length (0..<see cref="MaxData"/>; 0 = the end of the
    /// file's deflated stream), the bytes, tail.</summary>
    public sealed class PackageChunk : FrozenMessage
    {
        /// <summary>As ModChunk: a chunk stays well inside <see cref="MessageCodec.MaxSize"/>.</summary>
        public const int MaxData = 4096;
        private readonly byte[] _data;

        public PackageChunk(int package, int file, uint offset, ReadOnlySpan<byte> data, MessageTail? tail = null) : base(tail)
        {
            Wire.Range(package, 0, UpdateOffer.MaxPackages - 1, nameof(package));
            Wire.Range(file, 0, ushort.MaxValue, nameof(file));
            if (data.Length > MaxData) throw new ArgumentException($"At most {MaxData} bytes.", nameof(data));
            Package = (byte)package;
            File = (ushort)file;
            Offset = offset;
            _data = data.ToArray();
        }

        public override MessageType Type => MessageType.PackageChunk;
        public byte Package { get; }
        public ushort File { get; }
        public uint Offset { get; }
        public ReadOnlySpan<byte> Data => _data;
        public bool End => _data.Length == 0;

        private protected override void WritePrefix(ref SpanWriter w)
        {
            w.U8(Package);
            w.U16(File);
            w.U32(Offset);
            w.U16((ushort)_data.Length);
            w.Bytes(_data);
        }

        internal static PackageChunk ReadBody(ref SpanReader r)
        {
            byte package = r.U8();
            ushort file = r.U16();
            uint offset = r.U32();
            int length = r.U16();
            if (length > MaxData) throw new FormatException($"A chunk is at most {MaxData} bytes.");
            return new PackageChunk(package, file, offset, r.Bytes(length), MessageTail.Read(ref r));
        }
    }

    /// <summary>0x54 S→C (E30.b, frozen): U16 record version, then only the tail: the room's info for an info spectator
    /// (docs/UPDATES.md §5 lists the field ids; E30.j reads and writes them). Unknown fields are kept and skipped.</summary>
    public sealed class RoomInfo : FrozenMessage
    {
        public const ushort CurrentRecordVersion = 1;

        public RoomInfo(ushort recordVersion, MessageTail? fields = null) : base(fields) => RecordVersion = recordVersion;

        public override MessageType Type => MessageType.RoomInfo;
        public ushort RecordVersion { get; }

        private protected override void WritePrefix(ref SpanWriter w) => w.U16(RecordVersion);

        internal static RoomInfo ReadBody(ref SpanReader r) => new RoomInfo(r.U16(), MessageTail.Read(ref r));
    }
}
