namespace Kunio.Game.Presentation
{
    /// <summary>
    /// Game.Presentation turns Game.Core state into what the NES would show: a port of the
    /// original's per-frame presentation code (NMI uploads, sprites → OAM) producing a PPU state,
    /// and a software PPU that renders it to a 256×240 frame. It contains no game logic and no
    /// engine dependency; Unity only copies the frame into a texture.
    /// </summary>
    public static class PresentationInfo
    {
        public const int ScreenWidth = 256;
        public const int ScreenHeight = 240;
    }
}
