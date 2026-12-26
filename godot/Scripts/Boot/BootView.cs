using System;
using Godot;
using Kunio.Client.Ui;

namespace Kunio.Client.Boot;

/// <summary>E22.m: shows <see cref="BootMenuScreen"/> over the boot scene (<see cref="RomPicker"/> fills it and takes its items).</summary>
public partial class BootView : UiScreenView
{
    private static readonly Lazy<byte[]> Banner = new(() =>
    {
        var image = GD.Load<Image>("res://Art/title.png");
        if (image.GetWidth() != UiCanvas.DefaultWidth || image.GetHeight() != BootMenuScreen.BannerHeight)
            throw new InvalidOperationException("Unexpected title artwork size.");
        image.Convert(Image.Format.Rgb8);
        return image.GetData();
    });

    protected override void Finish(byte[] rgb)
    {
        if (Menu.OnTitle) Banner.Value.CopyTo(rgb, 0);
    }

    protected override void Recolour(byte[] extra) => BootMenuScreen.Colours.CopyTo(extra, (BootMenuScreen.Ink - 64) * 3);

    public BootMenuScreen Menu => (BootMenuScreen)Screen;

    // This view is constructed while the pack is still loading. RomPicker starts the visible page.
    protected override byte Tune => 0;
    internal void StartMusic()
    {
        if (ReadPads) Audio.MenuMusic.TitleOrMenu(this, Menu.OnTitle);
    }

    /// <summary>Set before the view enters the tree.</summary>
    public Func<Kunio.Client.Settings.ClientSettings, BootMenuScreen> Create { get; set; } = null!;

    protected override UiScreen CreateScreen(Kunio.Client.Settings.ClientSettings settings)
    {
        var menu = Create(settings);
        menu.PageChanged += StartMusic;
        return menu;
    }
}
