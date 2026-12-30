using Kunio.Game.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Game.Content.Packs;
using Kunio.Game.Core.Flow;
using ArtTool = Kunio.Client.TeamEditor.ArtEditorView.Tool;
using Screens = Kunio.Client.Ui.Screens;

namespace Kunio.Client.Boot;

internal sealed partial class ClientSmoke
{
    // Optional integration fixture, a developer-supplied NSF with at least two audible tracks.
    private void NsfSmoke(TeamEditor.MusicEditor editor, string path)
    {
        editor.Import(path);
        editor.CheckTrack(1);
        editor.CheckTrack(2);
        editor.Preview();
        var player = Audio.MenuMusic.Get(_host);
        for (int i = 0; i < 10; i++) player._Process(1 / 60.0);
        if (!player.PlayingNsf) throw new InvalidOperationException("NSF preview did not start");
        editor.SaveRows();
        var songs = Audio.Soundtrack.Library.Tracks.Values.ToArray();
        if (songs.Length != 2 || songs[0].Hash != songs[1].Hash) throw new InvalidOperationException("NSF import");
        var track = songs[1];
        var browser = new Ui.Screens.MusicScreen(ClientText.For(new ClientSettings()), false, 0, remember: false);
        Audio.Song? picked = null;
        browser.Chosen += song => picked = song;
        void Tap(byte bits) { browser.Update(new byte[] { bits, 0, 0, 0 }); browser.Update(new byte[4]); }
        Tap(PadBits.Right);
        Tap(PadBits.Right); // Custom
        browser.Render(new Ui.UiCanvas(ClientText.Font()));
        browser.BeginGesture(115, 86); // second track onto the star
        browser.EndGesture(35, 162);
        Tap(PadBits.Right); // Favorites
        Tap(PadBits.A);
        if (picked?.Track?.Id != track.Id) throw new InvalidOperationException("NSF favorite or selection");
        Tap(PadBits.Select);
        using var mix = new Audio.SoundMix(KunioSession.Prg!, KunioSession.SoundImage, _ => 0) { MatchKey = () => track.Id };
        var config = new MatchConfig(1, 0);
        var start = MatchStarter.Start(config, KunioSession.Prg!, 0x2468);
        var state = start.Ram.ToArray();
        new ClassicMatchEditor(state).SetFieldTune(4);
        using var field = new Video.PpuFrameSource(KunioSession.Prg!, KunioSession.Chr!, state)
            { Rules = MatchRules.ForNetplay(config) };
        field.ObserveAudio();
        var commands = new List<int>();
        for (int step = 0; step < 100 && !mix.Playing; step++)
        {
            field.Step(new byte[4]);
            commands.Clear();
            field.DropQueued(commands);
            foreach (int command in commands) if (command < 0) mix.Apply(command);
        }
        var samples = new float[800];
        mix.Render(samples);
        if (!mix.Playing || !samples.Any(s => Math.Abs(s) > 0.001f)) throw new InvalidOperationException("Silent NSF");
        mix.Replace(track.Id, track with { Volume = 0 });
        mix.Render(samples);
        if (samples.Any(s => Math.Abs(s) > 0.001f)) throw new InvalidOperationException("Music leaked");
        mix.UseStadium(new StadiumAmbience());
        mix.Render(samples);
        if (!mix.Playing || !samples.Any(s => Math.Abs(s) > 0.001f))
            throw new InvalidOperationException("Muted NSF also muted the stadium");
        mix.UseStadium(null);
        mix.Apply(Audio.SoundMix.Request(0x32, false, 4));
        bool heard = false;
        for (int i = 0; i < 15; i++) { mix.Render(samples); heard |= samples.Any(s => Math.Abs(s) > 0.001f); }
        if (!heard) throw new InvalidOperationException("Missing effect");
        mix.Apply(Audio.SoundMix.Request(0x09, true, 4));
        if (mix.Playing) throw new InvalidOperationException("NSF continued through break");
        mix.Apply(Audio.SoundMix.Request(4, true, 4));
        if (!mix.Playing) throw new InvalidOperationException("NSF did not resume after break");
        mix.MatchKey = () => "absent";
        mix.Apply(Audio.SoundMix.Request(4, true, 4));
        if (mix.Playing) throw new InvalidOperationException("Missing NSF fallback");
        GD.Print("KUNIO SMOKE NSF ok: two tracks, preview, kickoff PCM, mute, effect, break, resume and fallback");
    }

    private static void LayerSmoke(Kunio.Client.TeamEditor.ArtEditorView art)
    {
        art.SelectTarget(0);
        if (!art.ShowFrame(0)) throw new InvalidOperationException("Player pose 0");
        art.EditBody();
        art.Choose(5);
        art.Paint(0);
        art.FinishStroke();
        art.ResetBody();
        if (art.IndexAt(0) != 0 || !art.Undo() || (art.IndexAt(0) & 15) != 5)
            throw new InvalidOperationException("Body reset or undo");
        art.SelectRole(true);
        if (art.IndexAt(0) != 0) throw new InvalidOperationException("Body changed goalkeeper");
        art.SelectRole(false);
        art.AddLayer();
        art.RenameLayer("Stripe");
        art.Choose(4);
        art.Paint(1);
        art.FinishStroke();
        art.Choose(7);
        art.Paint(2);
        art.FinishStroke();
        art.AddLayer(true);
        art.Choose(9);
        art.Paint(1);
        art.FinishStroke();
        art.MoveLayer(-1);
        if (art.IndexAt(1) != 4) throw new InvalidOperationException("Layer order");
        art.MoveLayer(1);
        art.MergeLayer();
        if (art.IndexAt(1) != 9 || !art.Undo()) throw new InvalidOperationException("Merge layers");
        art.DeleteLayer();
        if (art.IndexAt(1) != 4 || art.Art!.Drawing(0, 0, false)?.Layers.Count != 1)
            throw new InvalidOperationException("Delete layer");
        art.SelectTarget(6);
        art.AddLayer();
        art.Choose(10);
        art.Paint(0);
        art.FinishStroke();
        if ((art.IndexAt(0) & 15) != 10) throw new InvalidOperationException("Emblem overlay");
        art.SelectTarget(0);
    }

    private static void DrawingSmoke(Kunio.Client.TeamEditor.ArtEditorView paint)
    {
        paint.ClearFrame();
        int w = paint.PictureWidth;
        var pixels = paint.FramePixels!;
        paint.Choose(9);
        paint.SelectTool(ArtTool.Line);
        paint.DrawShape(new Vector2I(1, 1), new Vector2I(3, 3), false);
        if (pixels.Count(p => p == 9) != 3 || pixels[2 * w + 2] != 9) throw new InvalidOperationException("Line");
        paint.SelectTool(ArtTool.Select);
        paint.SelectArea(new Rect2I(1, 1, 3, 3));
        paint.CopyArea();
        paint.Flip(true);
        if (pixels[w + 1] != 0 || pixels[w + 3] != 9) throw new InvalidOperationException("Horizontal flip");
        paint.Flip(false);
        if (pixels[w + 1] != 9 || !paint.Place(new Vector2I(2, 1)) || pixels[w + 1] != 0 || pixels[w + 2] != 9 ||
            paint.Place(new Vector2I(w - 1, 1)) || pixels[3 * w + 4] != 9)
            throw new InvalidOperationException("Move and clipping");
        paint.BeginPaste();
        if (!paint.Place(new Vector2I(20, 1)) || pixels.Count(p => p == 9) != 6 ||
            !paint.Undo() || pixels.Count(p => p == 9) != 3 || !paint.Redo())
            throw new InvalidOperationException("Paste and history");
        paint.SelectTool(ArtTool.Replace);
        paint.Choose(10);
        paint.Paint(w + 2);
        paint.FinishStroke();
        if (pixels.Count(p => p == 10) != 6 || !paint.Undo() || pixels.Count(p => p == 9) != 6)
            throw new InvalidOperationException("Replace disconnected pixels");
        paint.SelectTool(ArtTool.Rectangle);
        paint.DrawShape(new Vector2I(4, 10), new Vector2I(10, 14), true);
        if (pixels.Count(p => p == 10) != 16 || pixels[12 * w + 6] != 0)
            throw new InvalidOperationException("Square");
        paint.SelectTool(ArtTool.Ellipse);
        paint.DrawShape(new Vector2I(10, 10), new Vector2I(18, 14), false);
        if (pixels[12 * w + 10] != 10 || pixels[10 * w + 14] != 10 || pixels[12 * w + 14] != 0)
            throw new InvalidOperationException("Ellipse");
        paint.SelectTool(ArtTool.Pencil);
    }

    private static void PaletteSmoke(Kunio.Client.TeamEditor.ArtEditorView art)
    {
        art.SelectTarget(0);
        art.Choose(2);
        if (art.BeginColour()) throw new InvalidOperationException("Shared palette is editable");
        art.Choose(7, secondary: true);
        art.Swap();
        if (art.Slot != 7 || art.Secondary != 2 || !art.BeginColour())
            throw new InvalidOperationException("Swap palette colours");
        var saved = art.Art!.ToBytes();
        art.PreviewHex("#3C8DD7");
        if (art.Colour(7) != new Color("3c8dd7") || !saved.SequenceEqual(art.Art.ToBytes()))
            throw new InvalidOperationException("Colour preview changed the draft");
        art.EndColour(false);
        if (!art.BeginColour()) throw new InvalidOperationException("Cancel palette preview");
        art.PreviewHex("broken");
        art.EndColour(true);
        if (!art.EditingColour) throw new InvalidOperationException("Invalid HEX accepted");
        art.PreviewHex("3c8dd7");
        art.EndColour(true);
        if (!art.Undo() || !saved.SequenceEqual(art.Art.ToBytes()) || !art.Redo())
            throw new InvalidOperationException("Undo colour edit");
        art.CopyPalette();
        art.SelectTarget(1);
        if (!art.PastePalette() || !art.Art.Colours[0].SequenceEqual(art.Art.Colours[1]) || art.PastePalette() ||
            !art.Undo() || !art.Redo()) throw new InvalidOperationException("Copy palette");
        art.SelectTarget(6);
        art.Choose(3);
        if (!art.BeginColour()) throw new InvalidOperationException("Edit emblem colour");
        art.PreviewHex("ec813d");
        art.EndColour(true);
        var before = art.Art.Emblem.ToArray();
        art.Choose(before[0] == 3 ? 5 : 3);
        int brush = art.Slot;
        art.Paint(0);
        art.Paint(1);
        art.FinishStroke();
        art.Choose(1);
        art.Pick(0);
        if (art.Slot != brush || !art.Undo() || !art.Art.Emblem.SequenceEqual(before))
            throw new InvalidOperationException("Sample colour or undo whole stroke");
        art.SelectTarget(0);
        if (art.Slot != 7 || art.Secondary != 2) throw new InvalidOperationException("Independent palettes");
        int k = Array.FindIndex(art.Cell!.Head, h => h >= 0);
        var initial = art.Art.ToBytes();
        art.Choose((art.IndexAt(k) & 15) == 7 ? 8 : 7);
        int chosen = art.Slot;
        art.Paint(k);
        art.FinishStroke();
        if ((art.IndexAt(k) & 15) != chosen || !art.Undo() || !initial.SequenceEqual(art.Art.ToBytes()))
            throw new InvalidOperationException("Head paint undo");
        art.Paint(0); // locked background cannot discard redo
        art.FinishStroke();
        if (!art.Redo() || !art.Undo()) throw new InvalidOperationException("Locked pixel consumed history");
    }

    // Use the reloaded team and the pack ROM for kickoff and all three phases, including the imported frame.
    private static void CustomSkillSmoke(Kunio.Game.Core.TeamRecord team)
    {
        var rom = KunioSession.Prg!;
        var config = new Kunio.Game.Core.Flow.MatchConfig(1, 0, team0: 5, team1: 3);
        var teams = Kunio.Game.Core.Flow.MatchStarter.Records(config, rom);
        teams[0] = team;
        var start = Kunio.Game.Core.Flow.MatchStarter.Start(config, rom, 0x2468, teams);
        var match = start.Match(rom, new Kunio.Game.Core.Flow.MatchRules(config));
        var pads = new byte[4];
        for (int step = 0; step < 190; step++)
        {
            pads[0] = (byte)(step >= 120 && step < 125 ? 128 : 0);
            match.Step(pads);
        }
        var skill = team.CustomSkills[0];
        var state = new Kunio.Game.Core.ClassicStepState { Teams = teams };
        var ram = new byte[Kunio.Game.Core.ClassicMatch.StateSize];
        var sample = new ClassicMatchState(ram);
        byte forward = new ClassicMatchState(match.Ram).Facing(0) >= 128 ? (byte)2 : (byte)1;
        var holding = match.SaveState();
        for (int step = 0; step <= skill.Duration; step++)
        {
            pads[0] = step == 0 ? (byte)(192 | forward) : forward;
            match.Step(pads);
            Kunio.Game.Core.ClassicMatch.LoadSnapshot(match.SaveState(), ram, state);
            if (state.Moves.Frame(teams, 0) != skill.At(step))
                throw new InvalidOperationException($"Custom skill step {step}, owner {sample.LastOwner}, character {sample.RosterIndex(0)}, action {sample.Movement(0):X2}");
        }
        if ((sample.Movement(0) & 127) != 0x21 || sample.LastOwner != 0) throw new InvalidOperationException("Run after custom skill");
        GD.Print($"KUNIO SMOKE CUSTOM SKILLS ok, {skill.Duration} steps, PNG={!skill.Phases[1].Pixels.IsEmpty}, run with ball");
        match.LoadState(holding);
        for (int step = 0; step < 13; step++)
        {
            pads[0] = (byte)(forward | (step == 0 ? 0xC8 : step == 6 ? 0x40 : 0));
            match.Step(pads);
            Kunio.Game.Core.ClassicMatch.LoadSnapshot(match.SaveState(), ram, state);
            var expected = step < 6 ? team.CustomSkills[1].At(step) : team.CustomSkills[2].At(step - 6);
            if (state.Moves.Frame(teams, 0) != expected || (step >= 3 && sample.HeightLow(0) == 0))
                throw new InvalidOperationException($"Jump and air skill at step {step}, action {sample.Movement(0):X2}, height {sample.HeightLow(0)}");
        }
        GD.Print("KUNIO SMOKE AIR SKILLS ok, run-up, jump, midair redirect and free flight");
        new ClassicMatchEditor(holding).TransferPossession(0, 2);
        foreach (var attack in team.CustomSkills.Skip(3))
        {
            match.LoadState(holding);
            for (int step = 0; step < 3; step++)
            {
                pads[0] = (byte)(forward | (attack.Direction & 8) | (step == 0 ? attack.Buttons : 0));
                match.Step(pads);
            }
            Kunio.Game.Core.ClassicMatch.LoadSnapshot(match.SaveState(), ram, state);
            if (state.Moves.Frame(teams, 0) != attack.Phases[1] || attack.Jumps != (sample.HeightLow(0) > 0))
                throw new InvalidOperationException($"Attack {attack.Name} did not reach its active phase");
        }
        GD.Print("KUNIO SMOKE ATTACK SKILLS ok, power, slide and jumping strike");
    }

    // E27.h: "+ Новый" from Brazil's $1D (same flight as the original), a phase changed, exported and imported back with own art, saved
    // into my-teams, given to the shown team's kicker, the team saved with the ref; deleting the super is refused while the team uses it.
    private static string OwnSuperSmoke(Kunio.Client.TeamEditor.TeamEditorView view, string mods, Kunio.Game.Core.Shots.ShotPath brazil, out bool ok)
    {
        var supers = view.Supers;
        var steps = new System.Collections.Generic.List<string>();
        supers.SelectSuper(0x1D);
        ok = supers.NewSuper() && supers.Custom is { } draft && supers.Path is { } same && same.Frames.Count == brazil.Frames.Count
            && same.Frames.Zip(brazil.Frames).All(f => f.First.X == f.Second.X && f.First.Y == f.Second.Y && f.First.Z == f.Second.Z);
        steps.Add($"new {(ok ? "same flight" : "differs")}");
        if (!ok) return string.Join(", ", steps);
        supers.Custom!.Phases[0].AimY = -0x40;
        supers.Changed(now: true);
        ok &= supers.Path is { } bent && bent.Frames.Count > 0 && bent.Frames.Zip(brazil.Frames).Any(f => f.First.Y != f.Second.Y);
        steps.Add("phase bent");
        string png = System.IO.Path.Combine(mods, "own-super.png");
        ok &= supers.Export(png) && supers.ImportArt(png) && supers.Custom is { OwnArt: true } && supers.CustomDirty;
        steps.Add($"art {(ok ? "imported" : "failed")}");
        string key = supers.CustomKey ?? "";
        ok &= key == "my-teams/super-1" && supers.SaveCustom() && KunioSession.Content!.Teams.FindSuper(key) is { ArtPng: not null };
        steps.Add($"saved {key}");
        ok &= supers.SelectCustom(key) && supers.Path is { } own && own.Frames.Count > 0 && own.Frames[0].Super == Kunio.Game.Core.Shots.SuperTable.FirstId;
        ok &= supers.AssignToKicker() && view.Draft?.Characters[0].SuperRef == key && view.Save();
        var team = KunioSession.Content!.Teams.Find("my-teams/team-1");
        ok &= team?.Record.CustomSuper(Kunio.Game.Core.Flow.Teams.FirstCharacter(team.ClassicIndex))?.Key == key;
        steps.Add($"given to {team?.StableId}");
        ok &= supers.SelectCustom(key) && !supers.DeleteCustom() && KunioSession.Content.Teams.FindSuper(key) != null;
        steps.Add("delete refused while used");
        return string.Join(", ", steps);
    }
}
