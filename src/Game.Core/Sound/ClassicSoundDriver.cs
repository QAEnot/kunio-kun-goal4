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
            ClassicRam.Validate(ram);
            var d = new Driver(ram, rom ?? throw new ArgumentNullException(nameof(rom)), apu, image);
            d.Entry8006(sound);
            apu?.Requested?.Invoke(sound, sound > 0 && sound < 0x80 && ram[0x700] == sound);
        }

        public static void Update(Span<byte> ram, ClassicPrgRom rom, ClassicApu? apu = null, ClassicSoundImage? image = null)
        {
            ClassicRam.Validate(ram);
            var d = new Driver(ram, rom ?? throw new ArgumentNullException(nameof(rom)), apu, image);
            d.Update8183();
        }

        private ref struct Driver
        {
            private readonly Span<byte> _ram;
            private readonly ClassicPrgRom _rom;
            private readonly ClassicApu? _apu;
            private readonly ClassicSoundImage? _image;
            private bool _c;     // 6502 carry where routines hand it to their callers
            private int _x, _y;  // X = channel, Y = stream index / register index

            public Driver(Span<byte> ram, ClassicPrgRom rom, ClassicApu? apu, ClassicSoundImage? image)
            {
                _ram = ram; _rom = rom; _apu = apu; _c = false; _x = 0; _y = 0;
                _image = image ?? ClassicStepState.Current?.Sound;
            }

            private byte this[int address]
            {
                get => _ram[address & 0x7FF];
                set => _ram[address & 0x7FF] = value;
            }

            private byte Read(int address)
            {
                address &= 0xFFFF;
                if (address < 0x2000) return _ram[address & 0x7FF];
                if (_image != null && address >= ClassicSoundImage.Start && address < 0xC000) return _image[address];
                if (address < 0x8000) throw new NotSupportedException($"Sound driver read of ${address:X4} (hardware/PRG RAM) is not modelled.");
                return _rom.ReadByte(ClassicRomAddress.Source(address >= 0xC000 ? 7 : 0, (ushort)address));
            }

            private byte Bank0(int address) => Read(address);
            private byte Stream(int y) => Indirect(0, y);                       // LDA ($00),Y
            private byte Indirect(int zp, int y) => Read(((this[zp] | this[zp + 1] << 8) + (y & 0xFF)) & 0xFFFF);
            private void Apu(int address, byte value)
            {
                if (_apu != null) _apu.Store(address, value);
            }

            // ---------------- 8006: requests ----------------
            public void Entry8006(byte a)
            {
                this[0x7E6] = a;
                int savedX = _x, savedY = _y;                                   // PHA X / PHA Y
                this[0x7E5] &= 0x7F;
                int x = this[0x7E6];
                if (x == 0) { Silence(); Done(); }
                else if (x < 0x80) { Start(x); Done(); }
                else if (x == 0xFF)                                             // 8062
                {
                    this[0x7E5] &= 0xBF;
                    int resume = this[0x701];
                    if (resume != 0 && resume != this[0x700]) { Start(resume); Done(); }
                    else
                    {
                        for (int ch = 7; ch != 3; ch--)
                        {
                            this[0x704] = (byte)ch;
                            _x = ch;
                            End8559();
                            ch = this[0x704];
                        }
                        Done();
                    }
                }
                else if (x == 0xFE) Pause();                                    // 8054
                else if (x == 0xFD) { this[0x7E5] |= 0x40; Pause(); }           // 804C
                else if (x == 0xFC)                                             // 8038
                {
                    byte keep = this[0x701];
                    Silence();
                    this[0x701] = keep;
                    Done();
                }
                else if (x == 0xFB) { this[0x7E5] &= 0xDF; this[0x7E5] |= 0x80; }   // 802D -> 80A3
                else { Silence(); Done(); }                                     // 8046
                _x = savedX; _y = savedY;
            }

            // 809E + 80A3
            private void Done()
            {
                Apu(0x4015, 0x0F);
                this[0x7E5] |= 0x80;
            }

            // 8054 -> 80A3
            private void Pause()
            {
                this[0x701] = this[0x700];
                Apu(0x4015, 0x00);
                this[0x7E5] |= 0x80;
            }

            // 808B: sound x (1..$7F) from 00:89FD, priority $80.
            private void Start(int x)
            {
                int i = ((x - 1) << 1) & 0xFF;
                int table = _image?.Table ?? 0x89FD;                            // E14.h.5: T358's LDA $BDAF,X
                this[0] = Bank0(table + i);
                this[1] = Bank0(table + 1 + i);
                Init80B0(0x80);
            }

            // 8166
            private void Silence()
            {
                Apu(0x4015, 0x00);
                for (int a = 0x700; a <= 0x7E6; a++) this[a] = 0;
                this[0x7E1] = 0x8D;
                this[0x7E3] = 0x40;
                this[0x7E4] = 0x60;
            }

            // 80B0 (A = volume scale $03): header, priority check, then one record per channel.
            private void Init80B0(byte a)
            {
                this[3] = a;
                int y = 0;
                byte b = Stream(y);
                if (b >= 0x80)                                                   // 80E7
                {
                    this[0x700] = this[0x7E6];
                    this[0x706] = this[0x705] = 0xFF;
                    this[0x7E5] = (byte)((this[0x7E5] | 0x02) & 0xBF);
                }
                else
                {
                    this[2] = b;
                    y = 1;
                    b = Stream(y);
                    if (b >= 0x80)
                    {
                        y = 2;
                        this[0x702] = Stream(y);
                        this[0x703] = this[0x7E6];
                        this[0x7E5] |= 0x20;
                        y = 3;
                        b = Stream(y);
                    }
                    while (b < 0x80)                                             // 80D8
                    {
                        _x = b;
                        if (this[2] < this[0x703 + _x]) return;                  // BCC 80E4 -> RTS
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
                            this[0x703 + _x] = this[2];
                            if (this[2] == 0) { this[0x79E + _x] = 0xFA; this[0x7A2 + _x] = 0; }
                        }
                        if (full) { this[0x781 + _x] = this[3]; this[0x742 + _x] = 0; }
                        this[0x70C + _x] = 0x80;
                    }
                    else if (_x != 3)
                    {
                        this[0x7B3 + _x] = 0x1E; this[0x7BC + _x] = 0x96;
                        this[0x79E + _x] = 0xFA; this[0x7A2 + _x] = 0;
                        this[0x781 + _x] = this[3]; this[0x742 + _x] = 0;
                        this[0x70C + _x] = 0x80;
                    }
                    this[0x754 + _x] = this[0x75D + _x] = 0;                     // 8144
                    this[0x730 + _x] = 1;
                    this[0x715 + _x] = 1;
                    y = (y + 1) & 0xFF; this[0x71E + _x] = Stream(y);
                    y = (y + 1) & 0xFF; this[0x727 + _x] = Stream(y);
                    y = (y + 1) & 0xFF;
                    if (y == 0) return;
                }
            }

            // ---------------- 8183: frame update ----------------
            public void Update8183()
            {
                if (this[0x7E5] < 0x80) return;
                if ((this[0x7E5] & 0x20) != 0 && (this[0x7E5] & 0x40) == 0)
                {
                    if (--this[0x702] == 0)
                    {
                        byte next = this[0x703];
                        this[0x7E6] = next;
                        Entry8006(next);
                    }
                }
                for (_x = 8; _x != 3; _x--)
                {
                    this[0x704] = (byte)_x;
                    Advance81F0();
                    Output8614();
                }
                if ((this[0x7E5] & 0x40) != 0) return;
                for (_x = 2; ; )
                {
                    this[0x704] = (byte)_x;
                    Vibrato88D9();
                    Output8614();
                    Envelope86A3();
                    _x = this[0x704] - 1;
                    if (_x < 0) break;
                }
                int t = this[0x705] + this[0x706];
                this[0x706] = (byte)t;
                if (t < 0x100) return;
                _x = 3;
                this[0x704] = 3;
                Advance81F0();
                for (_x = 2; _x >= 0; _x--)
                {
                    if (this[0x715 + _x] == 0) continue;
                    this[0x704] = (byte)_x;
                    Advance81FC();
                }
            }

            // 81F0
            private void Advance81F0()
            {
                if (this[0x715 + _x] == 0) return;
                if (--this[0x730 + _x] == 0) Run8217();
            }

            // 81FC
            private void Advance81FC()
            {
                if (--this[0x796 + _x] == 0) this[0x70C + _x] |= 0x80;
                if (--this[0x730 + _x] != 0) return;
                this[0x715 + _x] &= 0xFB;
                Run8217();
            }

            // 8217: read stream events until one consumes time (carry set), then save the pointer.
            private void Run8217()
            {
                this[0] = this[0x71E + _x];
                this[1] = this[0x727 + _x];
                _y = 0;
                for (int budget = 0; ; budget++)
                {
                    if (budget > 4096) throw new NotSupportedException("Sound stream never yields (loops forever in the original).");
                    Event8236();
                    if (_c) break;
                }
                Skip8956();
                this[0x71E + _x] = this[0];
                this[0x727 + _x] = this[1];
            }

            // 8236
            private void Event8236()
            {
                if ((this[0x715 + _x] & 0x02) == 0) { Event8254(); return; }
                int saved = _y;
                Event8254();
                if (--this[0x778 + _x] != 0) { _y = saved; return; }
                this[0x715 + _x] &= 0xFD;
            }

            // 8254
            private void Event8254()
            {
                byte a = Stream(_y);
                if (a < 0x40)
                {
                    if (_x >= 4) { this[0x730 + _x] = a; _y++; _c = true; return; }   // 828A
                    this[0x78A + _x] = a;                                          // 826D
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
                this[2] = a;
                this[3] = this[0x79E + _x];
                int saved = _y;
                Multiply8963();
                _y = saved;
                byte l = this[2];
                this[0x792 + _x] = l == 0 ? (byte)1 : l;
                _y++;
                _c = false;
            }

            // 8290
            private void Pitch8290(byte a)
            {
                this[0x739 + _x] = a;
                this[0x70C + _x] |= 0x20;
                _y++;
                _c = false;
            }

            // 829E: a note for channels 0..3.
            private void Note829E(byte a)
            {
                if (_x == 3) { Drum8311(a); return; }
                this[0x739 + _x] = (byte)((a + this[0x7A2 + _x]) & 0x3F);
                this[0x796 + _x] = (this[0x715 + _x] & 0x08) != 0 ? (byte)0xFF : this[0x792 + _x];
                this[0x730 + _x] = this[0x78A + _x];
                if (a >= 0x80)
                {
                    _y++;
                    this[2] = Stream(_y);
                    if ((this[2] & 0x40) != 0)
                    {
                        byte l = this[0x78A + _x];
                        this[0x796 + _x] = l < this[0x79A + _x] ? l : this[0x79A + _x];
                    }
                    if ((this[2] & 0x80) != 0) this[0x796 + _x] = 0xFF;
                    if ((this[2] & 0x20) != 0) this[0x715 + _x] |= 0x04;
                }
                if (_x < 3 && (this[0x715 + _x] & 0x80) == 0) Reset8935();
                this[0x70C + _x] |= 0x30;
                _y++;
                _c = true;
            }

            // 8311: channel 3 notes start a drum sound (pointer table $07BF/$07C0) through 80B0.
            private void Drum8311(byte a)
            {
                this[2] = a;
                byte p0 = this[0], p1 = this[1];
                int savedY = _y;
                int y = ((a & 0x3F) << 1) & 0xFF;
                this[2] = this[0x7BF];
                this[3] = this[0x7C0];
                this[0] = Indirect(2, y);
                this[1] = Indirect(2, y + 1);
                int scale = a >= 0x80 ? this[0x78E + _x] : 0;
                Init80B0((byte)(scale + this[0x74B + _x] + 1));
                _y = savedY;
                this[1] = p1;
                this[0] = p0;
                _x = this[0x704];
                this[0x730 + _x] = this[0x78A + _x];
                _y++;
                _c = true;
            }

            // 8359: commands $C0..$DF through 00:836E/838E (entered with carry clear).
            private void Command8359(byte a)
            {
                int n = a & 0x3F;
                if (n >= 0x20) throw new NotSupportedException($"Sound command ${a:X2} is outside the 00:836E table.");
                this[2] = Bank0(0x836E + n);
                this[3] = Bank0(0x838E + n);
                _x = this[0x704];
                _y++;
                _c = false;
                byte arg;
                switch (n)
                {
                    case 0x00: Pitch8290(Stream(_y)); break;                    // 83AE
                    case 0x01: Pitch8290((byte)(Stream(_y) + this[0x739 + _x])); break;   // 83B3 (carry 0)
                    case 0x02: Fine83D5(Stream(_y)); break;                     // 83BB
                    case 0x03:                                                  // 83BF
                    {
                        arg = Stream(_y);
                        int s = arg + this[0x742 + _x];
                        if (arg >= 0x80) { if (s < 0x100) this[0x739 + _x]--; }
                        else if (s >= 0x100) this[0x739 + _x]++;
                        Fine83D5((byte)s);
                        break;
                    }
                    case 0x04: Volume83EC(Stream(_y)); break;                   // 83E3
                    case 0x05: Volume83EC((byte)(Stream(_y) + this[0x74B + _x])); break;   // 83E7
                    case 0x06: this[0x78E + _x] = Stream(_y); _y++; break;       // 83FA
                    case 0x07:                                                  // 8401
                        this[0x79E + _x] = Stream(_y);
                        Length8270(this[0x78A + _x]);
                        break;
                    case 0x08: this[0x79A + _x] = Stream(_y); _y++; break;       // 840C
                    case 0x09:                                                  // 8413
                        this[0x730 + _x] = this[0x78A + _x];
                        this[0x70C + _x] |= 0x80;
                        _c = true;
                        break;
                    case 0x0A: this[0x70C + _x] |= 0x10; break;                 // 841C
                    case 0x0B: this[0x70C + _x] |= 0x80; break;                 // 8425
                    case 0x0C: this[0x705] = Stream(_y); _y++; break;            // 8442
                    case 0x0D: Instrument8449(); break;
                    case 0x0E: Loop84FB(0x754); break;
                    case 0x0F: Loop84FB(0x75D); break;
                    case 0x10: Jump8521(); break;
                    case 0x11:                                                  // 852F
                    {
                        byte lo = Stream(_y);
                        _y++;
                        byte hi = Stream(_y);
                        _y++;
                        Skip8956();
                        this[0x766 + _x] = this[0];
                        this[0x76F + _x] = this[1];
                        this[1] = hi;
                        this[0] = lo;
                        _c = false;
                        break;
                    }
                    case 0x12:                                                  // 854C
                        this[0] = this[0x766 + _x];
                        this[1] = this[0x76F + _x];
                        _y = 0;
                        break;
                    case 0x13: End8559(); break;
                    case 0x14:                                                  // 84E4
                    {
                        int r = ((_x << 2) + 1) & 0xFF;
                        this[0x7C1 + r] = Stream(_y);
                        this[0x70C + _x] |= 0x04;
                        _y++;
                        break;
                    }
                    case 0x15:                                                  // 84D6
                        Apu(0x4015, 0x00);
                        this[0x7E5] |= 0x40;
                        break;
                    case 0x16: this[0x715 + _x] |= 0x08; this[0x70C + _x] |= 0x80; break;   // 842E
                    case 0x17: this[0x715 + _x] &= 0xF7; this[0x70C + _x] |= 0x80; break;   // 8438
                    case 0x18: this[0x7A2 + _x] = Stream(_y); _y++; break;       // 84CF
                    case 0x19:                                                  // 84B5
                    {
                        this[0x7E6] = Stream(_y);
                        byte p0 = this[0], p1 = this[1];
                        Entry8006(this[0x7E6]);
                        this[1] = p1;
                        this[0] = p0;
                        _y++;
                        _c = false;
                        break;
                    }
                    case 0x1A:                                                  // 85C0
                        this[0x778 + _x] = Stream(_y);
                        this[0x715 + _x] |= 0x02;
                        _y++;
                        _c = false;
                        break;
                    case 0x1B:                                                  // 85D0
                        this[0x7B6 + _x] = Stream(_y); _y++;
                        this[0x7B3 + _x] = Stream(_y); _y++;
                        this[0x7BC + _x] = Stream(_y);
                        this[0x715 + _x] |= 0x10;
                        _y++;
                        _c = false;
                        break;
                    case 0x1C: this[0x715 + _x] |= 0x10; _c = false; break;      // 85EC
                    case 0x1D: this[0x715 + _x] &= 0xEF; _c = false; break;      // 85F6
                    case 0x1E:                                                  // 8600
                        this[0x741] = Stream(_y); _y++;
                        this[0x753] = Stream(_y); _y++;
                        this[0x74A] = Stream(_y); _y++;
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
                this[0x742 + _x] = a;
                this[0x70C + _x] |= 0x20;
                _y++;
                _c = false;
            }

            // 83EC
            private void Volume83EC(byte a)
            {
                this[0x74B + _x] = a;
                this[0x70C + _x] |= 0x08;
                _y++;
                _c = false;
            }

            // 8449
            private void Instrument8449()
            {
                if (_x == 3)
                {
                    this[0x7BF] = Stream(_y); _y++;
                    this[0x7C0] = Stream(_y); _y++;
                    _c = false;
                    return;
                }
                if ((_x & 3) == 2) { _y += 2; _c = false; return; }
                this[2] = Stream(_y); _y++;
                this[3] = Stream(_y); _y++;
                int saved = _y;
                if (_x < 4)
                {
                    this[0x7A8 + _x] = Indirect(2, 0);
                    this[0x7AA + _x] = Indirect(2, 1);
                    _x = this[0x704];
                }
                byte r0 = (byte)(Indirect(2, 2) | 0x30);
                byte r1 = Indirect(2, 3);
                int r = (_x << 2) & 0xFF;
                this[0x7C2 + r] = r1;
                this[0x7C1 + r] = r0;
                this[0x70C + _x] |= 0x40;
                _y = saved;
                _c = false;
            }

            // 84FB / 850E: counted loop; the count byte is (re)loaded when it is 0.
            private void Loop84FB(int counter)
            {
                if (this[counter + _x] == 0) this[counter + _x] = Stream(_y);
                _y++;
                if (--this[counter + _x] != 0) { Jump8521(); return; }
                _y += 2;
            }

            // 8521
            private void Jump8521()
            {
                byte lo = Stream(_y);
                _y++;
                this[1] = Stream(_y);
                this[0] = lo;
                _y = 0;
            }

            // 8559: end of a channel; an effect channel hands its hardware back to the music channel.
            private void End8559()
            {
                this[0x70C + _x] = 0x80;
                this[0x715 + _x] = 0;
                if (_x < 4)
                {
                    if ((this[0x715] | this[0x716] | this[0x717] | this[0x718]) == 0) this[0x7E5] &= 0xFD;
                    _c = true;
                    return;
                }
                if ((this[0x7E5] & 0x40) == 0 && _x != 7)
                {
                    _x &= 3;
                    if (this[0x715 + _x] != 0)
                    {
                        int r = (_x << 2) & 0xFF;
                        for (int i = 0; i < 4; i++, r++) Register88BB(r, this[0x7C1 + r]);
                        _x = this[0x704];
                        this[0x70C + _x] = 0;
                    }
                }
                _x = this[0x704];
                this[0x703 + _x] = 0;
                _c = true;
            }

            // 8956
            private void Skip8956()
            {
                int p = (this[0] | this[1] << 8) + (_y & 0xFF);
                this[0] = (byte)p;
                this[1] = (byte)(p >> 8);
                _y = 0;
            }

            // 8963: $02 = ($02 · $03) / 256 (shift-and-add with $03 decremented first); Y = 0.
            private void Multiply8963()
            {
                if (this[2] == 0) return;
                this[3]--;
                int a = 0;
                bool c = false;
                for (int i = 0; i < 8; i++)
                {
                    c = (this[2] & 1) != 0;
                    this[2] >>= 1;
                    if (c) { int s = a + this[3] + 1; a = s & 0xFF; c = s > 0xFF; }
                    bool low = (a & 1) != 0;
                    a = (a >> 1) | (c ? 0x80 : 0);
                    c = low;
                }
                this[2] = (byte)a;
                _y = 0;
                _c = c;
            }

            // ---------------- 8614: register output ----------------
            private void Output8614()
            {
                if (this[0x70C + _x] == 0) return;
                if (_x == 8) { Dmc865F(); return; }
                if ((this[0x70C + _x] & 0x80) != 0) Restart8768();
                if ((this[0x70C + _x] & 0x40) != 0) Duty87E1();
                if ((this[0x70C + _x] & 0x20) != 0) Pitch8832();
                if ((this[0x70C + _x] & 0x08) != 0) Volume87F2();
                if ((this[0x70C + _x] & 0x04) != 0) Sweep875D();
                if ((this[0x70C + _x] & 0x10) != 0) Release87AA();
                this[0x70C + _x] = 0;
            }

            // 865F
            private void Dmc865F()
            {
                if ((this[0x714] & 0x80) != 0) Apu(0x4015, 0x0F);
                if ((this[0x714] & 0x10) != 0)
                {
                    Apu(0x4013, this[0x753]);
                    Apu(0x4012, this[0x741]);
                    Apu(0x4010, (byte)(this[0x74A] & 0x4F));
                    Apu(0x4015, 0x0F);
                    Apu(0x4011, 0x00);
                    Apu(0x4015, 0x1F);
                }
                this[0x70C + _x] = 0;
            }

            // 8768
            private void Restart8768()
            {
                this[0x715 + _x] &= 0x7F;
                if ((_x & 3) == 2) { Register88BB((_x << 2) & 0xFF, 0x80); return; }   // 87A1
                if (_x < 4) { Envelope8755(2); return; }
                int r = (_x << 2) & 0xFF;
                Register88BB(r, (byte)(this[0x7C1 + r] & 0xF0));
            }

            // 8755
            private void Envelope8755(byte a)
            {
                if (_x < 2) this[0x7AC + _x] = a;
            }

            // 875D
            private void Sweep875D()
            {
                int r = ((_x << 2) + 1) & 0xFF;
                Register88BB(r, this[0x7C1 + r]);
            }

            // 87E1
            private void Duty87E1()
            {
                int r = (_x << 2) & 0xFF;
                Register88BB(r, this[0x7C1 + r]);
                r = (r + 1) & 0xFF;
                Register88BB(r, this[0x7C1 + r]);
            }

            // 87AA
            private void Release87AA()
            {
                if (this[0x715 + _x] >= 0x80) return;
                this[0x715 + _x] |= 0x80;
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
                Register88BB(r, this[0x7C1 + r]);
                r = (r + 1) & 0xFF;
                Register88BB(r, this[0x7C1 + r]);
            }

            // 87F2
            private void Volume87F2()
            {
                if ((_x & 3) == 2 || _x < 4) return;
                if (this[0x715 + _x] >= 0x80) Volume8803();
            }

            // 8803
            private void Volume8803() => Volume8806(this[0x74B + _x]);

            // 8806: volume A scaled by $0781 (or / 8 when negative) into the envelope register.
            private void Volume8806(byte a)
            {
                this[2] = a;
                byte scale = this[0x781 + _x];
                if (scale >= 0x80) a = (byte)(this[2] >> 3);
                else
                {
                    this[3] = scale;
                    Multiply8963();
                    this[2] >>= 1;
                    this[2] >>= 1;
                    a = this[2];
                }
                this[2] = (byte)(a | 0x30);
                int r = (_x << 2) & 0xFF;
                Register88BB(r, (byte)((this[0x7C1 + r] & 0xF0) | this[2]));
            }

            // 8832: period from the note table 00:897B/89BC, fine tune $0742 and vibrato $07B0.
            private void Pitch8832()
            {
                if ((_x & 3) == 3)
                {
                    Register88BB(((_x << 2) + 2) & 0xFF, this[0x739 + _x]);
                    return;
                }
                int note;
                if (_x >= 4)
                {
                    this[2] = this[0x742 + _x];
                    note = this[0x739 + _x];
                }
                else
                {
                    int v = this[0x7B0 + _x];
                    int s = v + this[0x742 + _x];
                    this[2] = (byte)s;
                    int carry = s >> 8;
                    note = v >= 0x80 ? (this[0x739 + _x] - 1 + carry) & 0xFF : (this[0x739 + _x] + carry) & 0xFF;
                }
                int y = note & 0x3F;
                this[0] = Bank0(0x897B + y);
                this[1] = Bank0(0x89BC + y);
                if (this[2] != 0)
                {
                    this[3] = (byte)(this[0] - Bank0(0x897C + y));
                    Multiply8963();
                    int lo = this[0] - this[2];
                    this[0] = (byte)lo;
                    this[1] = (byte)(this[1] - (lo < 0 ? 1 : 0));
                }
                int r = ((_x << 2) + 2) & 0xFF;
                Register88BB(r, this[0]);
                r = (r + 1) & 0xFF;
                if (this[0x7BF + r] < 0x80 && this[1] == this[0x7C1 + r]) return;
                Register88BB(r, this[1]);
            }

            // 88BB: shadow register $07C1+Y, and the hardware write $4000+Y (effect channels: Y & $0F)
            // unless an effect owns the music channel ($0719,X).
            private void Register88BB(int y, byte a)
            {
                _y = y;
                this[0x7C1 + y] = a;
                if (_x < 4)
                {
                    if (this[0x719 + _x] != 0) return;
                    this[0x7E2] = (byte)y;
                }
                else this[0x7E2] = (byte)(y & 0x0F);
                if (this[0x7E1] != 0x8D || this[0x7E4] != 0x60)
                    throw new NotSupportedException("The $07E1 trampoline is not STA abs / RTS; the original would execute other code.");
                int target = this[0x7E2] | this[0x7E3] << 8;
                if (target < 0x2000) this[target] = this[0x7C1 + y];              // a corrupted high byte stores into RAM
                else Apu(target, this[0x7C1 + y]);
            }

            // 88D9: vibrato for channels 0..2.
            private void Vibrato88D9()
            {
                if (_x == 3 || (this[0x715 + _x] & 0x10) == 0) return;
                if (--this[0x7B9 + _x] < 0x80) return;
                this[0x7B9 + _x] = 0;
                this[3] = (byte)(this[0x7BC + _x] >> 1);
                this[2] = (byte)(this[3] + this[0x7B0 + _x]);
                int step = this[0x7B3 + _x];
                int a;
                if (step >= 0x80)
                {
                    int s = step + this[2];
                    if (s >= 0x100) a = s & 0xFF;
                    else { this[0x7B3 + _x] = (byte)(0 - this[0x7B3 + _x]); a = 0; }
                }
                else
                {
                    a = (step + this[2]) & 0xFF;
                    if (a >= this[0x7BC + _x]) { this[0x7B3 + _x] = (byte)(0 - this[0x7B3 + _x]); a = this[0x7BC + _x]; }
                }
                this[0x7B0 + _x] = (byte)(a - this[3]);
                this[0x70C + _x] |= 0x20;
            }

            // 8935
            private void Reset8935()
            {
                this[0x7B9 + _x] = this[0x7B6 + _x];
                this[0x7B0 + _x] = 0;
                if (this[0x7B3 + _x] >= 0x80)
                {
                    this[0x7B3 + _x] = (byte)((this[0x7B3 + _x] ^ 0xFF) + 1);
                    this[0x70C + _x] |= 0x20;
                }
            }

            // 86A3: volume envelopes for the two pulse channels.
            private void Envelope86A3()
            {
                if (_x >= 2) return;
                int y = this[0x7AC + _x];
                if (y == 0) return;
                this[0] = this[0x7A8 + _x];
                this[1] = this[0x7AA + _x];
                bool jumpTo871A = false;
                if (y >= 0x80)                                                  // 86F4
                {
                    y &= 0x7F;
                    int a = Indirect(0, y);
                    int s = a + this[0x7A6 + _x];
                    if (a >= 0x80)
                    {
                        if (s >= 0x100) this[0x7A6 + _x] = (byte)s;             // 8715 with carry set -> 8738
                        else { this[0x7A6 + _x] = 0; this[0x7AC + _x] = 0; }
                    }
                    else if (s < 0x100) { this[0x7A6 + _x] = (byte)s; jumpTo871A = true; }   // 8715, carry clear -> 871A
                    else { this[0x7A6 + _x] = 0xFF; this[0x7AC + _x] = 0; }
                }
                else if (y == 2)                                                // 86D6
                {
                    y--;
                    byte a = Indirect(0, y);
                    if (a < this[0x7A6 + _x]) this[0x7A6 + _x] = a;
                    y++;
                    this[0x7AC + _x] = (byte)(y | 0x80);
                }
                else if (y == 1)                                                // 86EA
                {
                    this[0x7A6 + _x] = Indirect(0, 0);
                    y = 3;
                    jumpTo871A = true;
                }
                else                                                            // 86C4
                {
                    this[0x7A6 + _x] = (byte)(Indirect(0, y) + this[0x7A6 + _x]);
                    if (--this[0x7AE + _x] == 0) { y += 2; jumpTo871A = true; }
                }
                if (jumpTo871A)                                                 // 871A
                {
                    this[0x7AC + _x] = (byte)y;
                    y++;
                    this[0x7AE + _x] = Indirect(0, y);
                    if (this[0x7AE + _x] == 0)
                    {
                        y--;
                        if (Indirect(0, y) != 0) this[0x7AC + _x] |= 0x80;
                        else this[0x7AC + _x] = 0;
                    }
                }
                int vol = (this[0x715 + _x] & 0x04) != 0 ? this[0x78E + _x] : 0;  // 8738
                this[3] = (byte)(vol + this[0x74B + _x] + 1);
                this[2] = this[0x7A6 + _x];
                Multiply8963();
                Volume8806(this[2]);
            }
        }
    }
}
