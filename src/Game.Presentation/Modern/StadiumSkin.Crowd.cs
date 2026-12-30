using System;
using System.Collections.Generic;
using Kunio.Game.Core;

namespace Kunio.Game.Presentation.Modern
{
    public sealed partial class StadiumSkin
    {
        public enum Reaction { Idle, Goal, Miss, Victory, Loss }

        // Copy only the 12 x 14 source poses, never a full layer per frame. The owner map
        // excludes pixels covered by later objects. A phase is redrawn only when its pose changes.
        private sealed class Phase
        {
            public readonly List<(int Destination, int Source)> Pixels = new List<(int, int)>();
            public byte[]? Last;
        }

        private sealed class Section
        {
            public byte[] Layer = null!;
            public int Side;
            public Phase[] Groups = null!;
            public readonly byte[][][] Timeline = new byte[5][][];
        }

        private readonly List<Section> _sections = new List<Section>();
        private bool _movingCrowd;
        public bool HasCrowd => _movingCrowd || _sections.Count != 0;
        public bool HasReactions => HasCrowd || _hasEffects;
        private int _goalFrame = -1;
        private bool _onGoalScreen;
        private long _crowdClock;
        private int _shot = -1, _eventSide = -1, _remaining;
        private Reaction _event;

        public void AddCrowd(bool stands, int x, int y, int width, int height, byte[] owners, byte owner,
            int side, bool wave, int[][] durations, Func<int, int, byte[]> sprite, bool moving = false)
        {
            int stride = stands ? StandWidth : FieldLayer.Width;
            byte[] layer = stands ? _stands : _field;
            if (width <= 0 || height <= 0 || x < 0 || y < 0 || x > stride - width || y > layer.Length / stride - height ||
                owners.Length != layer.Length || owner == 0 || (uint)side > 1 || durations.Length != 5)
                throw new ArgumentException("Invalid crowd section");
            var section = new Section { Side = side, Layer = layer, Groups = new Phase[wave ? 8 : 1] };
            for (int i = 0; i < section.Groups.Length; i++) section.Groups[i] = new Phase();
            for (int j = 0; !moving && j < height; j++)
            for (int i = 0; i < width; i++)
            {
                int dest = (y + j) * stride + x + i;
                if (owners[dest] != owner) continue;
                int row = j / 14, u = i + (row & 1) * 6, column = u / 12;
                int source = ((column + row) & 1) * 168 + (j % 14) * 12 + u % 12;
                section.Groups[column % section.Groups.Length].Pixels.Add((dest, source));
            }
            for (int r = 0; r < 5; r++)
            {
                var clip = durations[r];
                if (clip.Length < 1 || clip.Length > 12) throw new ArgumentException("Invalid crowd sequence");
                var ticks = new List<byte[]>();
                for (int f = 0; f < clip.Length; f++)
                {
                    if (clip[f] < 2 || clip[f] > 60) throw new ArgumentException("Invalid frame duration");
                    byte[] pixels = Copy(sprite(r, f), 336);
                    if (Array.IndexOf(pixels, (byte)0) >= 0) throw new ArgumentException("Incomplete fan sprite");
                    for (int k = 0; k < clip[f]; k++) ticks.Add(pixels);
                }
                section.Timeline[r] = ticks.ToArray();
            }
            if (moving)
            {
                RegisterOverlay(new MovingFans { X = x, Y = y, Width = width, Height = height, Owner = owner,
                    Stride = stride, Data = section }, stands, owners);
                _movingCrowd = true;
            }
            else _sections.Add(section);
        }

        private static Reaction Response(int supported, Reaction reaction, int side) => supported == side ? reaction : reaction switch
        {
            Reaction.Victory => Reaction.Loss,
            Reaction.Goal => Reaction.Loss,
            Reaction.Loss => Reaction.Victory,
            Reaction.Miss => Reaction.Goal,
            _ => Reaction.Idle
        };

        public bool ShowCrowd(Reaction reaction, int side, long frame, bool still = false)
        {
            if ((uint)reaction > 4 || (uint)side > 1 || frame < 0) throw new ArgumentOutOfRangeException();
            bool changed = false;
            foreach (var section in _sections)
            {
                var response = Response(section.Side, reaction, side);
                byte[][] clip = section.Timeline[(int)response];
                for (int i = 0; i < section.Groups.Length; i++)
                {
                    var group = section.Groups[i];
                    int tick = (int)(frame % clip.Length);
                    if (!still) tick = (tick + clip.Length - i * clip.Length / 8) % clip.Length;
                    var pixels = clip[tick];
                    if (group.Last == pixels) continue;
                    changed = true;
                    group.Last = pixels;
                    if (section.Layer == _field && group.Pixels.Count != 0) FieldVersion++;
                    foreach (var p in group.Pixels) section.Layer[p.Destination] = pixels[p.Source];
                }
            }
            return changed;
        }

        // Consume the same post-step facts as commentary and the referee. No simulation writes.
        public void ObserveCrowd(ReadOnlySpan<byte> ram, IReadOnlyList<MatchFact> facts)
        {
            if (!HasReactions) return;
            for (int i = 0; i < facts.Count; i++)
            {
                var fact = facts[i];
                switch (fact.Action)
                {
                    case MatchAction.PassShot:
                    case MatchAction.Shot:
                        _shot = fact.Player & 1;
                        break;
                    case MatchAction.Goal:
                        React(Reaction.Goal, fact.Detail & 1);
                        break;
                    case MatchAction.Frame:
                    case MatchAction.GoalKick:
                    case MatchAction.ThrowIn:
                    case MatchAction.Corner:
                        if (_shot >= 0) React(Reaction.Miss, _shot);
                        break;
                    case MatchAction.Contact:
                    case MatchAction.Pass:
                    case MatchAction.ShootoutKick:
                    case MatchAction.FreeKickFoul:
                    case MatchAction.PenaltyFoul:
                        _shot = -1;
                        break;
                }
            }
            if (_shot < 0) return;
            // MatchReferee.Record also settles a stopped, loose ball as a miss.
            var image = new ClassicImageReader(ram);
            var ball = image.Ball;
            if (image.Subscreen == 2 && image.MatchFlags == 0 && ((ball.Movement & 0x7F) == 1 || (ball.Movement & 0x7F) == 7) &&
                (ball.VelocityX | ball.VelocityY) == 0) React(Reaction.Miss, _shot);
            if (image.Subscreen != 1 && image.Subscreen != 2 && image.Subscreen != 6) _shot = -1;
        }

        private void React(Reaction reaction, int side)
        {
            _event = reaction;
            _shot = -1;
            _eventSide = side;
            _remaining = 120;
            _crowdClock = 0;
        }

        internal void TickCrowd(ReadOnlySpan<byte> ram)
        {
            if (!HasReactions) return;
            var image = new ClassicMatchState(ram);
            int scene = image.Screen == 0 ? image.Subscreen : -1;
            if (scene == 5)
            {
                // ClassicBallBounds.Goal marks the scoring side. Holds across the goal cutaway.
                if (_event != Reaction.Goal) React(Reaction.Goal, (image.LeftFlags & 1) != 0 ? 0 : 1);
                _remaining = 1;
            }
            else if (scene == 10 && image.LeftBcd != image.RightBcd)
            {
                int winner = image.LeftBcd > image.RightBcd ? 0 : 1;
                if (_event != Reaction.Victory || _eventSide != winner) React(Reaction.Victory, winner);
                _remaining = 1;
            }
            else if (scene == 8 || scene == 12 || _remaining == 0 || _event == Reaction.Victory)
            {
                _event = Reaction.Idle;
                _eventSide = 0;
                _remaining = 0;
            }
            else _remaining--;
            // The score cutaway follows the field celebration. Restart the burst there so
            // it is still visible when the camera actually reaches the stands.
            if (_event != Reaction.Goal) _goalFrame = -1;
            else if ((scene == 5 && !_onGoalScreen) || _crowdClock == 0) _goalFrame = 0;
            else if (_goalFrame < 120) _goalFrame++;
            _onGoalScreen = scene == 5;
            ShowCrowd(_event, _eventSide, _crowdClock++);
        }
    }
}
