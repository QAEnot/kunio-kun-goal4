using System;
using Godot;
using Kunio.Client.Settings;

namespace Kunio.Client.Ui;

/// <summary>Godot handles focus and press capture. Paint the label using the menu pixel font.</summary>
public partial class GameButton : Button
{
    private string _caption = "";
    private ImageTexture? _label;
    private bool _ready;
    public bool PlayClick { get; init; } = true;

    // Keep native dialog modality, text editing, focus traversal and IME support.
    internal static void StyleDialog(ConfirmationDialog dialog)
    {
        static StyleBoxFlat Panel(string fill, string edge, int margin)
        {
            var box = new StyleBoxFlat { BgColor = new Color(fill), BorderColor = new Color(edge) };
            box.SetBorderWidthAll(2);
            box.SetContentMarginAll(margin);
            return box;
        }
        var theme = new Theme();
        theme.SetStylebox("panel", "AcceptDialog", Panel("10273f", "55a8d1", 12));
        foreach (var type in new[] { "Button", "OptionButton", "CheckBox" })
        {
            theme.SetStylebox("normal", type, Panel("183c5c", "55a8d1", 6));
            theme.SetStylebox("hover", type, Panel("205377", "ffffff", 6));
            theme.SetStylebox("pressed", type, Panel("23648a", "fff0a0", 6));
            theme.SetStylebox("disabled", type, Panel("183c5c", "516679", 6));
        }
        dialog.Theme = theme;
    }

    public string Caption
    {
        get => _caption;
        set
        {
            if (_caption == value) return;
            _caption = value;
            if (_ready) Rebuild();
        }
    }

    public override void _Ready()
    {
        _ready = true;
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TextureFilter = TextureFilterEnum.Nearest;
        foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled", "focus" })
            AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        Rebuild();
        if (PlayClick) Pressed += () => Audio.MenuMusic.Effect(this, UiScreen.ChooseSound);
    }

    private void Rebuild()
    {
        int width = Math.Max(8, UiCanvas.Measure(_caption));
        var canvas = new UiCanvas(ClientText.Font(), width, 8);
        if (_caption is "▲" or "▼")
        {
            for (int i = 0; i < 4; i++) canvas.Fill(3 - i, _caption == "▲" ? i + 2 : 5 - i, 1 + 2 * i, 1, 1);
        }
        else canvas.Text(0, 0, _caption, 1);
        byte[] rgba = new byte[width * 8 * 4];
        for (int i = 0; i < canvas.Pixels.Length; i++)
            if (canvas.Pixels[i] != 0) Array.Fill(rgba, (byte)255, i * 4, 4);
        _label = ImageTexture.CreateFromImage(Image.CreateFromData(width, 8, false, Image.Format.Rgba8, rgba));
        CustomMinimumSize = new Vector2(width * 2 + 20, 32);
        ResetSize();
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_label == null) return;
        bool down = !Disabled && IsPressed(), hover = !Disabled && (IsHovered() || HasFocus());
        var edge = Disabled ? new Color("516679") : down ? new Color("fff0a0") : hover ? Colors.White : new Color("55a8d1");
        var area = new Rect2(Vector2.Zero, Size);
        DrawRect(area, down ? new Color("23648a") : hover ? new Color("205377") : new Color("183c5c"));
        DrawRect(area, edge, false, 2);
        var label = _label.GetSize() * 2;
        DrawTextureRect(_label, new Rect2(((Size - label) / 2).Floor() + (down ? Vector2.Down : Vector2.Zero), label),
            false, Disabled || hover || down ? edge : Colors.White);
    }
}
