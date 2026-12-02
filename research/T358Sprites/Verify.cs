using Kunio.Nes.Oracle.T358;

namespace Kunio.Research.T358Sprites;

/// <summary>
/// Random play; every 25 frames the tiles the uploader copied for each object are compared with the static model, using the frame
/// number read at upload time (bank $20 $904E; $7B60 can change later in the same frame). P = player, K = goalkeeper, B = ball.
/// </summary>
public static class Verify
{
    public static bool Run(byte[] rom, int team0, int team1, int frames)
    {
        var m = new T358Machine(rom) { LatchedOuter = true };
        var d = new T358SpriteData(rom);
        long start = T358Menus.ToMatch(m, team0, team1);
        uint seed = 777;
        var uploaded = new int[13]; var uploadedType = new int[13];
        Array.Fill(uploaded, -1);
        m.OnStep = mm =>
        {
            // bank $20 $9048: past the "nothing to draw" checks of object Y; the record of $7B60,Y is uploaded now.
            if (mm.Cpu.PC == 0x904E && mm.PrgBank(0) == 0x20 && mm.Cpu.Y < 13) { uploaded[mm.Cpu.Y] = mm.Wram[0x1B60 + mm.Cpu.Y]; uploadedType[mm.Cpu.Y] = mm.Wram[0x1B50 + mm.Cpu.Y]; }
        };
        int ok = 0, bad = 0;
        var seen = new SortedSet<string>();
        for (int f = 0; f < frames; f++)
        {
            seed = seed * 1103515245 + 12345;
            int phase = f % 40;
            m.Pads[0] = (byte)(phase < 20 ? (seed >> 16 & 0xF0) | (phase % 10 < 3 ? (seed >> 24 & 3) : 0) : 0);
            seed = seed * 1103515245 + 12345;
            m.Pads[1] = (byte)(phase >= 20 ? (seed >> 16 & 0xF0) | (phase % 10 < 3 ? (seed >> 24 & 3) : 0) : 0);
            bool check = f % 25 == 0;
            if (check) Array.Fill(uploaded, -1);
            m.RunFrame();
            if (!check) continue;
            for (int obj = 0; obj <= 12; obj++)
            {
                int type = uploadedType[obj], frame = uploaded[obj];
                if (frame < 0 || type > 1) continue;
                if (type == 1 && m.Ram[0x525] != 0) continue;                 // alternate ball path (super $1E), not modelled here
                var record = type == 0 ? d.PlayerFrame(frame) : d.BallFrame(frame);
                if (record == null) { Console.WriteLine($"f{f} obj {obj} type {type} frame {frame:X2}: no record"); bad++; continue; }
                int side = obj & 1, team = m.Ram[0x52C + side], character = m.Ram[0x532 + obj];
                bool same = record.All(p => d.Tile(type == 0 ? d.PlayerTileOffset(team, character, frame, p.Tile, obj >= 10) : d.BallTileOffset(frame, p.Tile, false))
                    .SequenceEqual(m.ExtraPpu.AsSpan(d.UploadAddress(obj, p.Slot), 32)));
                if (same) { ok++; seen.Add($"{(type == 0 ? (obj >= 10 ? "K" : "P") : "B")}{frame:X2}"); }
                else { bad++; if (bad < 10) Console.WriteLine($"f{f} obj {obj} type {type} frame {frame:X2} super {m.Ram[0x50F]:X2}: differs"); }
            }
        }
        Console.WriteLine($"teams {team0}/{team1}: {ok} objects equal, {bad} differ; frames seen: {string.Join(" ", seen)}");
        return bad == 0;
    }
}
