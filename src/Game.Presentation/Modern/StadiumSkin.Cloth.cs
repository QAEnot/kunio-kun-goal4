using System;
using System.Collections.Generic;

namespace Kunio.Game.Presentation.Modern
{
    public sealed partial class StadiumSkin
    {
        // A separate transparent layer lets the moving edges reveal the current crowd, board
        // or paint below. Owners describe the highest fixed object at each world pixel.
        private byte[]? _pitchOverlay, _standOverlay, _pitchOwners, _standOwners;
        private readonly List<Overlay> _overlays = new List<Overlay>();
        private static readonly int[] Wave = { 0, 6, 11, 15, 16, 15, 11, 6, 0, -6, -11, -15, -16, -15, -11, -6 };

        private abstract class Overlay
        {
            public int X, Y, Width, Height, Stride;
            public byte Owner;
            public LayerClock? Clock;
            public int AnchorX, AnchorY;
            public bool Visible = true;
            public byte[] Surface = null!, Owners = null!;
            public abstract bool Advance(long frame, int goalFrame, int scorer);
            public abstract void Draw();
        }

        private sealed class Fabric : Overlay
        {
            public int Pole, Amplitude, Ticks, Cycle, Page, Phase = -1;
            public byte[][] Pages = null!;
            public int[] Seconds = null!;

            public override bool Advance(long frame, int goalFrame, int scorer)
            {
                int phase = (int)(frame / Ticks % Wave.Length);
                int time = (int)(frame / 60 % Cycle), page = 0;
                while (time >= Seconds[page]) time -= Seconds[page++];
                if (Phase == phase && Page == page) return false;
                Phase = phase;
                Page = page;
                return true;
            }

            public override void Draw()
            {
                int span = Width - Pole - 1;
                int body = Pole > 0 ? Height * 2 / 3 : Height - 2 * Amplitude;
                var source = Pages[Page];
                for (int x = 0; x < Width; x++)
                {
                    bool mast = x < Pole;
                    int u = x - Pole;
                    // Free end grows in amplitude. A banner stays tied at both ends.
                    int strength = Pole > 0 ? (Amplitude * u + span / 2) / span :
                        (int)((4L * Amplitude * u * (span - u) + span * span / 2) / (span * span));
                    int bend = Wave[(u * 20 / span - Phase) & 15] * strength;
                    int offset = mast ? 0 : Amplitude + (bend + (bend < 0 ? -8 : 8)) / 16;
                    int dest = (Y + offset) * Stride + X + x;
                    int rows = mast ? Height : body;
                    for (int y = 0; y < rows; y++, dest += Stride)
                    {
                        if (Owners[dest] > Owner) continue;
                        // Map both borders exactly, including the bottom seam of a banner.
                        int sy = Pole > 0 ? y : (y * (Height - 1) + (body - 1) / 2) / (body - 1);
                        Surface[dest] = source[sy * Width + x];
                    }
                }
            }
        }

        // Register in back-to-front order, after the fixed ownership maps have been built.
        public void AddCloth(bool stands, int x, int y, int width, int height, byte[] owners, byte owner,
            bool flag, int amplitude, int ticks, int[] seconds, Func<int, byte[]> render)
        {
            int stride = stands ? StandWidth : FieldLayer.Width;
            int length = stands ? StandSize : PitchSize;
            if (width < 8 || height < 8 || x < 0 || y < 0 || x > stride - width || y > length / stride - height ||
                owners.Length != length || owner == 0 || amplitude < 1 || amplitude > 12 || ticks < 1 || ticks > 12 ||
                seconds.Length == 0 || seconds.Length > 12 || (flag && seconds.Length != 1))
                throw new ArgumentException("Invalid cloth");
            int limit = flag ? (height - height * 2 / 3) / 2 : height / 4;
            var fabric = new Fabric
            {
                X = x, Y = y, Width = width, Height = height, Stride = stride, Owner = owner,
                Pole = flag ? (width < 32 ? 1 : width / 32) : 0, Ticks = ticks,
                Amplitude = amplitude < limit ? amplitude : limit,
                Seconds = (int[])seconds.Clone(), Pages = new byte[seconds.Length][]
            };
            for (int i = 0; i < seconds.Length; i++)
            {
                if (seconds[i] < 1 || seconds[i] > 60) throw new ArgumentException("Invalid slide duration");
                fabric.Cycle += seconds[i];
                fabric.Pages[i] = Copy(render(i), width * height);
            }
            RegisterOverlay(fabric, stands, owners);
        }

        private void RegisterOverlay(Overlay element, bool stands, byte[] owners)
        {
            int length = owners.Length;
            if (stands)
            {
                element.Surface = _standOverlay ??= new byte[length];
                element.Owners = _standOwners ??= (byte[])owners.Clone();
            }
            else
            {
                element.Surface = _pitchOverlay ??= new byte[length];
                element.Owners = _pitchOwners ??= (byte[])owners.Clone();
            }
            _overlays.Add(element);
        }

        public bool ShowCloth(long frame) => ShowDecorations(frame, -1, -1);

        public bool ShowDecorations(long frame, int goalFrame, int scorer, Reaction reaction = Reaction.Idle, long reactionFrame = 0)
        {
            if (frame < 0) throw new ArgumentOutOfRangeException(nameof(frame));
            bool changed = false;
            DrumStrike = false;
            foreach (var element in _overlays)
            {
                long local = frame;
                int goal = goalFrame;
                if (element.Clock != null)
                {
                    var trigger = goalFrame >= 0 ? (scorer == 1 ? Activation.AwayGoal : Activation.HomeGoal) :
                        reaction == Reaction.Miss ? Activation.Miss : reaction == Reaction.Victory ? Activation.Victory : Activation.Always;
                    int elapsed = goalFrame >= 0 ? goalFrame : reactionFrame >= 0 && reactionFrame < 120 ? (int)reactionFrame : -1;
                    var sample = element.Clock(frame, trigger, elapsed);
                    if (sample == null)
                    {
                        changed |= element.Visible;
                        element.Visible = false;
                        continue;
                    }
                    var pose = sample.Value;
                    local = pose.Tick;
                    int x = Bound(element.AnchorX, pose.X, element.Stride - element.Width);
                    int y = Bound(element.AnchorY, pose.Y, element.Surface.Length / element.Stride - element.Height);
                    changed |= !element.Visible || element.X != x || element.Y != y;
                    element.Visible = true;
                    element.X = x;
                    element.Y = y;
                    if (element is MovingFans fans) fans.Current = reaction;
                    if (element is Effect timed && timed.GoalOnly) goal = pose.Tick % 120;
                }
                if (element is AnimationOverlay clip)
                {
                    bool show = (clip.Trigger == Activation.Miss && reaction == Reaction.Miss) ||
                        (clip.Trigger == Activation.Victory && reaction == Reaction.Victory);
                    clip.EventFrame = show ? reactionFrame : -1;
                }
                changed |= element.Advance(local, goal, scorer);
                if (element is Effect effect && effect.Strike) DrumStrike = true;
            }
            if (!changed) return false;
            if (_pitchOverlay != null)
            {
                FieldVersion++;
                Array.Clear(_pitchOverlay, 0, _pitchOverlay.Length);
            }
            if (_standOverlay != null) Array.Clear(_standOverlay, 0, _standOverlay.Length);
            foreach (var element in _overlays) if (element.Visible) element.Draw();
            return true;
        }
    }
}
