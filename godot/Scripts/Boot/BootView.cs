using System;
using Kunio.Client.Ui;

namespace Kunio.Client.Boot;

/// <summary>E22.m: shows <see cref="BootMenuScreen"/> over the boot scene (<see cref="RomPicker"/> fills it and takes its items).</summary>
public partial class BootView : UiScreenView
{
    public BootMenuScreen Menu => (BootMenuScreen)Screen;

    /// <summary>Set before the view enters the tree.</summary>
    public Func<Kunio.Client.Settings.ClientSettings, BootMenuScreen> Create { get; set; } = null!;

    protected override UiScreen CreateScreen(Kunio.Client.Settings.ClientSettings settings) => Create(settings);
}
