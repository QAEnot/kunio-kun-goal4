namespace Kunio.Nes.Oracle.T358;

/// <summary>
/// E12.f: drives <see cref="T358Machine"/> from power-on into a match (the E12.b schedule, adaptive on $58/$59): Start, A through the
/// main menu, A of both captains on the team screen (02/85), A through the settings (02/86) and the presentation (02/83), Start of
/// both on 02/84.
/// </summary>
public static class T358Menus
{
    public const byte A = 1, Start = 8;

    /// <summary>
    /// Runs until the match runs ($58/$59 = 00/00 after 02/84); returns the frame. With teams, writes the T358 ids to $052C/$052D on
    /// the settings screen (02/86), before the presentation loads the teams: a configured experiment, not a menu path.
    /// </summary>
    public static long ToMatch(T358Machine m, int team0 = -1, int team1 = -1, int limit = 8000)
    {
        bool seen84 = false, poked = false;
        while (m.Frames < limit)
        {
            long f = m.Frames;
            int screen = m.Ram[0x58] << 8 | m.Ram[0x59];
            m.Pads[0] = m.Pads[1] = 0;
            if (screen == 0x0286 && !poked && team0 >= 0) { m.Poke(0x52C, (byte)team0); m.Poke(0x52D, (byte)team1); poked = true; }
            bool press = f % 60 < 6;
            if (f is >= 350 and < 356 || f is >= 450 and < 456) m.Pads[0] = Start;
            else if (screen == 0x0281 && f >= 560 && press) m.Pads[0] = A;
            else if (screen == 0x0285 && press) m.Pads[0] = m.Pads[1] = A;
            else if (screen == 0x0286 && press) m.Pads[0] = A;
            else if (screen == 0x0283 && press) m.Pads[0] = m.Pads[1] = A;
            else if (screen == 0x0284) { seen84 = true; if (press) m.Pads[0] = m.Pads[1] = Start; }
            else if (seen84 && screen == 0x0000) return f;
            m.RunFrame();
        }
        throw new InvalidOperationException($"no match by frame {limit}: $58/$59 = {m.Ram[0x58]:X2}/{m.Ram[0x59]:X2}");
    }
}
