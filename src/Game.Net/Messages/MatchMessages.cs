using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Kunio.Game.Core;

namespace Kunio.Game.Net.Messages
{
    /// <summary>0x20 C→S: B human number (1..12), I32 first step, B count n (1..16), n pad bytes, I32 last confirmed step seen (-1: none).</summary>
    public sealed class Input : Message
    {
        public const int MaxPads = 16;
        private readonly byte[] _pads;

        public Input(int humanNumber, int firstStep, ReadOnlySpan<byte> pads, int lastConfirmedSeen)
        {
            Wire.Range(humanNumber, 1, LobbyState.Humans, nameof(humanNumber));
            Wire.Range(firstStep, 0, int.MaxValue - MaxPads, nameof(firstStep));
            Wire.Range(pads.Length, 1, MaxPads, nameof(pads));
            Wire.Range(lastConfirmedSeen, -1, int.MaxValue, nameof(lastConfirmedSeen));
            HumanNumber = (byte)humanNumber;
            FirstStep = firstStep;
            _pads = pads.ToArray();
            LastConfirmedSeen = lastConfirmedSeen;
        }

        public override MessageType Type => MessageType.Input;
        public byte HumanNumber { get; }
        public int FirstStep { get; }
        /// <summary>The pad bytes of steps <see cref="FirstStep"/> onwards.</summary>
        public ReadOnlySpan<byte> Pads => _pads;
        public int LastConfirmedSeen { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U8(HumanNumber);
            w.I32(FirstStep);
            w.U8((byte)_pads.Length);
            w.Bytes(_pads);
            w.I32(LastConfirmedSeen);
        }

        internal static Input ReadBody(ref SpanReader r)
        {
            byte human = r.U8();
            int first = r.I32();
            ReadOnlySpan<byte> pads = r.Bytes(r.U8());
            return new Input(human, first, pads, r.I32());
        }
    }

    /// <summary>A match command (NETPLAY.md §8): B id, B length, the arguments (their meaning is E5.f's).</summary>
    public sealed class Command
    {
        /// <summary>A CommandRequest with the longest arguments is 64 bytes.</summary>
        public const int MaxArgs = 61;
        private readonly byte[] _args;

        public Command(CommandId id, ReadOnlySpan<byte> args)
        {
            Wire.Range((int)id, (int)CommandId.ReleasePause, (int)CommandId.Music, nameof(id));
            Wire.Range(args.Length, 0, MaxArgs, nameof(args));
            Id = id;
            _args = args.ToArray();
        }

        public CommandId Id { get; }
        public ReadOnlySpan<byte> Args => _args;

        internal void Write(ref SpanWriter w)
        {
            w.U8((byte)Id);
            w.U8((byte)_args.Length);
            w.Bytes(_args);
        }

        internal static Command Read(ref SpanReader r)
        {
            var id = (CommandId)r.U8();
            return new Command(id, r.Bytes(r.U8()));
        }
    }

    /// <summary>One confirmed step: the 12 input bytes by human number (index 0 = human 1), then its commands.</summary>
    public sealed class ConfirmedStep
    {
        public const int MaxCommands = 12;
        private readonly byte[] _inputs;
        private readonly Command[] _commands;

        public ConfirmedStep(ReadOnlySpan<byte> inputs, IReadOnlyList<Command>? commands = null)
        {
            _inputs = Wire.CheckBytes(inputs, LobbyState.Humans, nameof(inputs));
            int count = commands?.Count ?? 0;
            Wire.Range(count, 0, MaxCommands, nameof(commands));
            _commands = new Command[count];
            for (int i = 0; i < count; i++) _commands[i] = commands![i] ?? throw new ArgumentNullException(nameof(commands));
        }

        public ReadOnlySpan<byte> Inputs => _inputs;
        public IReadOnlyList<Command> Commands => _commands;
    }

    /// <summary>The server's state hash at a confirmed step (NETPLAY.md §9).</summary>
    public readonly struct StepHash
    {
        public StepHash(int step, ulong hash)
        {
            Wire.Range(step, 0, int.MaxValue, nameof(step));
            Step = step;
            Hash = hash;
        }

        public int Step { get; }
        public ulong Hash { get; }
    }

    /// <summary>
    /// 0x21 S→C: I32 first step, B count n (1..8), n × (12 input bytes, B command count, commands), B has hash (0/1),
    /// [I32 step, U64 hash]. 7 + 13n bytes without commands and hash.
    /// </summary>
    public sealed class Confirmed : Message
    {
        public const int MaxSteps = 8;
        private readonly ConfirmedStep[] _steps;

        public Confirmed(int firstStep, IReadOnlyList<ConfirmedStep> steps, StepHash? hash = null)
        {
            if (steps is null) throw new ArgumentNullException(nameof(steps));
            Wire.Range(firstStep, 0, int.MaxValue - MaxSteps, nameof(firstStep));
            Wire.Range(steps.Count, 1, MaxSteps, nameof(steps));
            FirstStep = firstStep;
            _steps = new ConfirmedStep[steps.Count];
            for (int i = 0; i < _steps.Length; i++) _steps[i] = steps[i] ?? throw new ArgumentNullException(nameof(steps));
            Hash = hash;
        }

        public override MessageType Type => MessageType.Confirmed;
        public int FirstStep { get; }
        public IReadOnlyList<ConfirmedStep> Steps => _steps;
        public StepHash? Hash { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.I32(FirstStep);
            w.U8((byte)_steps.Length);
            foreach (ConfirmedStep step in _steps)
            {
                w.Bytes(step.Inputs);
                w.U8((byte)step.Commands.Count);
                foreach (Command command in step.Commands) command.Write(ref w);
            }

            w.U8((byte)(Hash.HasValue ? 1 : 0));
            if (Hash is StepHash h)
            {
                w.I32(h.Step);
                w.U64(h.Hash);
            }
        }

        internal static Confirmed ReadBody(ref SpanReader r)
        {
            int first = r.I32();
            int count = r.U8();
            Wire.Range(count, 1, MaxSteps, "count");
            var steps = new ConfirmedStep[count];
            for (int i = 0; i < count; i++)
            {
                byte[] inputs = r.Bytes(LobbyState.Humans).ToArray();
                int commandCount = r.U8();
                Wire.Range(commandCount, 0, ConfirmedStep.MaxCommands, "commands");
                var commands = new Command[commandCount];
                for (int c = 0; c < commandCount; c++) commands[c] = Command.Read(ref r);
                steps[i] = new ConfirmedStep(inputs, commands);
            }

            StepHash? hash = r.U8() switch
            {
                0 => null,
                1 => new StepHash(r.I32(), r.U64()),
                _ => throw new FormatException("Has-hash must be 0 or 1."),
            };
            return new Confirmed(first, steps, hash);
        }
    }

    /// <summary>0x22 either way: U32 sender time (ms), U32 echo time (ms), I32 sender's current step.</summary>
    public sealed class Ping : Message
    {
        public Ping(uint senderTimeMs, uint echoTimeMs, int senderStep)
        {
            SenderTimeMs = senderTimeMs;
            EchoTimeMs = echoTimeMs;
            SenderStep = senderStep;
        }

        public override MessageType Type => MessageType.Ping;
        public uint SenderTimeMs { get; }
        public uint EchoTimeMs { get; }
        public int SenderStep { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.U32(SenderTimeMs);
            w.U32(EchoTimeMs);
            w.I32(SenderStep);
        }

        internal static Ping ReadBody(ref SpanReader r) => new Ping(r.U32(), r.U32(), r.I32());
    }

    /// <summary>0x23 C→S: a <see cref="Command"/> (B id, B length, arguments); at most 64 bytes.</summary>
    public sealed class CommandRequest : Message
    {
        public CommandRequest(Command command) => Command = command ?? throw new ArgumentNullException(nameof(command));

        public override MessageType Type => MessageType.CommandRequest;
        public Command Command { get; }

        internal override void WriteBody(ref SpanWriter w) => Command.Write(ref w);

        internal static CommandRequest ReadBody(ref SpanReader r) => new CommandRequest(Command.Read(ref r));
    }

    /// <summary>Why a client asks for the server's state (NETPLAY.md §9).</summary>
    public enum ResyncReason : byte
    {
        /// <summary>Its confirmed hash differs from the server's: counts towards the limit of 3 in 60 s.</summary>
        Desync = 0,

        /// <summary>Its confirmed edge cannot move (Confirmed steps lost beyond the redundancy): not counted (developer 2026-12-09).</summary>
        Stuck = 1,
    }

    /// <summary>0x30 C→S: I32 step of the hash mismatch (or the stuck confirmed edge), B reason.</summary>
    public sealed class ResyncRequest : Message
    {
        public ResyncRequest(int step, ResyncReason reason = ResyncReason.Desync)
        {
            Wire.Range(step, 0, int.MaxValue, nameof(step));
            Wire.Range((int)reason, (int)ResyncReason.Desync, (int)ResyncReason.Stuck, nameof(reason));
            Step = step;
            Reason = reason;
        }

        public override MessageType Type => MessageType.ResyncRequest;
        public int Step { get; }
        public ResyncReason Reason { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.I32(Step);
            w.U8((byte)Reason);
        }

        internal static ResyncRequest ReadBody(ref SpanReader r) => new ResyncRequest(r.I32(), (ResyncReason)r.U8());
    }

    /// <summary>
    /// 0x31 S→C: I32 step, U16 length, the snapshot deflate-compressed (NETPLAY.md §7.3). The snapshot is
    /// <see cref="ClassicMatch.SnapshotSize"/> or <see cref="ClassicMatch.ExtendedSnapshotSize"/> bytes.
    /// </summary>
    public sealed class State : Message
    {
        private readonly byte[] _snapshot, _packed;

        public State(int step, ReadOnlySpan<byte> snapshot)
        {
            Wire.Range(step, 0, int.MaxValue, nameof(step));
            if (snapshot.Length != ClassicMatch.SnapshotSize && snapshot.Length != ClassicMatch.ExtendedSnapshotSize)
                throw new ArgumentException($"A snapshot is {ClassicMatch.SnapshotSize} or {ClassicMatch.ExtendedSnapshotSize} bytes.", nameof(snapshot));
            Step = step;
            _snapshot = snapshot.ToArray();
            _packed = Compress(_snapshot);
        }

        private State(int step, byte[] snapshot, byte[] packed)
        {
            Step = step;
            _snapshot = snapshot;
            _packed = packed;
        }

        public override MessageType Type => MessageType.State;
        public int Step { get; }
        public ReadOnlySpan<byte> Snapshot => _snapshot;
        /// <summary>Bytes of the compressed snapshot on the wire.</summary>
        public int PackedLength => _packed.Length;

        internal override void WriteBody(ref SpanWriter w)
        {
            w.I32(Step);
            w.U16((ushort)_packed.Length);
            w.Bytes(_packed);
        }

        internal static State ReadBody(ref SpanReader r)
        {
            int step = r.I32();
            byte[] packed = r.Bytes(r.U16()).ToArray();
            var state = new State(step, Decompress(packed));                      // validates step and length
            return new State(state.Step, state._snapshot, packed);
        }

        private static byte[] Compress(byte[] raw)
        {
            using var output = new MemoryStream();
            using (var deflate = new DeflateStream(output, CompressionLevel.Optimal, leaveOpen: true)) deflate.Write(raw, 0, raw.Length);
            if (output.Length > ushort.MaxValue) throw new ArgumentException("The compressed snapshot does not fit a U16 length.");
            return output.ToArray();
        }

        /// <summary>Inflates at most one byte more than the largest snapshot (a bomb stops there); bad data throws.</summary>
        private static byte[] Decompress(byte[] packed)
        {
            var buffer = new byte[ClassicMatch.ExtendedSnapshotSize + 1];
            int total = 0;
            try
            {
                using var deflate = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
                int read;
                while (total < buffer.Length && (read = deflate.Read(buffer, total, buffer.Length - total)) > 0) total += read;
            }
            catch (InvalidDataException e)
            {
                throw new FormatException("The snapshot is not valid deflate data.", e);
            }

            return buffer.AsSpan(0, total).ToArray();
        }
    }

    /// <summary>0x40 either way: B reason (<see cref="CloseReason"/>, 0 = quit).</summary>
    public sealed class Leave : FrozenMessage
    {
        public Leave(CloseReason reason, MessageTail? tail = null) : base(tail)
        {
            Wire.Range((int)reason, (int)CloseReason.Quit, (int)CloseReason.Locked, nameof(reason));
            Reason = reason;
        }

        public override MessageType Type => MessageType.Leave;
        public CloseReason Reason { get; }

        private protected override void WritePrefix(ref SpanWriter w) => w.U8((byte)Reason);

        internal static Leave ReadBody(ref SpanReader r) => new Leave((CloseReason)r.U8(), MessageTail.Read(ref r));
    }

    /// <summary>What a <see cref="ServerNotice"/> says (docs/ADMIN.md §9).</summary>
    public enum NoticeKind : byte
    {
        /// <summary>The operator's text.</summary>
        Info = 0,

        /// <summary>The server stops in <see cref="ServerNotice.Seconds"/>.</summary>
        Shutdown = 1,

        /// <summary>The room restarts in <see cref="ServerNotice.Seconds"/>.</summary>
        Restart = 2,

        /// <summary>The countdown was cancelled.</summary>
        Cancelled = 3,
    }

    /// <summary>0x42 S→C (E29.i, protocol 7, reliable): B kind, U16 seconds, B length + UTF-8 text (≤ <see cref="MaxTextBytes"/>;
    /// empty for the countdown kinds, whose text the client builds in its language). Sent to every authenticated peer.</summary>
    public sealed class ServerNotice : FrozenMessage
    {
        public const int MaxTextBytes = 128;

        public ServerNotice(NoticeKind kind, int seconds, string text, MessageTail? tail = null) : base(tail)
        {
            Wire.Range((int)kind, (int)NoticeKind.Info, (int)NoticeKind.Cancelled, nameof(kind));
            Wire.Range(seconds, 0, ushort.MaxValue, nameof(seconds));
            if (text is null) throw new ArgumentNullException(nameof(text));
            if (Wire.Utf8.GetByteCount(text) > MaxTextBytes) throw new ArgumentException($"At most {MaxTextBytes} UTF-8 bytes.", nameof(text));
            Kind = kind;
            Seconds = seconds;
            Text = text;
        }

        public override MessageType Type => MessageType.ServerNotice;
        public NoticeKind Kind { get; }
        public int Seconds { get; }
        public string Text { get; }

        private protected override void WritePrefix(ref SpanWriter w)
        {
            byte[] text = Wire.Utf8.GetBytes(Text);
            w.U8((byte)Kind);
            w.U16((ushort)Seconds);
            w.U8((byte)text.Length);
            w.Bytes(text);
        }

        internal static ServerNotice ReadBody(ref SpanReader r)
        {
            var kind = (NoticeKind)r.U8();
            int seconds = r.U16();
            int length = r.U8();
            if (length > MaxTextBytes) throw new FormatException($"A notice is at most {MaxTextBytes} bytes.");
            ReadOnlySpan<byte> bytes = r.Bytes(length);
            try { return new ServerNotice(kind, seconds, Wire.Utf8.GetString(bytes), MessageTail.Read(ref r)); }            // strict UTF-8: bad bytes throw
            catch (ArgumentException e) { throw new FormatException(e.Message); }
        }
    }

    /// <summary>0x41 C→S: 16-byte reconnect token, I32 last confirmed step (-1: none).</summary>
    public sealed class Reconnect : Message
    {
        private readonly byte[] _token;

        public Reconnect(ReadOnlySpan<byte> token, int lastConfirmed)
        {
            _token = Wire.CheckBytes(token, Welcome.TokenSize, nameof(token));
            Wire.Range(lastConfirmed, -1, int.MaxValue, nameof(lastConfirmed));
            LastConfirmed = lastConfirmed;
        }

        public override MessageType Type => MessageType.Reconnect;
        public ReadOnlySpan<byte> Token => _token;
        public int LastConfirmed { get; }

        internal override void WriteBody(ref SpanWriter w)
        {
            w.Bytes(_token);
            w.I32(LastConfirmed);
        }

        internal static Reconnect ReadBody(ref SpanReader r) => new Reconnect(r.Bytes(Welcome.TokenSize), r.I32());
    }
}
