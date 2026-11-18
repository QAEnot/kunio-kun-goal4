using System;

namespace Kunio.Game.Core
{
    /// <summary>
    /// NMIs that elapse inside a logic step (waits such as 07:D062 or 02:AE3D). Of the NMI work Core runs
    /// only the sound driver (07:C308 -> 00:8183). <see cref="ClassicMatchStep"/> opens a scope per step;
    /// outside a scope, or when the host runs no frames (replays that adopt the recorded NMI effects),
    /// <see cref="Frame"/> does nothing.
    /// </summary>
    internal static class ClassicNmi
    {
        [ThreadStatic] private static ClassicPrgRom? s_rom;
        [ThreadStatic] private static ClassicApu? s_apu;

        internal static Scope Enter(ClassicPrgRom rom, ClassicApu? apu, bool enabled)
        {
            var scope = new Scope(s_rom, s_apu);
            s_rom = enabled ? rom : null;
            s_apu = apu;
            return scope;
        }

        internal static void Frame(Span<byte> ram)
        {
            if (s_rom != null) ClassicSoundDriver.Update(ram, s_rom, s_apu);
        }

        internal readonly struct Scope : IDisposable
        {
            private readonly ClassicPrgRom? _rom;
            private readonly ClassicApu? _apu;
            internal Scope(ClassicPrgRom? rom, ClassicApu? apu) { _rom = rom; _apu = apu; }
            public void Dispose() { s_rom = _rom; s_apu = _apu; }
        }
    }
}
