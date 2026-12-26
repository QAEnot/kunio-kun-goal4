using System;
using Kunio.Client.Input;
using Kunio.Game.Content.Text;
using Kunio.Game.Core.Flow;
using Kunio.Game.Core.Sprites;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Ui.Screens;

/// <summary>
/// E20.j: the locker room's "Форма" (not in the original or T358; developer, 2026-12-09): the team's kit from T358's kit table (E20.h),
/// four items "Футболка", "Шорты", "Футболка вратаря", "Шорты вратаря" each with a swatch of its colour, and "Назад". Up and Down move
/// with a wrap, Left and Right step the item's colour through the 16 of the table with a wrap (<see cref="Changed"/> at once); B, or A or
/// Start on "Назад", leaves (<see cref="Closed"/>). The field player and the keeper wear the kit below; a red line shows while the field
/// kit clashes with the opponent's (<see cref="Clash"/>). The swatches are canvas indices <see cref="Swatch"/>, coloured by the view.
/// </summary>
public sealed class KitScreen : UiScreen
{
    /// <summary>The items: the field shirt and shorts, the keeper's, and Back.</summary>
    public const int Items = 5, BackItem = 4;

    /// <summary>The canvas index of item 0's swatch: item i's is <c>FirstSwatch + i</c>.</summary>
    public const byte FirstSwatch = 0x50;

    private static readonly string[] Keys = { "kit.shirt", "kit.shorts", "kit.keeper_shirt", "kit.keeper_shorts", "common.back" };

    private readonly Func<byte, bool>? _clashes;
    private readonly int _team, _fieldCharacter, _keeperCharacter;

    // NES rows are 8 lines; the UI canvas starts at NES line 8.
    private static int Y(int row) => row * 8 - 8;

    /// <param name="pick">The team's kit so far.</param>
    /// <param name="clashes">Whether a field kit byte clashes with the opponent's (null: no opponent kit known).</param>
    /// <param name="team">The team (0-13) of the figures, with the characters of its field player and keeper.</param>
    public KitScreen(Strings text, int pad, KitPick pick, Func<byte, bool>? clashes = null, int team = 0, int fieldCharacter = 0,
        int keeperCharacter = TeamLineup.Goalkeeper) : base(text)
    {
        if (pad < 0 || pad >= PadBindings.Pads) throw new ArgumentOutOfRangeException(nameof(pad));
        Pick = pick;
        _clashes = clashes;
        _team = team;
        _fieldCharacter = fieldCharacter;
        _keeperCharacter = keeperCharacter;
        Owners = 1 << pad;
        Init();
    }

    /// <summary>The kit as edited so far.</summary>
    public KitPick Pick { get; private set; }

    /// <summary>The cursor's item (0-4).</summary>
    public int Item { get; private set; }

    internal void Follow(int item, KitPick pick)
    {
        if (item >= Items) return;
        Item = item;
        Pick = pick;
    }

    /// <summary>Whether the field kit clashes with the opponent's.</summary>
    public bool Clash => _clashes != null && _clashes(Pick.Field);

    /// <summary>Left or Right: the new kit.</summary>
    public event Action<KitPick>? Changed;

    /// <summary>B, or A / Start on Back.</summary>
    public event Action? Closed;

    /// <summary>The canvas index of item <paramref name="item"/>'s swatch (0-3).</summary>
    public static byte Swatch(int item) => (byte)(FirstSwatch + item);

    /// <summary>Item <paramref name="item"/>'s colour: its part (0 shirt, 1 shorts) and table index of <paramref name="pick"/>.</summary>
    public static (int Part, int Index) ColourOf(KitPick pick, int item)
    {
        byte kit = pick.For(item >= 2);
        return (item & 1) == 0 ? (0, KitPick.Shirt(kit)) : (1, KitPick.Shorts(kit));
    }

    protected override void Build()
    {
        Elements.Add(new UiHeader(Text["kit.title"]) { Y = Y(3), X = 8 });
        Elements.Add(new List(this) { Y = Y(6) });
        Elements.Add(new Figures(this));
    }

    internal override bool CanDrop(Slot from, Slot to) =>
        from.Area == Area.Kit && to.Area == Area.Kit && (from.Index ^ to.Index) == 2;

    internal override void Drop(Slot from, Slot to)
    {
        // Shirt and shorts use different colour tables. Exchange only compatible swatches.
        byte field = Pick.Field, keeper = Pick.Keeper;
        bool shirt = (from.Index & 1) == 0;
        byte a = KitPick.Of(KitPick.Shirt(shirt ? keeper : field), KitPick.Shorts(shirt ? field : keeper));
        byte b = KitPick.Of(KitPick.Shirt(shirt ? field : keeper), KitPick.Shorts(shirt ? keeper : field));
        Pick = Pick.With(false, a).With(true, b);
        Item = to.Index;
        PlaySound(ChooseSound);
        Changed?.Invoke(Pick);
    }

    protected override bool Handle(int pad, byte pressed)
    {
        if ((pressed & PadBits.B) != 0 || (pressed & (PadBits.A | PadBits.Start)) != 0 && Item == BackItem) { Closed?.Invoke(); return true; }
        if ((pressed & PadBits.Up) != 0) Item = (Item + Items - 1) % Items;
        else if ((pressed & PadBits.Down) != 0) Item = (Item + 1) % Items;
        else if ((pressed & (PadBits.Left | PadBits.Right)) != 0 && Item != BackItem)
        {
            int step = (pressed & PadBits.Right) != 0 ? 1 : -1;
            bool keeper = Item >= 2;
            byte kit = Pick.For(keeper);
            kit = (Item & 1) == 0 ? KitPick.Of(KitPick.Shirt(kit) + step, KitPick.Shorts(kit)) : KitPick.Of(KitPick.Shirt(kit), KitPick.Shorts(kit) + step);
            Pick = Pick.With(keeper, kit);
            Changed?.Invoke(Pick);
        }
        return true;
    }

    // A line of 20 lines per item: the marker, the name over a dotted rule, the colour's swatch (white-framed) between ◀ ▶ at the right;
    // "Назад" after a gap; the clash line under the list.
    private sealed class List : UiElement
    {
        private readonly KitScreen _s;
        public List(KitScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            for (int item = 0; item < Items; item++)
            {
                int x = 32, y = Y + 20 * item + (item == BackItem ? 8 : 0);
                int choice = item;
                _s.Hit(24, y - 4, 198, 17, (click, at) =>
                {
                    _s.Item = choice;
                    if (click) _s.Command(choice == BackItem ? PadBits.A : at < 183 ? PadBits.Left : PadBits.Right);
                });
                bool at = item == _s.Item;
                canvas.Text(x, y, _s.Text[Keys[item]], at ? UiColors.Text : UiColors.Other);
                if (at) canvas.Marker(x - 8, y);
                if (item == BackItem) continue;
                _s.SlotAt(Area.Kit, item, ColourOf(_s.Pick, item).Index, _s.Text[Keys[item]], 24, y - 4, 198, 17);
                canvas.Dots(x + 1, 160, y + 11, UiColors.Text);
                if (at) { canvas.Text(170, y, "◀", UiColors.Text); canvas.Text(206, y, "▶", UiColors.Text); }
                canvas.Frame(183, y - 2, 18, 14, UiColors.Text);
                canvas.Fill(184, y - 1, 16, 12, Swatch(item));
            }
            if (_s.Clash) canvas.Centred(Y + 20 * Items + 12, _s.Text["teams.kit_clash"], UiColors.Used);
        }
    }

    // The field player and the keeper in the kit (T358's figures), side by side under the list.
    private sealed class Figures : UiElement
    {
        private readonly KitScreen _s;
        public Figures(KitScreen s) => _s = s;

        public override void Draw(UiCanvas canvas, bool focused)
        {
            if (!canvas.Sprites) return;
            canvas.Objects.Add(new UiObject(T358SpriteImage.PlayerType, 0, 112, 208 - 7, _s._team, _s._fieldCharacter, Kit: _s.Pick.Field));
            canvas.Objects.Add(new UiObject(T358SpriteImage.PlayerType, 0x50, 144, 208 - 7, _s._team, _s._keeperCharacter, Keeper: true,
                Kit: _s.Pick.Keeper, Facing: true));
        }
    }
}
