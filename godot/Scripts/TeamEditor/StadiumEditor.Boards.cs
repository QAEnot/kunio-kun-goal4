using System;
using System.Linq;
using Godot;
using Kunio.Client.Boot;
using Kunio.Game.Content.Packs;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private readonly VBoxContainer _boardTools = new();
    private readonly OptionButton _pageList = Choice();
    private readonly SpinBox _seconds = new() { MinValue = 1, MaxValue = StadiumSlide.MaxSeconds };
    private Button _addText = null!, _addImage = null!, _earlier = null!, _later = null!, _removeSlide = null!, _play = null!;
    private int _page;
    private double _elapsed;
    private StadiumSkin? _animation;
    private bool _toBoard;

    private void BuildBoardTools()
    {
        _properties.AddChild(_boardTools);
        _boardTools.AddChild(new Label { Text = L("Слайды баннера", "Banner slides") });
        var sequence = Row(_boardTools);
        _addText = AddButton(sequence, L("+ Текст", "+ Text"), () => AddSlide(new StadiumSlide(L("ГОЛ!", "GOAL!"))));
        _addImage = AddButton(sequence, "+ PNG", () => OpenGallery(toBoard: true));
        _play = new Button { Text = L("Просмотр", "Preview"), ToggleMode = true };
        BuildClothTools();
        _play.Toggled += playing =>
        {
            if (playing) { StopScene(); StopSound(); }
            _elapsed = 0;
            _animation = null;
            _pending = true;
            _play.Text = playing ? L("Стоп", "Stop") : L("Просмотр", "Preview");
        };
        _seconds.Suffix = L("с", "s");
        _seconds.TooltipText = L("Сколько секунд показывать этот слайд", "Seconds to show this slide");
        Row(_boardTools, _pageList, _seconds);
        _pageList.ItemSelected += i => { if (!_syncing) SelectSlide((int)i); };
        _seconds.ValueChanged += n =>
        {
            if (_syncing || SelectedObject is not { Kind: StadiumObjectKind.Banner } item) return;
            var slides = Pages(item);
            slides[_page] = slides[_page] with { Seconds = (int)n };
            ApplySlides(item, slides, _page);
        };
        var actions = Row(_boardTools);
        _earlier = AddButton(actions, "←", () => ShiftSlide(-1));
        _earlier.TooltipText = L("Показать раньше", "Move earlier");
        _later = AddButton(actions, "→", () => ShiftSlide(1));
        _later.TooltipText = L("Показать позже", "Move later");
        _removeSlide = AddButton(actions, L("Убрать слайд", "Remove slide"), () =>
        {
            if (SelectedObject is not { Slides.Length: > 1 } item) return;
            var slides = item.Slides.Where((_, i) => i != _page).ToArray();
            ApplySlides(item, slides, Math.Min(_page, slides.Length - 1));
        });
    }

    private static StadiumSlide[] Pages(StadiumObject item) =>
        item.Slides?.ToArray() ?? new[] { new StadiumSlide(item.Text) };

    private void AddSlide(StadiumSlide slide)
    {
        if (SelectedObject is not { Kind: StadiumObjectKind.Banner } item) return;
        var slides = Pages(item);
        if (slides.Length >= StadiumSlide.Limit) return;
        ApplySlides(item, slides.Append(slide).ToArray(), slides.Length);
    }

    private void ShiftSlide(int delta)
    {
        if (SelectedObject is not { Kind: StadiumObjectKind.Banner } item) return;
        var slides = Pages(item);
        int target = _page + delta;
        (slides[target], slides[_page]) = (slides[_page], slides[target]);
        ApplySlides(item, slides, target);
    }

    private void ApplySlides(StadiumObject item, StadiumSlide[] slides, int index)
    {
        Replace(item with { Slides = slides, Text = slides[0].Text });
        SelectSlide(index);
    }

    private void EditCaption(string text)
    {
        if (_syncing || SelectedObject is not { Kind: StadiumObjectKind.Banner } item) return;
        if (item.Slides == null) { Replace(item with { Text = text }); return; }
        var slides = Pages(item);
        slides[_page] = slides[_page] with { Text = text };
        Replace(item with { Slides = slides, Text = slides[0].Text });
    }

    private void SelectSlide(int index)
    {
        _play.ButtonPressed = false;
        _pending = true;
        SyncCloth();
        bool banner = SelectedObject?.Kind == StadiumObjectKind.Banner;
        _boardTools.Visible = banner;
        _captionRow.Visible = false;
        _page = 0;
        if (!banner) return;
        var slides = Pages(SelectedObject!);
        _page = Math.Clamp(index, 0, slides.Length - 1);
        bool syncing = _syncing;
        _syncing = true;
        _pageList.Clear();
        for (int i = 0; i < slides.Length; i++)
        {
            string label = slides[i].Picture != null ? "PNG" : L("Текст", "Text");
            _pageList.AddItem($"{i + 1} / {slides.Length}   •   {label}");
        }
        _pageList.Selected = _page;
        _captionRow.Visible = slides[_page].Picture == null;
        _caption.Text = slides[_page].Text;
        _seconds.Value = slides[_page].Seconds;
        _removeSlide.Disabled = slides.Length < 2;
        _earlier.Disabled = _page == 0;
        _later.Disabled = _page == slides.Length - 1;
        _addText.Disabled = _addImage.Disabled = slides.Length >= StadiumSlide.Limit;
        _syncing = syncing;
    }

    private void SmokeSlides()
    {
        SelectItem(3);
        var image = Pictures.Entries.Single(e => e.Picture.Pixels.Span[0] == 0);
        OpenGallery(image.Id, toBoard: true);
        UsePicture(false);
        _seconds.Value = 1;
        AddSlide(new StadiumSlide("ВПЕРЁД!", 3));
        ShiftSlide(-1);
        Restore(_undo, _redo);
        if (SelectedObject?.Slides is not { Length: 3 } slides || slides[1].Picture == null ||
            slides[1].Seconds != 1 || slides[2].Text != "ВПЕРЁД!")
            throw new InvalidOperationException("Stadium slides editing");
        _play.ButtonPressed = true;
        RenderPreview();
        // This fixed board loops independently of the adjacent flag and the crowd.
        byte[] Board() => _pixels.Skip(512 * 155 + 320).Take(120).ToArray();
        var original = Board();
        _elapsed = 2;
        RenderPreview();
        if (original.SequenceEqual(Board())) throw new InvalidOperationException("Stadium slide preview");
        _elapsed = 6;
        RenderPreview();
        if (!original.SequenceEqual(Board())) throw new InvalidOperationException("Stadium slides loop");
        _play.ButtonPressed = false;
        SelectSlide(0);
    }

    private StadiumSkin PreviewSkin()
    {
        if (_sceneSkin != null) return _sceneSkin;
        if (_soundSkin != null) return _soundSkin;
        if (_canvas.ObjectMode && SelectedObject?.Crowd is { Enabled: true } crowd)
        {
            if (_fanPlay.ButtonPressed)
            {
                PlayCrowd(crowd);
                return _fanPreview!;
            }
            var preview = StadiumChoice.Skin(_draft)!;
            int tick = crowd.Reactions[_reaction.Selected].Take(_frameIndex).Sum(f => f.Ticks);
            preview.ShowCrowd((StadiumSkin.Reaction)_reaction.Selected, crowd.Side, tick, still: true);
            return preview;
        }
        if (!_play.ButtonPressed)
        {
            var still = StadiumChoice.Skin(_draft, animate: false, selected: _selectedObject, slide: _page)!;
            if (_canvas.ObjectMode && SelectedObject?.Effect is { } fx)
                still.ShowDecorations(0, 40, Math.Max(0, fx.Side));
            return still;
        }
        PlayDecorations();
        return _animation!;
    }
}
