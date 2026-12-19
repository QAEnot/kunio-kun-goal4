using Godot;
using Kunio.Game.Content.TeamFiles;

namespace Kunio.Client.TeamEditor;

public partial class ArtEditorView
{
    // Keep only the visible page. Recolouring can reuse all its indexed frames.
    private const int PageSize = 5, Pitch = TeamArtSheet.CellWidth + 2;
    private readonly ArtCell?[] _thumbnails = new ArtCell?[PageSize];
    private HBoxContainer _strip = null!;
    private Control _film = null!;
    private Button _previous = null!, _next = null!;
    private int _page;

    private void BuildStrip(Container parent)
    {
        _strip = Put(parent, new HBoxContainer());
        _previous = Put(_strip, new Button { Text = "‹", TooltipText = T("prev_page") });
        _previous.Pressed += () => SelectPage(_page - PageSize);
        _film = Put(_strip, new Control
        {
            CustomMinimumSize = new Vector2(PageSize * Pitch, TeamArtSheet.CellHeight + 2),
            MouseDefaultCursorShape = CursorShape.PointingHand, TooltipText = T("frames")
        });
        _film.Draw += DrawThumbnails;
        _film.GuiInput += input =>
        {
            if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
            {
                int frame = _page + (int)(click.Position.X / Pitch);
                if (frame < _frames.Count) _frame.Value = frame;
            }
        };
        _next = Put(_strip, new Button { Text = "›", TooltipText = T("next_page") });
        _next.Pressed += () => SelectPage(_page + PageSize);
    }

    private void SelectPage(int start)
    {
        _page = start;
        _previous.Disabled = start <= 0;
        _next.Disabled = start + PageSize >= _frames.Count;
        RefreshThumbnails();
    }

    private void RefreshThumbnails()
    {
        System.Array.Clear(_thumbnails);
        _film.QueueRedraw();
    }

    private void DrawThumbnails()
    {
        if (Art == null || _image == null || Emblem || _frameMode) return;
        for (int j = 0; j < PageSize && _page + j < _frames.Count; j++)
        {
            int m = _frames[_page + j];
            var cell = _thumbnails[j] ??= TeamArtSheet.Layout(_image, Art, _body, Character, m, Keeper);
            var box = new Rect2(j * Pitch, 0, Pitch - 1, TeamArtSheet.CellHeight + 2);
            _film.DrawRect(box, EditorTheme.Background);
            for (int k = 0; k < cell.Index.Length; k++)
            {
                int v = cell.Index[k];
                if (v == 0) continue;
                var point = new Vector2(j * Pitch + k % TeamArtSheet.CellWidth, 1 + k / TeamArtSheet.CellWidth);
                _film.DrawRect(new Rect2(point, Vector2.One), Colour(v));
            }
            if (m == FrameId) _film.DrawRect(box.Grow(-1), EditorTheme.Accent, false, 2);
        }
    }
}
