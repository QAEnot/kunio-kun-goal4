using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// Receives the moments at which the console's PPU-facing code runs, so a renderer can reproduce
    /// them (Game.Presentation). Both calls get the RAM <b>before</b> the RAM effects of that code
    /// (the upload queues are still full).
    /// </summary>
    public interface IClassicFrameSink
    {
        /// <summary>
        /// One NMI (one displayed frame): one of the frames a logic step waits for (07:C4C3), or one full
        /// NMI that a wait inside the step lets pass.
        /// </summary>
        void Nmi(Span<byte> ram);

        /// <summary>
        /// One NMI of the waiting kind (07:ECA9 sets <c>$4F</c> = 0, so the handler takes 07:FBCB): a frame passes,
        /// but the NMI does no PPU, OAM or sound work.
        /// </summary>
        void WaitNmi(Span<byte> ram);

        /// <summary>
        /// 07:EFAD called directly by the main code (vector 07:C06B, e.g. the half-time menus with
        /// rendering off): VRAM writes without a frame.
        /// </summary>
        void VramUpload(Span<byte> ram);

        /// <summary>
        /// 07:E828 (full-screen loader) is entered with screen <paramref name="screen"/>; called before its RAM effects.
        /// Core models only those effects (<see cref="ClassicScreenLoad"/>); the PPU writes are the presentation's.
        /// </summary>
        void ScreenLoad(Span<byte> ram, byte screen) { }

        /// <summary>
        /// A routine whose only output is PPU writes is entered (source bank and address, e.g. 01:B55C scoreboard);
        /// called before Core applies its RAM effects. Core does not model the PPU writes.
        /// </summary>
        void PpuRoutine(Span<byte> ram, int sourceBank, ushort routine) { }
    }

    /// <summary>
    /// NMIs that elapse inside a logic step (waits such as 07:D062 or 02:AE3D) and the frame sink.
    /// Of the NMI work Core runs only the sound driver (07:C308 -> 00:8183). <see cref="ClassicMatchStep"/>
    /// opens a scope per step. Outside a scope, or when the host runs no frames (replays that adopt the
    /// recorded NMI effects), the sound driver does not run. The sink, when one is passed to the scope,
    /// is called once per NMI and once per direct 07:EFAD call, in the original order:
    /// <list type="bullet">
    /// <item><see cref="Frame"/>: an NMI wait (sink, then the full frame's weather, then the sound driver);</item>
    /// <item><see cref="FlushWait"/>: an NMI wait that Core models by the queue flush only (sink, then the flush's
    /// RAM effects; no sound driver: existing behaviour of 05:930D and 05:ACFC);</item>
    /// <item><see cref="FlushFrame"/>: an NMI wait whose queue flush and sound frame are both modelled (07:D187);</item>
    /// <item><see cref="ClassicVramFlush.Run"/>: a direct 07:EFAD call (sink <c>VramUpload</c>, then the RAM effects);</item>
    /// <item><see cref="ClassicScreenLoad.WaitForNmi"/>: the wait-kind NMI of 07:ECA9 (sink <c>WaitNmi</c>, then <c>$4C</c> bit 7 clear).</item>
    /// </list>
    /// </summary>
    internal static class ClassicNmi
    {
        [ThreadStatic] private static ClassicPrgRom? s_rom;
        [ThreadStatic] private static ClassicApu? s_apu;
        [ThreadStatic] private static IClassicFrameSink? s_sink;

        /// <summary>The APU of the current step (null outside a step or without sound output): the main code's sound
        /// requests (07:C2E4 -> 00:8006) write to it too (E4.11).</summary>
        internal static ClassicApu? Apu => s_apu;

        internal static Scope Enter(ClassicPrgRom rom, ClassicApu? apu, bool enabled) => Enter(rom, apu, enabled, null);

        internal static Scope Enter(ClassicPrgRom rom, ClassicApu? apu, bool enabled, IClassicFrameSink? sink)
        {
            var scope = new Scope(s_rom, s_apu, s_sink);
            s_rom = enabled ? rom : null;
            s_apu = apu;
            s_sink = sink;
            return scope;
        }

        /// <summary>One NMI that a wait inside the step lets pass: the sink, then the sound driver.</summary>
        internal static void Frame(Span<byte> ram)
        {
            s_sink?.Nmi(ram);
            if (s_rom != null) Weather(ram, s_rom);
            Sound(ram);
        }

        /// <summary>An NMI wait modelled by the queue flush only (05:930D, 05:ACFC).</summary>
        internal static void FlushWait(Span<byte> ram)
        {
            s_sink?.Nmi(ram);
            ClassicVramFlush.Effects(ram);
            if (s_rom != null) Weather(ram, s_rom);
        }

        /// <summary>An NMI wait whose queue flush and sound frame are modelled (07:D187).</summary>
        internal static void FlushFrame(Span<byte> ram)
        {
            s_sink?.Nmi(ram);
            ClassicVramFlush.Effects(ram);
            if (s_rom != null) Weather(ram, s_rom);
            Sound(ram);
        }

        /// <summary>The frames a logic step waits for at its end (07:C4C3).</summary>
        internal static void StepFrames(Span<byte> ram, ClassicPrgRom rom, ClassicApu? apu, int frames,
            Flow.GoalReplay? capture, bool headless, bool shortened)
        {
            for (int i = 0; i < frames; i++)
            {
                s_sink?.Nmi(ram);
                // 07:EFD4 and E38.b. A shortened field step completes the remaining uploads
                // on its final frame. A drawing host already does this through the NMI sink.
                if (headless) ClassicHeadlessHost.FieldUpload(ram, i, shortened && i == frames - 1);
                capture?.Recorded();
                Weather(ram, rom);
                ClassicSoundDriver.Update(ram, rom, apu);
            }
        }

        /// <summary>A wait-kind NMI (07:ECA9 → 07:FBCB): the sink only (the caller applies the RAM effects).</summary>
        internal static void WaitVariant(Span<byte> ram) => s_sink?.WaitNmi(ram);

        /// <summary>07:E828 entered: the sink only (the caller applies the RAM effects).</summary>
        internal static void ScreenLoad(Span<byte> ram, byte screen) => s_sink?.ScreenLoad(ram, screen);

        /// <summary>A PPU-only routine entered: the sink only (the caller applies the RAM effects).</summary>
        internal static void PpuRoutine(Span<byte> ram, int sourceBank, ushort routine) => s_sink?.PpuRoutine(ram, sourceBank, routine);

        /// <summary>07:EE9A (MMC3 R2..R5 := <c>$05B8..$05BB</c>, sprite CHR banks) called by ported screen code: the sink
        /// (<c>PpuRoutine(ram, 7, 0xEE9A)</c>), then the only RAM effect, the bank-select shadow <c>$4E</c> = 5.</summary>
        internal static void SpriteBanks(Span<byte> ram)
        {
            var cpu = ClassicImage.From(ram);
            s_sink?.PpuRoutine(ram, 7, 0xEE9A);
            cpu.BankSelect = 5;
        }

        /// <summary>A direct 07:EFAD call: the sink only (the caller applies the RAM effects).</summary>
        internal static void Upload(Span<byte> ram) => s_sink?.VramUpload(ram);

        /// <summary>
        /// The weather routines of the full NMI (07:FC3D, taken when <c>$4F</c> has bits 7 and 6 set): D993, D891, DB78,
        /// DA81, DCB1 at FCAF..FCBB, before the sound driver (FCBE). RAM only; the simulation reads their effects
        /// (the selector <c>$0466</c>: ball collision 06:B2C4, tornado pull 06:B396). E1.9.a.
        /// </summary>
        internal static void Weather(Span<byte> ram, ClassicPrgRom rom)
        {
            var cpu = ClassicImage.From(ram);
            if ((cpu.InterruptFlags & 0xC0) != 0xC0) return;                            // FBBB-FBC8: FBDF has no weather
            ClassicWeatherA.D993(ram, rom);
            ClassicWeatherA.D891(ram, rom);
            ClassicWeatherB.DB78(ram, rom);
            ClassicWeatherC.DA81(ram);
            ClassicWeatherD.DCB1(ram, rom);
        }

        private static void Sound(Span<byte> ram)
        {
            if (s_rom != null) ClassicSoundDriver.Update(ram, s_rom, s_apu);
        }

        internal readonly struct Scope : IDisposable
        {
            private readonly ClassicPrgRom? _rom;
            private readonly ClassicApu? _apu;
            private readonly IClassicFrameSink? _sink;
            internal Scope(ClassicPrgRom? rom, ClassicApu? apu, IClassicFrameSink? sink) { _rom = rom; _apu = apu; _sink = sink; }
            public void Dispose() { s_rom = _rom; s_apu = _apu; s_sink = _sink; }
        }
    }
}
