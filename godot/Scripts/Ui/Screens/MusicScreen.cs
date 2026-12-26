using System;
using System.Linq;
using Kunio.Client.Audio;
using System.Collections.Generic;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Sprites;

namespace Kunio.Client.Ui.Screens;

/// <summary>Shared, pad-driven music browser. Row zero draws from the active category.</summary>
public sealed class MusicScreen : UiScreen
{
    /// <summary>E18.n: the cheerleader's frames (type 7) and their lengths in frames, the hack's 100-frame cycle from the screen's first
    /// frame (emulator probe of object 0 on 02/8B).</summary>
    public static readonly (int Frame, int Length)[] Cheer =
    {
        (0, 16), (5, 2), (4, 3), (3, 4), (1, 16), (3, 4), (4, 3), (5, 2),
        (2, 16), (5, 2), (4, 3), (3, 4), (1, 16), (3, 4), (4, 3), (5, 2),
    };

    private readonly List<(string Name, List<Song> Songs)> _groups = new();
    private readonly bool _remember;
    private int _group;
    internal int Group => _group;

    internal void Follow(int group, int row)
    {
        // A teammate may have different local albums or favourites.
        if (group >= _groups.Count || row > _groups[group].Songs.Count) return;
        _group = group;
        Row = row;
    }
    private List<Song> Songs => _groups[_group].Songs;
    private static bool Eligible(Song song) => song.Track?.Random != false;
    public int Row { get; private set; }
    public long Frame { get; set; } = 1;
    public Song? Current => Row == 0 ? null : Songs[Row - 1];
    public event Action<Song?>? Preview;
    public event Action<Song>? Chosen;
    public event Action? Closed;

    public MusicScreen(Strings text, bool t358, int pad, bool remember = true) : base(text)
    {
        if (pad < 0 || pad >= PadBindings.Pads) throw new ArgumentOutOfRangeException(nameof(pad));
        Owners = 1 << pad;
        _remember = remember;
        var all = Soundtrack.Songs(text, t358).Where(s => s.Track?.Visible != false).ToList();
        _groups.Add((text["music.all"], all));
        _groups.Add((text["music.original"], all.Where(s => s.Track == null && s.Tune < 0x51).ToList()));
        if (t358) _groups.Add(("T358", all.Where(s => s.Tune >= 0x51).ToList()));
        var custom = all.Where(s => s.Track != null).ToList();
        if (custom.Count > 0) _groups.Add((text["music.custom"], custom));
        _groups.Add((text["music.favorites"], all.Where(s => Soundtrack.Preferences.Stars.Contains(s.Key)).ToList()));
        foreach (var album in custom.GroupBy(s => s.Track!.Album).Where(g => g.Key.Length > 0))
            _groups.Add((album.Key, album.ToList()));
        if (remember) Row = 1 + all.FindIndex(s => s.Key == Soundtrack.Preferences.Last);
        Init();
    }

    /// <summary>E18.n: the cheerleader, the hack's object 0 at (48, 88): type 7, colour block <see cref="T358SpriteImage.CheerleaderBlock"/>
    /// over the menu kit of side 0.</summary>
    private sealed class Cheerleader : UiElement
    {
        private readonly MusicScreen _s;
        public Cheerleader(MusicScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused) =>
            canvas.Objects.Add(new UiObject(T358SpriteImage.VictoryType, CheerFrame(_s.Frame), 40, 130, Kit: T358SpriteImage.MenuKits[0],
                Block: T358SpriteImage.CheerleaderBlock));
    }

    public static int CheerFrame(long frame)
    {
        long t = (frame - 1) % 100;
        if (t < 0) t += 100;
        foreach ((int f, int length) in Cheer)
        {
            if (t < length) return f;
            t -= length;
        }
        return 0;
    }

    protected override void Build()
    {
        Elements.Add(new UiHeader(Text["music.title"]) { Y = 8, X = 8 });
        Elements.Add(new Cheerleader(this));
        Elements.Add(new Lists(this));
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & PadBits.B) != 0) { Closed?.Invoke(); return true; }
        if ((pressed & (PadBits.A | PadBits.Start)) != 0)
        {
            Song? chosen = Current;
            if (chosen == null)
            {
                var pool = Songs.Where(Eligible).ToArray();
                if (pool.Length > 0) chosen = pool[Random.Shared.Next(pool.Length)];
            }
            if (chosen == null) return true;
            if (_remember) { Soundtrack.Preferences.Last = chosen.Key; Soundtrack.Save(); }
            Chosen?.Invoke(chosen);
            return true;
        }
        if ((pressed & PadBits.Select) != 0 && Current is { } song)
        {
            var stars = Soundtrack.Preferences.Stars;
            if (!stars.Add(song.Key)) stars.Remove(song.Key);
            var favorites = _groups.Find(g => g.Name == Text["music.favorites"]).Songs;
            favorites.Clear();
            favorites.AddRange(_groups[0].Songs.Where(s => stars.Contains(s.Key)));
            if (_remember) Soundtrack.Save();
            if (Songs != favorites) return true;
            Row = Math.Min(Row, Songs.Count);
        }
        else if ((pressed & (PadBits.Left | PadBits.Right)) != 0)
        {
            _group = (_group + ((pressed & PadBits.Right) != 0 ? 1 : _groups.Count - 1)) % _groups.Count;
            Row = Songs.Count == 0 ? 0 : 1;
        }
        else if ((pressed & (PadBits.Up | PadBits.Down)) != 0)
        {
            Row = (Row + ((pressed & PadBits.Down) != 0 ? 1 : Songs.Count)) % (Songs.Count + 1);
        }
        else return true;
        Preview?.Invoke(Current);
        return true;
    }

    internal override bool CanDrop(Slot from, Slot to) =>
        from.Area == Area.Track && from.Id == _group && to.Area == Area.Star && from.Index <= Songs.Count;

    internal override void Drop(Slot from, Slot to)
    {
        Row = from.Index;
        Command(PadBits.Select);
        PlaySound(ChooseSound);
    }

    private sealed class Lists(MusicScreen screen) : UiElement
    {
        private static string Fit(string value, int width)
        {
            string s = value.Replace('\n', ' ').Replace('\r', ' ');
            return s.Length <= width ? s : s[..(width - 2)] + "..";
        }

        public override void Draw(UiCanvas canvas, bool focused)
        {
            var songs = screen.Songs;
            screen.Arrows(8, 23, 240, 16);
            if (songs.Exists(Eligible)) screen.Click(76, 46, 170, 15, () => { screen.Row = 0; screen.Command(PadBits.A); });
            canvas.Centred(27, "◀  " + Fit(screen._groups[screen._group].Name, 22) + "  ▶", UiColors.Picked);
            canvas.Dots(8, 248, 40, UiColors.Other);
            canvas.Text(88, 49, screen.Text["music.random"], songs.Exists(Eligible) ? UiColors.Text : UiColors.Dim);
            if (screen.Row == 0) canvas.Marker(77, 49);
            int start = Math.Clamp(screen.Row - 5, 0, Math.Max(0, songs.Count - 8));
            for (int i = start; i < Math.Min(start + 8, songs.Count); i++)
            {
                var song = songs[i];
                int y = 68 + 15 * (i - start);
                int row = i + 1;
                screen.SlotAt(Area.Track, row, screen._group, Fit(song.Name, 19), 76, y - 3, 178, 15);
                screen.Hit(76, y - 3, 178, 15, (click, at) =>
                {
                    if (!click) return;
                    screen.Row = row;
                    screen.Command(at >= 239 ? PadBits.Select : PadBits.A);
                });
                bool selected = screen.Row == i + 1;
                if (selected) canvas.Marker(77, y);
                canvas.Text(88, y, Fit(song.Name, 19), selected ? UiColors.Picked : UiColors.Text);
                if (Soundtrack.Preferences.Stars.Contains(song.Key)) canvas.Text(242, y, "★", UiColors.Star);
            }
            screen.SlotAt(Area.Star, 0, 0, "", 3, 154, 72, 30);
            if (screen.Dragging && screen.DragSource is { Area: Area.Track } track && track.Index <= songs.Count)
            {
                bool starred = Soundtrack.Preferences.Stars.Contains(songs[track.Index - 1].Key);
                canvas.Text(35, 158, "★", UiColors.Star);
                string action = screen.Text[starred ? "drag.remove" : "drag.star"];
                canvas.Text(39 - UiCanvas.Measure(action) / 2, 171, action, UiColors.Text);
            }
            if (songs.Count == 0) canvas.Text(88, 68, screen.Text["music.empty"], UiColors.Other);
            string count = screen.Row == 0 ? songs.Count.ToString() : $"{screen.Row}/{songs.Count}";
            canvas.Centred(188, count, UiColors.Text);
            if (screen.Current is { } current)
            {
                string source = current.Track == null ? current.Tune < 0x51 ? "NES" : "T358" : "NSF";
                canvas.Text(40 - UiCanvas.Measure(source) / 2, 145, source, UiColors.Picked);
            }
            canvas.Dots(8, 248, 200, UiColors.Other);
            canvas.Centred(208, screen.Text["music.hint"], UiColors.Text);
        }
    }
}
