using System;

namespace Kunio.Game.Core
{
    /// <summary>APU register output of the sound driver: the last value written to $4000..$4017 and an
    /// optional log of every write (for tests and for a renderer that needs the exact order).</summary>
    public sealed class ClassicApu
    {
        public byte[] Registers { get; } = new byte[0x18];
        public Action<ushort, byte>? Write { get; set; }

        /// <summary>Optional presentation tap after a request. Init80B0 sets $0700 for a music header.</summary>
        public Action<byte, bool>? Requested { get; set; }

        internal void Store(int address, byte value)
        {
            if (address < 0x4000 || address > 0x4017)
                throw new NotSupportedException($"Sound driver write to ${address:X4} is outside the APU.");
            Registers[address - 0x4000] = value;
            Write?.Invoke((ushort)address, value);
        }
    }

    /// <summary>
    /// The bank-00 sound driver, literal port. <see cref="Request"/> = 00:8006 (A = sound or command),
    /// <see cref="Update"/> = 00:8183 (once per frame from the NMI via 07:C308). RAM $0700..$07E6 is the
    /// driver state; channels 0..3 music (pulse, pulse, triangle, noise), 4..7 effects on the same
    /// hardware channels, 8 DMC. APU writes go through the RAM trampoline $07E1 (`STA $40xx / RTS`).
    /// Channel numbers come from ROM streams; indexed stores wrap through the $0800 mirror like the 6502.
    /// </summary>
    public static class ClassicSoundDriver
    {
        /// <param name="image">E14.h.5: the sound data to read instead of bank 00 (null: the match's, <see cref="ClassicStepState.Sound"/>,
        /// else the ROM's).</param>
        public static void Request(Span<byte> ram, ClassicPrgRom rom, byte sound, ClassicApu? apu = null, ClassicSoundImage? image = null)
        {
            var cpu = ClassicImage.From(ram);
            ClassicRam.Validate(ram);
            var d = new Driver(ram, rom ?? throw new ArgumentNullException(nameof(rom)), apu, image);
            d.Entry8006(sound);
            apu?.Requested?.Invoke(sound, sound > 0 && sound < 0x80 && cpu.SoundId == sound);
        }

        public static void Update(Span<byte> ram, ClassicPrgRom rom, ClassicApu? apu = null, ClassicSoundImage? image = null)
        {
            ClassicRam.Validate(ram);
            var d = new Driver(ram, rom ?? throw new ArgumentNullException(nameof(rom)), apu, image);
            d.Update8183();
        }

        private ref struct Driver
        {
            private readonly ClassicAudioState _audio;
            private readonly ClassicPrgRom _rom;
            private readonly ClassicApu? _apu;
            private readonly ClassicSoundImage? _image;
            private bool _c;     // 6502 carry where routines hand it to their callers
            private int _x, _y;  // X = channel, Y = stream index / register index

            public Driver(Span<byte> ram, ClassicPrgRom rom, ClassicApu? apu, ClassicSoundImage? image)
            {
                _audio = new ClassicAudioState(ram);
                _rom = rom; _apu = apu; _c = false; _x = 0; _y = 0;
                _image = image ?? ClassicStepState.Current?.Sound;
            }

            // X can change inside a command. Resolve its current channel at each access.
            private ClassicAudioChannel Channel => _audio.Channel(_x);

            private byte Read(int address)
            {
                address &= 0xFFFF;
                if (address < 0x2000) return _audio.IndirectByte(address);
                if (_image != null && address >= ClassicSoundImage.Start && address < 0xC000) return _image[address];
                if (address < 0x8000) throw new NotSupportedException($"Sound driver read of ${address:X4} (hardware/PRG RAM) is not modelled.");
                return _rom.ReadByte(ClassicRomAddress.Source(address >= 0xC000 ? 7 : 0, (ushort)address));
            }

            private byte Bank0(int address) => Read(address);
            private byte Stream(int y) => Indirect(0, y);                       // LDA ($00),Y
            private byte Indirect(int zp, int y) => Read((_audio.Pointer(zp) + (y & 0xFF)) & 0xFFFF);
            private void Apu(int address, byte value)
            {
                if (_apu != null) _apu.Store(address, value);
            }

            // ---------------- 8006: requests ----------------
            public void Entry8006(byte a)
            {
                _audio.RequestId = a;
                int savedX = _x, savedY = _y;                                   // PHA X / PHA Y
                _audio.Flags &= 0x7F;
                int x = _audio.RequestId;
                if (x == 0) { Silence(); Done(); }
                else if (x < 0x80) { Start(x); Done(); }
                else if (x == 0xFF)                                             // 8062
                {
                    _audio.Flags &= 0xBF;
                    int resume = _audio.ResumeId;
                    if (resume != 0 && resume != _audio.SoundId) { Start(resume); Done(); }
                    else
                    {
                        for (int ch = 7; ch != 3; ch--)
                        {
                            _audio.SavedChannel = (byte)ch;
                            _x = ch;
                            End8559();
                            ch = _audio.SavedChannel;
                        }
                        Done();
                    }
                }
                else if (x == 0xFE) Pause();                                    // 8054
                else if (x == 0xFD) { _audio.Flags |= 0x40; Pause(); }              // 804C
                else if (x == 0xFC)                                             // 8038
                {
                    byte keep = _audio.ResumeId;
                    Silence();
                    _audio.ResumeId = keep;
                    Done();
                }
                else if (x == 0xFB) { _audio.Flags &= 0xDF; _audio.Flags |= 0x80; }   // 802D -> 80A3
                else { Silence(); Done(); }                                     // 8046
                _x = savedX; _y = savedY;
            }

            // 809E + 80A3
            private void Done()
            {
                Apu(0x4015, 0x0F);
                _audio.Flags |= 0x80;
            }

            // 8054 -> 80A3
            private void Pause()
            {
                _audio.ResumeId = _audio.SoundId;
                Apu(0x4015, 0x00);
                _audio.Flags |= 0x80;
            }

            // 808B: sound x (1..$7F) from 00:89FD, priority $80.
            private void Start(int x)
            {
                int i = ((x - 1) << 1) & 0xFF;
                int table = _image?.Table ?? 0x89FD;                            // E14.h.5: T358's LDA $BDAF,X
                _audio.PointerLow = Bank0(table + i);
                _audio.PointerHigh = Bank0(table + 1 + i);
                Init80B0(0x80);
            }

            // 8166
            private void Silence()
            {
                Apu(0x4015, 0x00);
                _audio.Clear();
                _audio.StoreOpcode = 0x8D;
                _audio.TargetHigh = 0x40;
                _audio.ReturnOpcode = 0x60;
            }

            // 80B0 (A = volume scale $03): header, priority check, then one record per channel.
            private void Init80B0(byte a)
            {
                _audio.WorkHigh = a;
                int y = 0;
                byte b = Stream(y);
                if (b >= 0x80)                                                   // 80E7
                {
                    _audio.SoundId = _audio.RequestId;
                    _audio.TempoPhase = _audio.Tempo = 0xFF;
                    _audio.Flags = (byte)((_audio.Flags | 0x02) & 0xBF);
                }
                else
                {
                    _audio.WorkLow = b;
                    y = 1;
                    b = Stream(y);
                    if (b >= 0x80)
                    {
                        y = 2;
                        _audio.RepeatDelay = Stream(y);
                        _audio.RepeatId = _audio.RequestId;
                        _audio.Flags |= 0x20;
                        y = 3;
                        b = Stream(y);
                    }
                    while (b < 0x80)                                             // 80D8
                    {
                        _x = b;
                        if (_audio.WorkLow < Channel.Priority) return;              // BCC 80E4 -> RTS
                        y = (y + 2) & 0xFF;
                        if (y == 0) return;
                        y = (y + 1) & 0xFF;                                      // 80D3
                        b = Stream(y);
                    }
                }
                y = Stream(1) >= 0x80 ? 3 : 1;                                    // 80FF
                while (true)
                {
                    b = Stream(y);
                    if (b >= 0x80) return;
                    _x = b;
                    bool full = true;                                            // 8135
                    if (_x >= 4)
                    {
                        if (_x == 8) full = false;                               // 813F
                        else
                        {
                            Channel.Priority = _audio.WorkLow;
                            if (_audio.WorkLow == 0) { Channel.GateScale = 0xFA; Channel.Transpose = 0; }
                        }
                        if (full) { Channel.VolumeScale = _audio.WorkHigh; Channel.FineTune = 0; }
                        Channel.PendingWrites = 0x80;
                    }
                    else if (_x != 3)
                    {
                        Channel.VibratoStep = 0x1E; Channel.VibratoRange = 0x96;
                        Channel.GateScale = 0xFA; Channel.Transpose = 0;
                        Channel.VolumeScale = _audio.WorkHigh; Channel.FineTune = 0;
                        Channel.PendingWrites = 0x80;
                    }
                    Channel.FirstLoop = Channel.SecondLoop = 0;                     // 8144
                    Channel.TicksLeft = 1;
                    Channel.Flags = 1;
                    y = (y + 1) & 0xFF; Channel.StreamLow = Stream(y);
                    y = (y + 1) & 0xFF; Channel.StreamHigh = Stream(y);
                    y = (y + 1) & 0xFF;
                    if (y == 0) return;
                }
            }

            // ---------------- 8183: frame update ----------------
            public void Update8183()
            {
                if (_audio.Flags < 0x80) return;
                if ((_audio.Flags & 0x20) != 0 && (_audio.Flags & 0x40) == 0)
                {
                    if (--_audio.RepeatDelay == 0)
                    {
                        byte next = _audio.RepeatId;
                        _audio.RequestId = next;
                        Entry8006(next);
                    }
                }
                for (_x = 8; _x != 3; _x--)
                {
                    _audio.SavedChannel = (byte)_x;
                    Advance81F0();
                    Output8614();
                }
                if ((_audio.Flags & 0x40) != 0) return;
                for (_x = 2; ; )
                {
                    _audio.SavedChannel = (byte)_x;
                    Vibrato88D9();
                    Output8614();
                    Envelope86A3();
                    _x = _audio.SavedChannel - 1;
                    if (_x < 0) break;
                }
                int t = _audio.Tempo + _audio.TempoPhase;
                _audio.TempoPhase = (byte)t;
                if (t < 0x100) return;
                _x = 3;
                _audio.SavedChannel = 3;
                Advance81F0();
                for (_x = 2; _x >= 0; _x--)
                {
                    if (Channel.Flags == 0) continue;
                    _audio.SavedChannel = (byte)_x;
                    Advance81FC();
                }
            }

            // 81F0
            private void Advance81F0()
            {
                if (Channel.Flags == 0) return;
                if (--Channel.TicksLeft == 0) Run8217();
            }

            // 81FC
            private void Advance81FC()
            {
                if (--Channel.GateTicks == 0) Channel.PendingWrites |= 0x80;
                if (--Channel.TicksLeft != 0) return;
                Channel.Flags &= 0xFB;
                Run8217();
            }

            // 8217: read stream events until one consumes time (carry set), then save the pointer.
            private void Run8217()
            {
                _audio.PointerLow = Channel.StreamLow;
                _audio.PointerHigh = Channel.StreamHigh;
                _y = 0;
                for (int budget = 0; ; budget++)
                {
                    if (budget > 4096) throw new NotSupportedException("Sound stream never yields (loops forever in the original).");
                    Event8236();
                    if (_c) break;
                }
                Skip8956();
                Channel.StreamLow = _audio.PointerLow;
                Channel.StreamHigh = _audio.PointerHigh;
            }

            // 8236
            private void Event8236()
            {
                if ((Channel.Flags & 0x02) == 0) { Event8254(); return; }
                int saved = _y;
                Event8254();
                if (--Channel.Repeats != 0) { _y = saved; return; }
                Channel.Flags &= 0xFD;
            }

            // 8254
            private void Event8254()
            {
                byte a = Stream(_y);
                if (a < 0x40)
                {
                    if (_x >= 4) { Channel.TicksLeft = a; _y++; _c = true; return; }   // 828A
                    Channel.NoteLength = a;                                         // 826D
                    Length8270(a);
                    return;
                }
                if (a < 0xC0)
                {
                    if (_x >= 4) { Pitch8290(a); return; }
                    Note829E(a);
                    return;
                }
                Command8359(a);
            }

            // 8270: $0792 = max(1, length · $079E / 256) through 8963; INY; CLC.
            private void Length8270(byte a)
            {
                _audio.WorkLow = a;
                _audio.WorkHigh = Channel.GateScale;
                int saved = _y;
                Multiply8963();
                _y = saved;
                byte l = _audio.WorkLow;
                Channel.GateLength = l == 0 ? (byte)1 : l;
                _y++;
                _c = false;
            }

            // 8290
            private void Pitch8290(byte a)
            {
                Channel.Pitch = a;
                Channel.PendingWrites |= 0x20;
                _y++;
                _c = false;
            }

            // 829E: a note for channels 0..3.
            private void Note829E(byte a)
            {
                if (_x == 3) { Drum8311(a); return; }
                Channel.Pitch = (byte)((a + Channel.Transpose) & 0x3F);
                Channel.GateTicks = (Channel.Flags & 0x08) != 0 ? (byte)0xFF : Channel.GateLength;
                Channel.TicksLeft = Channel.NoteLength;
                if (a >= 0x80)
                {
                    _y++;
                    _audio.WorkLow = Stream(_y);
                    if ((_audio.WorkLow & 0x40) != 0)
                    {
                        byte l = Channel.NoteLength;
                        Channel.GateTicks = l < Channel.GateLimit ? l : Channel.GateLimit;
                    }
                    if ((_audio.WorkLow & 0x80) != 0) Channel.GateTicks = 0xFF;
                    if ((_audio.WorkLow & 0x20) != 0) Channel.Flags |= 0x04;
                }
                if (_x < 3 && (Channel.Flags & 0x80) == 0) Reset8935();
                Channel.PendingWrites |= 0x30;
                _y++;
                _c = true;
            }

            // 8311: channel 3 notes start a drum sound (pointer table $07BF/$07C0) through 80B0.
            private void Drum8311(byte a)
            {
                _audio.WorkLow = a;
                byte p0 = _audio.PointerLow, p1 = _audio.PointerHigh;
                int savedY = _y;
                int y = ((a & 0x3F) << 1) & 0xFF;
                _audio.WorkLow = _audio.DrumTableLow;
                _audio.WorkHigh = _audio.DrumTableHigh;
                _audio.PointerLow = Indirect(2, y);
                _audio.PointerHigh = Indirect(2, y + 1);
                int scale = a >= 0x80 ? Channel.Accent : 0;
                Init80B0((byte)(scale + Channel.Volume + 1));
                _y = savedY;
                _audio.PointerHigh = p1;
                _audio.PointerLow = p0;
                _x = _audio.SavedChannel;
                Channel.TicksLeft = Channel.NoteLength;
                _y++;
                _c = true;
            }

            // 8359: commands $C0..$DF through 00:836E/838E (entered with carry clear).
            private void Command8359(byte a)
            {
                int n = a & 0x3F;
                if (n >= 0x20) throw new NotSupportedException($"Sound command ${a:X2} is outside the 00:836E table.");
                _audio.WorkLow = Bank0(0x836E + n);
                _audio.WorkHigh = Bank0(0x838E + n);
                _x = _audio.SavedChannel;
                _y++;
                _c = false;
                byte arg;
                switch (n)
                {
                    case 0x00: Pitch8290(Stream(_y)); break;                    // 83AE
                    case 0x01: Pitch8290((byte)(Stream(_y) + Channel.Pitch)); break;   // 83B3 (carry 0)
                    case 0x02: Fine83D5(Stream(_y)); break;                     // 83BB
                    case 0x03:                                                  // 83BF
                    {
                        arg = Stream(_y);
                        int s = arg + Channel.FineTune;
                        if (arg >= 0x80) { if (s < 0x100) Channel.Pitch--; }
                        else if (s >= 0x100) Channel.Pitch++;
                        Fine83D5((byte)s);
                        break;
                    }
                    case 0x04: Volume83EC(Stream(_y)); break;                   // 83E3
                    case 0x05: Volume83EC((byte)(Stream(_y) + Channel.Volume)); break;   // 83E7
                    case 0x06: Channel.Accent = Stream(_y); _y++; break;            // 83FA
                    case 0x07:                                                  // 8401
                        Channel.GateScale = Stream(_y);
                        Length8270(Channel.NoteLength);
                        break;
                    case 0x08: Channel.GateLimit = Stream(_y); _y++; break;         // 840C
                    case 0x09:                                                  // 8413
                        Channel.TicksLeft = Channel.NoteLength;
                        Channel.PendingWrites |= 0x80;
                        _c = true;
                        break;
                    case 0x0A: Channel.PendingWrites |= 0x10; break;                // 841C
                    case 0x0B: Channel.PendingWrites |= 0x80; break;                // 8425
                    case 0x0C: _audio.Tempo = Stream(_y); _y++; break;              // 8442
                    case 0x0D: Instrument8449(); break;
                    case 0x0E: Loop84FB(second: false); break;
                    case 0x0F: Loop84FB(second: true); break;
                    case 0x10: Jump8521(); break;
                    case 0x11:                                                  // 852F
                    {
                        byte lo = Stream(_y);
                        _y++;
                        byte hi = Stream(_y);
                        _y++;
                        Skip8956();
                        Channel.ReturnLow = _audio.PointerLow;
                        Channel.ReturnHigh = _audio.PointerHigh;
                        _audio.PointerHigh = hi;
                        _audio.PointerLow = lo;
                        _c = false;
                        break;
                    }
                    case 0x12:                                                  // 854C
                        _audio.PointerLow = Channel.ReturnLow;
                        _audio.PointerHigh = Channel.ReturnHigh;
                        _y = 0;
                        break;
                    case 0x13: End8559(); break;
                    case 0x14:                                                  // 84E4
                    {
                        int r = ((_x << 2) + 1) & 0xFF;
                        _audio.Register(r) = Stream(_y);
                        Channel.PendingWrites |= 0x04;
                        _y++;
                        break;
                    }
                    case 0x15:                                                  // 84D6
                        Apu(0x4015, 0x00);
                        _audio.Flags |= 0x40;
                        break;
                    case 0x16: Channel.Flags |= 0x08; Channel.PendingWrites |= 0x80; break;   // 842E
                    case 0x17: Channel.Flags &= 0xF7; Channel.PendingWrites |= 0x80; break;   // 8438
                    case 0x18: Channel.Transpose = Stream(_y); _y++; break;         // 84CF
                    case 0x19:                                                  // 84B5
                    {
                        _audio.RequestId = Stream(_y);
                        byte p0 = _audio.PointerLow, p1 = _audio.PointerHigh;
                        Entry8006(_audio.RequestId);
                        _audio.PointerHigh = p1;
                        _audio.PointerLow = p0;
                        _y++;
                        _c = false;
                        break;
                    }
                    case 0x1A:                                                  // 85C0
                        Channel.Repeats = Stream(_y);
                        Channel.Flags |= 0x02;
                        _y++;
                        _c = false;
                        break;
                    case 0x1B:                                                  // 85D0
                        Channel.VibratoDelay = Stream(_y); _y++;
                        Channel.VibratoStep = Stream(_y); _y++;
                        Channel.VibratoRange = Stream(_y);
                        Channel.Flags |= 0x10;
                        _y++;
                        _c = false;
                        break;
                    case 0x1C: Channel.Flags |= 0x10; _c = false; break;            // 85EC
                    case 0x1D: Channel.Flags &= 0xEF; _c = false; break;            // 85F6
                    case 0x1E:                                                  // 8600
                        _audio.DmcAddress = Stream(_y); _y++;
                        _audio.DmcLength = Stream(_y); _y++;
                        _audio.DmcControl = Stream(_y); _y++;
                        _c = false;
                        break;
                    default:                                                    // 84A9
                        Note829E(Stream(_y));
                        Note829E(Stream(_y));
                        _c = true;
                        break;
                }
            }

            // 83D5
            private void Fine83D5(byte a)
            {
                Channel.FineTune = a;
                Channel.PendingWrites |= 0x20;
                _y++;
                _c = false;
            }

            // 83EC
            private void Volume83EC(byte a)
            {
                Channel.Volume = a;
                Channel.PendingWrites |= 0x08;
                _y++;
                _c = false;
            }

            // 8449
            private void Instrument8449()
            {
                if (_x == 3)
                {
                    _audio.DrumTableLow = Stream(_y); _y++;
                    _audio.DrumTableHigh = Stream(_y); _y++;
                    _c = false;
                    return;
                }
                if ((_x & 3) == 2) { _y += 2; _c = false; return; }
                _audio.WorkLow = Stream(_y); _y++;
                _audio.WorkHigh = Stream(_y); _y++;
                int saved = _y;
                if (_x < 4)
                {
                    Channel.EnvelopeLow = Indirect(2, 0);
                    Channel.EnvelopeHigh = Indirect(2, 1);
                    _x = _audio.SavedChannel;
                }
                byte r0 = (byte)(Indirect(2, 2) | 0x30);
                byte r1 = Indirect(2, 3);
                int r = (_x << 2) & 0xFF;
                _audio.Register(r + 1) = r1;
                _audio.Register(r) = r0;
                Channel.PendingWrites |= 0x40;
                _y = saved;
                _c = false;
            }

            // 84FB / 850E: counted loop; the count byte is (re)loaded when it is 0.
            private void Loop84FB(bool second)
            {
                ref byte counter = ref (second ? ref Channel.SecondLoop : ref Channel.FirstLoop);
                if (counter == 0) counter = Stream(_y);
                _y++;
                if (--counter != 0) { Jump8521(); return; }
                _y += 2;
            }

            // 8521
            private void Jump8521()
            {
                byte lo = Stream(_y);
                _y++;
                _audio.PointerHigh = Stream(_y);
                _audio.PointerLow = lo;
                _y = 0;
            }

            // 8559: end of a channel; an effect channel hands its hardware back to the music channel.
            private void End8559()
            {
                Channel.PendingWrites = 0x80;
                Channel.Flags = 0;
                if (_x < 4)
                {
                    if ((_audio.Channel(0).Flags | _audio.Channel(1).Flags |
                         _audio.Channel(2).Flags | _audio.Channel(3).Flags) == 0)
                        _audio.Flags &= 0xFD;
                    _c = true;
                    return;
                }
                if ((_audio.Flags & 0x40) == 0 && _x != 7)
                {
                    _x &= 3;
                    if (Channel.Flags != 0)
                    {
                        int r = (_x << 2) & 0xFF;
                        for (int i = 0; i < 4; i++, r++) Register88BB(r, _audio.Register(r));
                        _x = _audio.SavedChannel;
                        Channel.PendingWrites = 0;
                    }
                }
                _x = _audio.SavedChannel;
                Channel.Priority = 0;
                _c = true;
            }

            // 8956
            private void Skip8956()
            {
                int p = (_audio.PointerLow | _audio.PointerHigh << 8) + (_y & 0xFF);
                _audio.PointerLow = (byte)p;
                _audio.PointerHigh = (byte)(p >> 8);
                _y = 0;
            }

            // 8963: $02 = ($02 · $03) / 256 (shift-and-add with $03 decremented first); Y = 0.
            private void Multiply8963()
            {
                if (_audio.WorkLow == 0) return;
                _audio.WorkHigh--;
                int a = 0;
                bool c = false;
                for (int i = 0; i < 8; i++)
                {
                    c = (_audio.WorkLow & 1) != 0;
                    _audio.WorkLow >>= 1;
                    if (c) { int s = a + _audio.WorkHigh + 1; a = s & 0xFF; c = s > 0xFF; }
                    bool low = (a & 1) != 0;
                    a = (a >> 1) | (c ? 0x80 : 0);
                    c = low;
                }
                _audio.WorkLow = (byte)a;
                _y = 0;
                _c = c;
            }

            // ---------------- 8614: register output ----------------
            private void Output8614()
            {
                if (Channel.PendingWrites == 0) return;
                if (_x == 8) { Dmc865F(); return; }
                if ((Channel.PendingWrites & 0x80) != 0) Restart8768();
                if ((Channel.PendingWrites & 0x40) != 0) Duty87E1();
                if ((Channel.PendingWrites & 0x20) != 0) Pitch8832();
                if ((Channel.PendingWrites & 0x08) != 0) Volume87F2();
                if ((Channel.PendingWrites & 0x04) != 0) Sweep875D();
                if ((Channel.PendingWrites & 0x10) != 0) Release87AA();
                Channel.PendingWrites = 0;
            }

            // 865F
            private void Dmc865F()
            {
                if ((_audio.Channel(8).PendingWrites & 0x80) != 0) Apu(0x4015, 0x0F);
                if ((_audio.Channel(8).PendingWrites & 0x10) != 0)
                {
                    Apu(0x4013, _audio.DmcLength);
                    Apu(0x4012, _audio.DmcAddress);
                    Apu(0x4010, (byte)(_audio.DmcControl & 0x4F));
                    Apu(0x4015, 0x0F);
                    Apu(0x4011, 0x00);
                    Apu(0x4015, 0x1F);
                }
                Channel.PendingWrites = 0;
            }

            // 8768
            private void Restart8768()
            {
                Channel.Flags &= 0x7F;
                if ((_x & 3) == 2) { Register88BB((_x << 2) & 0xFF, 0x80); return; }   // 87A1
                if (_x < 4) { Envelope8755(2); return; }
                int r = (_x << 2) & 0xFF;
                Register88BB(r, (byte)(_audio.Register(r) & 0xF0));
            }

            // 8755
            private void Envelope8755(byte a)
            {
                if (_x < 2) Channel.EnvelopeStep = a;
            }

            // 875D
            private void Sweep875D()
            {
                int r = ((_x << 2) + 1) & 0xFF;
                Register88BB(r, _audio.Register(r));
            }

            // 87E1
            private void Duty87E1()
            {
                int r = (_x << 2) & 0xFF;
                Register88BB(r, _audio.Register(r));
                r = (r + 1) & 0xFF;
                Register88BB(r, _audio.Register(r));
            }

            // 87AA
            private void Release87AA()
            {
                if (Channel.Flags >= 0x80) return;
                Channel.Flags |= 0x80;
                if ((_x & 3) == 2)                                             // 8795
                {
                    Period87CE();
                    Register88BB((_x << 2) & 0xFF, 0x81);
                    return;
                }
                Period87CE();
                if (_x >= 4) { Volume8803(); return; }
                Envelope8755(1);
            }

            // 87CE
            private void Period87CE()
            {
                int r = ((_x << 2) + 2) & 0xFF;
                Register88BB(r, _audio.Register(r));
                r = (r + 1) & 0xFF;
                Register88BB(r, _audio.Register(r));
            }

            // 87F2
            private void Volume87F2()
            {
                if ((_x & 3) == 2 || _x < 4) return;
                if (Channel.Flags >= 0x80) Volume8803();
            }

            // 8803
            private void Volume8803() => Volume8806(Channel.Volume);

            // 8806: volume A scaled by $0781 (or / 8 when negative) into the envelope register.
            private void Volume8806(byte a)
            {
                _audio.WorkLow = a;
                byte scale = Channel.VolumeScale;
                if (scale >= 0x80) a = (byte)(_audio.WorkLow >> 3);
                else
                {
                    _audio.WorkHigh = scale;
                    Multiply8963();
                    _audio.WorkLow >>= 1;
                    _audio.WorkLow >>= 1;
                    a = _audio.WorkLow;
                }
                _audio.WorkLow = (byte)(a | 0x30);
                int r = (_x << 2) & 0xFF;
                Register88BB(r, (byte)((_audio.Register(r) & 0xF0) | _audio.WorkLow));
            }

            // 8832: period from the note table 00:897B/89BC, fine tune $0742 and vibrato $07B0.
            private void Pitch8832()
            {
                if ((_x & 3) == 3)
                {
                    Register88BB(((_x << 2) + 2) & 0xFF, Channel.Pitch);
                    return;
                }
                int note;
                if (_x >= 4)
                {
                    _audio.WorkLow = Channel.FineTune;
                    note = Channel.Pitch;
                }
                else
                {
                    int v = Channel.VibratoOffset;
                    int s = v + Channel.FineTune;
                    _audio.WorkLow = (byte)s;
                    int carry = s >> 8;
                    note = v >= 0x80 ? (Channel.Pitch - 1 + carry) & 0xFF : (Channel.Pitch + carry) & 0xFF;
                }
                int y = note & 0x3F;
                _audio.PointerLow = Bank0(0x897B + y);
                _audio.PointerHigh = Bank0(0x89BC + y);
                if (_audio.WorkLow != 0)
                {
                    _audio.WorkHigh = (byte)(_audio.PointerLow - Bank0(0x897C + y));
                    Multiply8963();
                    int lo = _audio.PointerLow - _audio.WorkLow;
                    _audio.PointerLow = (byte)lo;
                    _audio.PointerHigh = (byte)(_audio.PointerHigh - (lo < 0 ? 1 : 0));
                }
                int r = ((_x << 2) + 2) & 0xFF;
                Register88BB(r, _audio.PointerLow);
                r = (r + 1) & 0xFF;
                // Compare the sweep shadow two bytes before the high period byte.
                if (_audio.Register(r - 2) < 0x80 && _audio.PointerHigh == _audio.Register(r)) return;
                Register88BB(r, _audio.PointerHigh);
            }

            // 88BB: shadow register $07C1+Y, and the hardware write $4000+Y (effect channels: Y & $0F)
            // unless an effect owns the music channel ($0719,X).
            private void Register88BB(int y, byte a)
            {
                _y = y;
                _audio.Register(y) = a;
                if (_x < 4)
                {
                    if (_audio.Channel(4 + _x).Flags != 0) return;
                    _audio.TargetLow = (byte)y;
                }
                else _audio.TargetLow = (byte)(y & 0x0F);
                if (_audio.StoreOpcode != 0x8D || _audio.ReturnOpcode != 0x60)
                    throw new NotSupportedException("The $07E1 trampoline is not STA abs / RTS; the original would execute other code.");
                int target = _audio.TargetLow | _audio.TargetHigh << 8;
                if (target < 0x2000) _audio.IndirectByte(target) = _audio.Register(y); // a corrupted high byte stores into RAM
                else Apu(target, _audio.Register(y));
            }

            // 88D9: vibrato for channels 0..2.
            private void Vibrato88D9()
            {
                if (_x == 3 || (Channel.Flags & 0x10) == 0) return;
                if (--Channel.VibratoTicks < 0x80) return;
                Channel.VibratoTicks = 0;
                _audio.WorkHigh = (byte)(Channel.VibratoRange >> 1);
                _audio.WorkLow = (byte)(_audio.WorkHigh + Channel.VibratoOffset);
                int step = Channel.VibratoStep;
                int a;
                if (step >= 0x80)
                {
                    int s = step + _audio.WorkLow;
                    if (s >= 0x100) a = s & 0xFF;
                    else { Channel.VibratoStep = (byte)(0 - Channel.VibratoStep); a = 0; }
                }
                else
                {
                    a = (step + _audio.WorkLow) & 0xFF;
                    if (a >= Channel.VibratoRange) { Channel.VibratoStep = (byte)(0 - Channel.VibratoStep); a = Channel.VibratoRange; }
                }
                Channel.VibratoOffset = (byte)(a - _audio.WorkHigh);
                Channel.PendingWrites |= 0x20;
            }

            // 8935
            private void Reset8935()
            {
                Channel.VibratoTicks = Channel.VibratoDelay;
                Channel.VibratoOffset = 0;
                if (Channel.VibratoStep >= 0x80)
                {
                    Channel.VibratoStep = (byte)((Channel.VibratoStep ^ 0xFF) + 1);
                    Channel.PendingWrites |= 0x20;
                }
            }

            // 86A3: volume envelopes for the two pulse channels.
            private void Envelope86A3()
            {
                if (_x >= 2) return;
                int y = Channel.EnvelopeStep;
                if (y == 0) return;
                _audio.PointerLow = Channel.EnvelopeLow;
                _audio.PointerHigh = Channel.EnvelopeHigh;
                bool jumpTo871A = false;
                if (y >= 0x80)                                                  // 86F4
                {
                    y &= 0x7F;
                    int a = Indirect(0, y);
                    int s = a + Channel.EnvelopeLevel;
                    if (a >= 0x80)
                    {
                        if (s >= 0x100) Channel.EnvelopeLevel = (byte)s;            // 8715 with carry set -> 8738
                        else { Channel.EnvelopeLevel = 0; Channel.EnvelopeStep = 0; }
                    }
                    else if (s < 0x100) { Channel.EnvelopeLevel = (byte)s; jumpTo871A = true; }   // 8715, carry clear -> 871A
                    else { Channel.EnvelopeLevel = 0xFF; Channel.EnvelopeStep = 0; }
                }
                else if (y == 2)                                                // 86D6
                {
                    y--;
                    byte a = Indirect(0, y);
                    if (a < Channel.EnvelopeLevel) Channel.EnvelopeLevel = a;
                    y++;
                    Channel.EnvelopeStep = (byte)(y | 0x80);
                }
                else if (y == 1)                                                // 86EA
                {
                    Channel.EnvelopeLevel = Indirect(0, 0);
                    y = 3;
                    jumpTo871A = true;
                }
                else                                                            // 86C4
                {
                    Channel.EnvelopeLevel = (byte)(Indirect(0, y) + Channel.EnvelopeLevel);
                    if (--Channel.EnvelopeTicks == 0) { y += 2; jumpTo871A = true; }
                }
                if (jumpTo871A)                                                 // 871A
                {
                    Channel.EnvelopeStep = (byte)y;
                    y++;
                    Channel.EnvelopeTicks = Indirect(0, y);
                    if (Channel.EnvelopeTicks == 0)
                    {
                        y--;
                        if (Indirect(0, y) != 0) Channel.EnvelopeStep |= 0x80;
                        else Channel.EnvelopeStep = 0;
                    }
                }
                int vol = (Channel.Flags & 0x04) != 0 ? Channel.Accent : 0;  // 8738
                _audio.WorkHigh = (byte)(vol + Channel.Volume + 1);
                _audio.WorkLow = Channel.EnvelopeLevel;
                Multiply8963();
                Volume8806(_audio.WorkLow);
            }
        }
    }
}
