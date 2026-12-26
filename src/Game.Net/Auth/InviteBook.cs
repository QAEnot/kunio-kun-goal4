using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace Kunio.Game.Net.Authentication
{
    // One room. Lookups run on DTLS workers. Redemption runs only after proof and capacity checks.
    internal sealed class InviteBook
    {
        private sealed class Pass
        {
            internal RoomKey Key = null!;
            internal long Until;
            internal int Remaining;
            internal bool Watch;
            internal object Owner = null!;
        }

        private readonly Dictionary<string, Pass> _passes = new Dictionary<string, Pass>();
        private readonly Func<long> _now;
        internal InviteBook(Func<long> now) => _now = now;

        internal string? Issue(object owner, int minutes, int uses, bool watch)
        {
            if (minutes < 1 || minutes > 1440 || uses < 0 || uses > 64) return null;
            lock (_passes)
            {
                Remove(null);
                if (_passes.Count >= 256) return null;
                int count = 0;
                foreach (var p in _passes.Values)
                    if (p.Owner == owner && ++count >= 16) return null;
                byte[] bytes = new byte[24];
                RandomNumberGenerator.Fill(bytes);
                string text = Convert.ToBase64String(bytes).Replace('+', '-').Replace('/', '_');
                var key = RoomKey.ForInvitation(text);
                if (_passes.ContainsKey(key.TicketId!)) return null;
                _passes.Add(key.TicketId!, new Pass { Key = key, Owner = owner, Until = _now() + minutes * 60000L,
                    Remaining = uses, Watch = watch });
                return text;
            }
        }

        internal void Remove(object? owner, bool all = false)
        {
            lock (_passes)
            {
                var old = new List<string>();
                foreach (var pair in _passes)
                    if (all || pair.Value.Until <= _now() || pair.Value.Owner == owner) old.Add(pair.Key);
                foreach (string id in old) _passes.Remove(id);
            }
        }

        internal RoomKey? Lookup(string id)
        {
            lock (_passes) return _passes.TryGetValue(id, out var pass) && pass.Until > _now() ? pass.Key : null;
        }

        internal bool Redeem(RoomKey key, bool consume, out bool watch)
        {
            watch = false;
            lock (_passes)
            {
                if (key.TicketId == null || !_passes.TryGetValue(key.TicketId, out var pass) ||
                    pass.Key != key || pass.Until <= _now()) return false;
                watch = pass.Watch;
                if (consume && pass.Remaining > 0 && --pass.Remaining == 0) _passes.Remove(key.TicketId);
                return true;
            }
        }
    }
}
