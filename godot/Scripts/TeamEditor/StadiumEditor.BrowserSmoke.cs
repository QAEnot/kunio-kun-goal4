using System;
using Godot;
using Kunio.Client.Audio;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private void SmokeBrowser()
    {
        var before = CurrentDesign();
        EditCredits();
        _author.Text = "Gallery author";
        _description.Text = new string('x', StadiumFile.DescriptionLimit + 1);
        CountCredits();
        if (!_credits!.GetOkButton().Disabled) throw new InvalidOperationException("Description limit");
        _description.Text = "Night game";
        ApplyCredits();
        _credits.Hide();
        Restore(_undo, _redo);
        if (_draft.Author != before.Author) throw new InvalidOperationException("Credits undo");
        Restore(_redo, _undo);
        BrowseStadiums();
        _query.Text = "gallery AUTHOR";
        FilterBrowser(_draft.Id);
        TickBrowser(0.1);
        if (_stadiumResults.Count != 1 || _covers.Count == 0 || _cards.GetItemIcon(0) == null ||
            _highlight?.Id != _draft.Id || _story.Text != "Night game" || _screen.Texture?.GetWidth() != StadiumFile.PitchWidth)
            throw new InvalidOperationException("Stadium gallery draft");
        _mapChoice.Selected = 1;
        _eventChoice.Selected = 2;
        RestartMotion();
        TickBrowser(0.25);
        _pauseMotion.ButtonPressed = true;
        TickBrowser(0.5);
        if (_clock != 0.25 || _screen.Texture?.GetWidth() != StadiumFile.StandWidth)
            throw new InvalidOperationException("Gallery animation");
        _query.Text = "no-such-stadium";
        FilterBrowser(null);
        if (!_chooseDesign.Disabled || !_hear.Disabled || _screen.Texture != null)
            throw new InvalidOperationException("Gallery empty search");
        _browser!.Hide();
        var zip = System.IO.Path.Combine(TeamEditorView.ModsDir, "gallery.zip");
        ExportArchive(zip);
        int count = Designs.Count;
        BrowseStadiums(StadiumArchive.Read(zip));
        if (_shelf.Visible || _highlight?.Author != "Gallery author" || _screen.Texture == null)
            throw new InvalidOperationException("ZIP preview");
        if (before.Music != "")
        {
            PreviewTrack();
            if (!_listening || !MenuMusic.Get(this).PlayingNsf) throw new InvalidOperationException("Gallery track");
            GD.Print("KUNIO SMOKE GALLERY NSF preview OK");
        }
        _browser.Hide();
        if (_listening || _package != null || _highlight != null || Designs.Count != count || !_dirty ||
            _draft.Description != "Night game") throw new InvalidOperationException("Gallery cleanup");
        GD.Print("KUNIO SMOKE STADIUM GALLERY credits, draft, search, covers, maps, pause and ZIP preview OK");
    }
}
