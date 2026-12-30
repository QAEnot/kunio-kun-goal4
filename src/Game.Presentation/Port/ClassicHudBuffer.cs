using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Port
{
    public static class ClassicHudBuffer
    {
        /// <summary>07:F3A5: queue two HUD tiles or advance the stage-seven frame timer.</summary>
        public static void Run(Span<byte> ram)
        {
            ClassicRam.Validate(ram);
            ClassicFieldUploads.QueueHud(ram);
        }
    }
}
