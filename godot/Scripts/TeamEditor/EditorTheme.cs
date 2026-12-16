using Godot;

namespace Kunio.Client.TeamEditor;

/// <summary>
/// E27.m: the team editor's theme (developer, 2026-12-16: some check boxes were invisible when unchecked; a pleasanter style in which
/// every control is visible and distinct). A dark slate palette with one blue accent: buttons, fields and tables have visible borders,
/// read-only values stay readable, check boxes are drawn with a clear frame in all four states (unchecked, checked, both disabled),
/// tooltips are opaque. Applied to the editor's root, so its tabs, dialogs and tooltips inherit it.
/// </summary>
public static class EditorTheme
{
    public static readonly Color Background = new("1b2030"), Panel = new("232a3b"), Field = new("2c3548"), FieldReadOnly = new("262e3f"),
        Border = new("4b5873"), BorderHover = new("7f8db0"), Accent = new("4c9aff"), AccentDark = new("2f5f9e"), Text = new("e8ecf4"),
        Muted = new("a7b1c4"), Disabled = new("8a93a6"), Line = new("3d475c");

    private const int IconSize = 18;

    public static Theme Build()
    {
        var t = new Theme();
        t.DefaultFontSize = 16;

        // Labels and panels.
        t.SetColor("font_color", "Label", Text);
        t.SetStylebox("panel", "Panel", Box(Background));
        t.SetStylebox("panel", "PanelContainer", Box(Panel));
        var line = new StyleBoxLine { Color = Line, Thickness = 1 };
        t.SetStylebox("separator", "HSeparator", line);
        t.SetStylebox("separator", "VSeparator", new StyleBoxLine { Color = Line, Thickness = 1, Vertical = true });

        // Buttons (and the option buttons, which are buttons).
        foreach (string type in new[] { "Button", "OptionButton", "MenuButton" })
        {
            t.SetStylebox("normal", type, Box(new Color("35415a"), Border, 1, 4, 10, 5));
            t.SetStylebox("hover", type, Box(new Color("41506e"), BorderHover, 1, 4, 10, 5));
            t.SetStylebox("pressed", type, Box(AccentDark, Accent, 1, 4, 10, 5));
            t.SetStylebox("hover_pressed", type, Box(new Color("3a6fb5"), Accent, 1, 4, 10, 5));
            t.SetStylebox("disabled", type, Box(new Color("2a3142"), new Color("3a4458"), 1, 4, 10, 5));
            t.SetStylebox("focus", type, Outline(Accent));
            Fonts(t, type);
        }

        // Check boxes: no box around the text, a visible frame around the mark.
        foreach (string type in new[] { "CheckBox", "CheckButton" })
        {
            t.SetStylebox("normal", type, Empty(4, 2));
            t.SetStylebox("pressed", type, Empty(4, 2));
            t.SetStylebox("hover", type, Box(new Color("2c3548"), null, 0, 4, 4, 2));
            t.SetStylebox("hover_pressed", type, Box(new Color("2c3548"), null, 0, 4, 4, 2));
            t.SetStylebox("disabled", type, Empty(4, 2));
            t.SetStylebox("focus", type, Outline(Accent));
            Fonts(t, type);
            t.SetConstant("h_separation", type, 6);
        }
        t.SetIcon("unchecked", "CheckBox", CheckIcon(false, false));
        t.SetIcon("checked", "CheckBox", CheckIcon(true, false));
        t.SetIcon("unchecked_disabled", "CheckBox", CheckIcon(false, true));
        t.SetIcon("checked_disabled", "CheckBox", CheckIcon(true, true));
        t.SetIcon("radio_unchecked", "CheckBox", CheckIcon(false, false));
        t.SetIcon("radio_checked", "CheckBox", CheckIcon(true, false));
        t.SetIcon("radio_unchecked_disabled", "CheckBox", CheckIcon(false, true));
        t.SetIcon("radio_checked_disabled", "CheckBox", CheckIcon(true, true));

        // Text fields and spin boxes (a SpinBox edits through its LineEdit).
        foreach (string type in new[] { "LineEdit", "TextEdit" })
        {
            t.SetStylebox("normal", type, Box(Field, Border, 1, 3, 8, 4));
            t.SetStylebox("focus", type, Box(Field, Accent, 2, 3, 8, 4));
            t.SetStylebox("read_only", type, Box(FieldReadOnly, Line, 1, 3, 8, 4));
            t.SetColor("font_color", type, Text);
            t.SetColor("font_uneditable_color", type, new Color("c2c9d6"));
            t.SetColor("font_readonly_color", type, new Color("c2c9d6"));
            t.SetColor("font_placeholder_color", type, Muted);
            t.SetColor("caret_color", type, Accent);
            t.SetColor("selection_color", type, AccentDark);
        }

        // Tabs.
        foreach (string type in new[] { "TabContainer", "TabBar" })
        {
            t.SetStylebox("tab_selected", type, Tab(Panel, Accent));
            t.SetStylebox("tab_unselected", type, Tab(new Color("1f2533"), null));
            t.SetStylebox("tab_hovered", type, Tab(new Color("2c3548"), BorderHover));
            t.SetStylebox("tab_disabled", type, Tab(new Color("1f2533"), null));
            t.SetStylebox("tab_focus", type, Outline(Accent));
            t.SetColor("font_selected_color", type, Colors.White);
            t.SetColor("font_unselected_color", type, Muted);
            t.SetColor("font_hovered_color", type, Text);
            t.SetColor("font_disabled_color", type, Disabled);
        }
        t.SetStylebox("panel", "TabContainer", Box(Panel, Line, 1, 0, 8, 6));

        // Tables and lists.
        t.SetStylebox("panel", "Tree", Box(Panel, Line, 1, 2, 4, 4));
        t.SetStylebox("focus", "Tree", Outline(AccentDark));
        t.SetStylebox("selected", "Tree", Box(AccentDark, null, 0, 0, 0, 0));
        t.SetStylebox("selected_focus", "Tree", Box(new Color("3a6fb5"), null, 0, 0, 0, 0));
        t.SetStylebox("cursor", "Tree", Outline(Accent));
        t.SetStylebox("cursor_unfocused", "Tree", Outline(Border));
        t.SetStylebox("hovered", "Tree", Box(new Color("2c3548"), null, 0, 0, 0, 0));
        t.SetStylebox("title_button_normal", "Tree", Box(new Color("2c3548"), Line, 1, 0, 6, 4));
        t.SetStylebox("title_button_hover", "Tree", Box(new Color("35415a"), Border, 1, 0, 6, 4));
        t.SetStylebox("title_button_pressed", "Tree", Box(AccentDark, Accent, 1, 0, 6, 4));
        t.SetColor("font_color", "Tree", Text);
        t.SetColor("font_selected_color", "Tree", Colors.White);
        t.SetColor("font_disabled_color", "Tree", Disabled);
        t.SetColor("title_button_color", "Tree", Text);
        t.SetColor("guide_color", "Tree", new Color("323b4f"));
        t.SetConstant("draw_guides", "Tree", 1);
        t.SetIcon("unchecked", "Tree", CheckIcon(false, false));
        t.SetIcon("checked", "Tree", CheckIcon(true, false));
        t.SetIcon("unchecked_disabled", "Tree", CheckIcon(false, true));
        t.SetIcon("checked_disabled", "Tree", CheckIcon(true, true));

        t.SetStylebox("panel", "ItemList", Box(Panel, Line, 1, 2, 4, 4));
        t.SetStylebox("focus", "ItemList", Outline(AccentDark));
        t.SetStylebox("selected", "ItemList", Box(AccentDark, null, 0, 2, 0, 0));
        t.SetStylebox("selected_focus", "ItemList", Box(new Color("3a6fb5"), null, 0, 2, 0, 0));
        t.SetStylebox("hovered", "ItemList", Box(new Color("2c3548"), null, 0, 2, 0, 0));
        t.SetStylebox("cursor", "ItemList", Outline(Accent));
        t.SetStylebox("cursor_unfocused", "ItemList", Outline(Border));
        t.SetColor("font_color", "ItemList", Text);
        t.SetColor("font_selected_color", "ItemList", Colors.White);
        t.SetColor("font_hovered_color", "ItemList", Colors.White);
        t.SetColor("guide_color", "ItemList", new Color("2c3548"));

        // Scroll bars: a grabber that stands out from the track.
        foreach (string type in new[] { "HScrollBar", "VScrollBar" })
        {
            t.SetStylebox("scroll", type, Box(new Color("1f2533"), null, 0, 4, 0, 0));
            t.SetStylebox("scroll_focus", type, Box(new Color("1f2533"), null, 0, 4, 0, 0));
            t.SetStylebox("grabber", type, Box(new Color("56637d"), null, 0, 4, 5, 5));
            t.SetStylebox("grabber_highlight", type, Box(new Color("7f8db0"), null, 0, 4, 5, 5));
            t.SetStylebox("grabber_pressed", type, Box(Accent, null, 0, 4, 5, 5));
        }

        // Tooltips, menus and dialogs: opaque, framed.
        t.SetStylebox("panel", "TooltipPanel", Box(new Color("10141d"), BorderHover, 1, 4, 10, 7));
        t.SetColor("font_color", "TooltipLabel", Text);
        t.SetColor("font_shadow_color", "TooltipLabel", Colors.Transparent);
        t.SetStylebox("panel", "PopupMenu", Box(Panel, BorderHover, 1, 4, 4, 4));
        t.SetStylebox("hover", "PopupMenu", Box(AccentDark, null, 0, 3, 6, 3));
        t.SetColor("font_color", "PopupMenu", Text);
        t.SetColor("font_hover_color", "PopupMenu", Colors.White);
        t.SetColor("font_disabled_color", "PopupMenu", Disabled);
        t.SetStylebox("panel", "PopupPanel", Box(Panel, BorderHover, 1, 4, 6, 6));
        t.SetStylebox("panel", "AcceptDialog", Box(Panel, null, 0, 0, 10, 10));
        t.SetStylebox("embedded_border", "Window", Box(Panel, BorderHover, 1, 4, 0, 0, 30));
        t.SetColor("title_color", "Window", Text);
        return t;
    }

    private static void Fonts(Theme t, string type)
    {
        t.SetColor("font_color", type, Text);
        t.SetColor("font_hover_color", type, Colors.White);
        t.SetColor("font_pressed_color", type, Colors.White);
        t.SetColor("font_hover_pressed_color", type, Colors.White);
        t.SetColor("font_focus_color", type, Text);
        t.SetColor("font_disabled_color", type, Disabled);
    }

    private static StyleBoxFlat Box(Color fill, Color? border = null, int width = 1, int radius = 3, int marginX = 6, int marginY = 4, int top = 0)
    {
        var b = new StyleBoxFlat { BgColor = fill };
        if (border is { } c && width > 0)
        {
            b.BorderColor = c;
            b.SetBorderWidthAll(width);
            if (top > 0) b.BorderWidthTop = top;
        }
        b.SetCornerRadiusAll(radius);
        b.ContentMarginLeft = b.ContentMarginRight = marginX;
        b.ContentMarginTop = b.ContentMarginBottom = marginY;
        return b;
    }

    private static StyleBoxFlat Outline(Color border)
    {
        var b = new StyleBoxFlat { BgColor = Colors.Transparent, DrawCenter = false, BorderColor = border };
        b.SetBorderWidthAll(2);
        b.SetCornerRadiusAll(3);
        return b;
    }

    private static StyleBoxEmpty Empty(int marginX, int marginY) => new()
    {
        ContentMarginLeft = marginX, ContentMarginRight = marginX, ContentMarginTop = marginY, ContentMarginBottom = marginY,
    };

    private static StyleBoxFlat Tab(Color fill, Color? top)
    {
        var b = new StyleBoxFlat { BgColor = fill };
        b.ContentMarginLeft = b.ContentMarginRight = 12;
        b.ContentMarginTop = b.ContentMarginBottom = 5;
        b.CornerRadiusTopLeft = b.CornerRadiusTopRight = 4;
        if (top is { } c) { b.BorderColor = c; b.BorderWidthTop = 3; }
        return b;
    }

    /// <summary>A check box mark: a rounded frame (always visible), filled with the accent and a white tick when checked; disabled
    /// marks are dimmer but keep their frame.</summary>
    public static ImageTexture CheckIcon(bool checkedState, bool disabled)
    {
        var image = Image.CreateEmpty(IconSize, IconSize, false, Image.Format.Rgba8);
        image.Fill(Colors.Transparent);
        Color frame = disabled ? new Color("6b7690") : new Color("aab6cf");
        Color fill = checkedState ? (disabled ? new Color("3f5a82") : Accent) : (disabled ? new Color("232a3b") : Field);
        Color tick = disabled ? new Color("c2c9d6") : Colors.White;
        int n = IconSize;
        for (int y = 1; y < n - 1; y++)
            for (int x = 1; x < n - 1; x++)
            {
                bool corner = (x == 1 || x == n - 2) && (y == 1 || y == n - 2);
                if (corner) continue;
                bool edge = x <= 2 || y <= 2 || x >= n - 3 || y >= n - 3;
                image.SetPixel(x, y, edge ? (checkedState && !disabled ? Accent.Lightened(0.25f) : frame) : fill);
            }
        if (checkedState)
        {
            // The tick: (4, 9) -> (7, 12) -> (13, 5), two pixels thick.
            DrawLine(image, 4, 9, 7, 12, tick);
            DrawLine(image, 7, 12, 13, 5, tick);
        }
        return ImageTexture.CreateFromImage(image);
    }

    private static void DrawLine(Image image, int x0, int y0, int x1, int y1, Color c)
    {
        int steps = System.Math.Max(System.Math.Abs(x1 - x0), System.Math.Abs(y1 - y0));
        for (int i = 0; i <= steps; i++)
        {
            int x = x0 + (x1 - x0) * i / steps, y = y0 + (y1 - y0) * i / steps;
            image.SetPixel(x, y, c);
            image.SetPixel(x, y + 1, c);
            image.SetPixel(x + 1, y, c);
        }
    }
}
