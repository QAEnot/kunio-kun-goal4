using System;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Modern
{
    /// <summary>Smooth draws the current step from its starting snapshot to its completed list.
    /// In Current the camera can share a pan between the last two step-entry poses.</summary>
    internal sealed class FieldMotion
    {
        private const int SpriteSlots = 19;
        private readonly byte[] _from = new byte[ClassicRam.Size];
        private readonly byte[] _to = new byte[ClassicRam.Size];
        private int _frame;
        private bool _ready;

        // Kickoff, open play (including penalties), celebration and set piece.
        // Sub-screens 0, 4 and 7 build a new scene and must never blend into it.
        public static bool OnPitch(ReadOnlySpan<byte> ram)
        {
            var image = new ClassicMatchState(ram);
            return image.Screen == 0 && (image.Subscreen == 1 || image.Subscreen == 2 ||
                image.Subscreen == 3 || image.Subscreen == 6);
        }

        public void Begin(ReadOnlySpan<byte> ram)
        {
            ram.CopyTo(_from);
            _ready = false;
        }

        public void End(ReadOnlySpan<byte> ram)
        {
            ram.CopyTo(_to);
            _frame = 0;
            _ready = true;
        }

        internal static int Blend(int target, int delta, int remaining, int count) =>
            target - (delta * remaining + (delta < 0 ? -1 : 1) * (count / 2)) / count;

        public bool Draw(Span<byte> picture, ReadOnlySpan<byte> ram, ClassicViewRule rule, bool pan = false,
            FieldPan camera = default, bool currentPose = false)
        {
            if (!_ready) return false;
            _to.AsSpan().CopyTo(picture);
            var current = new ClassicMatchState(ram);
            var from = new ClassicImageReader(_from);
            var to = new ClassicImageReader(_to);
            var editor = new ClassicMatchEditor(picture);
            int count = current.FramesPerStep;
            int remaining = count - ++_frame;
            int stadiumX = to.Camera.ProjectionX;
            var horizontal = pan
                ? FieldPan.Axis.Stadium(from.Camera.ProjectionX, stadiumX, remaining, count, out stadiumX)
                : camera.X;
            if (remaining > 0 && count <= 3)
            {
                for (int i = 0; i < SpriteSlots; i++)
                {
                    // Players, ball and markers. The weather routines own object 13.
                    var start = from.Slot(i);
                    if (i == 13 || (start.Animation & 127) == 127) continue;
                    var end = to.Slot(i);
                    int x = end.X, y = end.Y, z = end.Z;
                    int dx = (short)(x - start.X);
                    int dy = (short)(y - start.Y);
                    int dz = (short)(z - start.Z);
                    // Snap the entire object on a discontinuity, including its shadow.
                    if (dx < -32 || dx > 32 || dy < -32 || dy > 32 || dz < -32 || dz > 32) continue;
                    int px = horizontal.Position(x, dx, remaining, count, !currentPose);
                    int py = camera.Y.Position(y, dy, remaining, count, !currentPose);
                    if (currentPose && i == ClassicFieldState.BallIndex)
                    {
                        // Keep the dribble offset of this pose, including when a
                        // change of foot moves the ball against the camera.
                        int owner = new ClassicFieldState(_to).Carrier;
                        if (owner >= 0)
                        {
                            var drawn = new ClassicMatchState(picture).Object(owner);
                            px = x + (short)(drawn.X - to.Slot(owner).X);
                            py = y + (short)(drawn.Y - to.Slot(owner).Y);
                        }
                    }
                    editor.SetSpritePosition(i, px, py, currentPose ? z : Blend(z, dz, remaining, count));
                    if (currentPose)
                    {
                        // Keep the original depth list, pose and jump height. Classic
                        // and Wide read projected Y, while Fill reads the world words.
                        var slot = new ClassicImage(picture).Slot(i);
                        slot.ScreenY = unchecked((byte)(end.ScreenY + py - y));
                        slot.LiftedY = unchecked((byte)(end.LiftedY + py - y));
                    }
                }
            }

            if (currentPose) return true;

            // The new sprite list is relative to the *next* scroll ($F0). Project it onto
            // this picture's background ($EC) before applying the common view offset.
            editor.ProjectCamera(current);
            if (pan) editor.SetSpriteCameraX(stadiumX);
            ClassicSpriteVisibility.Update(picture, rule);
            return true;
        }
    }
}
