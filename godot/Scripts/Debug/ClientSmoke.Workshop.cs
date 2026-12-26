using System;
using System.Linq;
using Godot;
using Kunio.Client.Input;
using Kunio.Game.Content.Packs;
using Kunio.Game.Content.Statistics;
using Kunio.Game.Core.Flow;
using MovePreset = Kunio.Client.TeamEditor.SkillsView.Preset;

namespace Kunio.Client.Boot;

internal sealed partial class ClientSmoke
{
    /// <summary>E7.k: the team editor over the base pack and a mods folder holding the smoke mod: every team listed, the mod team's sheet.</summary>
    private void TeamEditorSmoke(string packPath)
    {
        string mods = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kunio-smoke-mods-" + System.Guid.NewGuid().ToString("N"));
        ResolvedContent? saved = KunioSession.Content;
        var (savedPrg, savedRom, savedRomPath, savedSource) = (KunioSession.Prg, KunioSession.Rom, KunioSession.RomPath, KunioSession.SourceName);
        Kunio.Client.TeamEditor.TeamEditorView? view = null;
        try
        {
            WriteSmokeMod(System.IO.Path.Combine(mods, "smoke"));
            System.IO.Directory.CreateDirectory(System.IO.Path.Combine(mods, "broken"));
            System.IO.File.WriteAllText(System.IO.Path.Combine(mods, "broken", "manifest.json"), "{");
            KunioSession.Content = ModSet.Load(packPath, mods, null, out var skipped);
            Kunio.Client.TeamEditor.TeamEditorView.ModsDir = mods;
            RomPicker.PackPath = packPath;
            view = GD.Load<PackedScene>(Kunio.Client.TeamEditor.TeamEditorView.ScenePath).Instantiate<Kunio.Client.TeamEditor.TeamEditorView>();
            _host.AddChild(view);
            view.Stadiums.Smoke();
            Audio.StadiumSoundSmoke.Check();
            if (System.Environment.GetEnvironmentVariable("KUNIO_TEST_NSF") is { Length: > 0 } path)
                NsfSmoke(view.LibraryView, path);
            int last = view.Teams.Count - 1;
            view.Select(last);
            var wolves = view.Draft;
            bool ok = view.Teams.Count == 15 && skipped.Count == 1 && view.Entry?.StableId == "smoke/wolves"
                && wolves != null && wolves.Characters.All(c => c.Hp == 0x77);
            view.Select(5);
            if (view.Skills.NewSkill()) throw new InvalidOperationException("Classic team skills must be read only");
            if (view.ArtView.BeginColour()) throw new InvalidOperationException("Classic palette must be read only");
            ok &= view.Entry?.StableId == "classic/brazil" && !view.Save();                 // a classic team is read-only
            var shot = view.Preview;                                                // E7.q: Brazil's bouncing super, run by Core
            ok &= shot != null && shot.Super == 0x1D && shot.Chain.Count > 1 && shot.End == Kunio.Game.Core.Shots.ShotEnd.Goal;
            int looks = view.Supers.BallLooks;                                     // E27.c: the supers tab plays the ball's own frames
            ok &= view.Supers.Super == 0x1D && looks > 1;
            string superPng = System.IO.Path.Combine(mods, "brazil-super.png");        // E27.d: the export writes the sheet and the JSON
            bool exported = view.Supers.Export(superPng) && System.IO.File.Exists(System.IO.Path.ChangeExtension(superPng, ".json"))
                && System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.ChangeExtension(superPng, ".json")), Kunio.Game.Content.TeamFiles.JsonNotes.ReadOptions).RootElement.GetProperty("path").GetArrayLength() == shot!.Frames.Count;
            ok &= exported;
            int roster = view.Roster.Frame;                                         // E27.a: the roster stands in movement $01's frame
            ok &= KunioSession.SpriteImage == null || roster >= 0;

            view.NewTeam();                                                         // E7.l: a new team from Brazil, saved, then deleted
            view.Draft!.NameEn = "Smoke"; view.Draft.NameRu = "Дым"; view.Draft.Characters[0].Hp = 0x42;
            var artView = view.ArtView;                                             // E7.v: the template round trip, then one head pixel
            bool art = KunioSession.SpriteImage is not { } image || artView.Art is { } a0
                && artView.Import(Kunio.Game.Content.TeamFiles.TeamArtSheet.Export(image, a0, 5))
                && a0.ToBytes().AsSpan().SequenceEqual(Kunio.Game.Core.Sprites.TeamArt.FromImage(image, 5).ToBytes());
            artView.Art?.SetHeadPixel(0, 0, 0, 0, artView.Art.HeadPixel(0, 0, 0, 0) ^ 1);
            if (artView.Art != null) { PaletteSmoke(artView); LayerSmoke(artView); }
            int states = artView.Animations.States.Count;                           // E7.r: the match states with their frames
            art &= KunioSession.SpriteImage == null || states >= 20 && artView.Animations.States.All(s => s.Frames.Count > 0);
            if (!view.Skills.NewSkill()) throw new InvalidOperationException("New custom skill");
            view.Skills.Assign(0, true);
            view.Skills.Assign(2, true);
            view.Skills.SelectPhase(1);
            view.Skills.DuplicatePhase();
            view.Skills.RemovePhase();
            view.Skills.SelectPhase(1);
            view.Skills.StepPreview();
            if (KunioSession.SpriteImage != null)
            {
                byte[] png = view.Skills.ExportPng();
                if (!view.Skills.ImportPng(png) || view.Skills.ImportPng([0, 1]))
                    throw new InvalidOperationException("Skill PNG round trip");
                if (!view.Skills.PreparePainter() || view.Skills.Painter is not { } paint)
                    throw new InvalidOperationException("Open skill frame painter");
                var previous = view.Draft!.CustomSkills[0].Phases[1].Pixels!.ToArray();
                paint.ClearFrame();
                if (view.Skills.ApplyPainting() || !paint.Undo() || !paint.FramePixels!.SequenceEqual(previous))
                    throw new InvalidOperationException("Empty frame or undo");
                DrawingSmoke(paint);
                if (!view.Skills.PreparePainter() || !paint.FramePixels!.SequenceEqual(previous))
                    throw new InvalidOperationException("Cancelled drawing leaked into phase");
                paint.AddLayer();
                paint.RenameLayer("Stripe");
                paint.Choose(11);
                paint.Paint(0);
                paint.Paint(1);
                paint.FinishStroke();
                if (!paint.BeginColour()) throw new InvalidOperationException("Frame palette");
                paint.PreviewHex("318AF7");
                paint.EndColour(true);
                artView.SelectTarget(6); // Graphics may still be showing the emblem while editing a skill.
                if (!previous.SequenceEqual(view.Draft.CustomSkills[0].Phases[1].Pixels!) ||
                    !view.Skills.ApplyPainting() || view.Draft.CustomSkills[0].Phases[1].Pixels![0] != 11)
                    throw new InvalidOperationException("Frame working copy");
                if (!artView.Undo() || artView.Character != paint.Character || !artView.Redo())
                    throw new InvalidOperationException("Skill palette undo target");
                if (!view.Skills.PreparePainter() || paint.FrameLayers == null || paint.FramePixels![1] != 11)
                    throw new InvalidOperationException("Reopening painted layers");
                paint.SelectLayer(0);
                paint.SetLayerVisibility(false);
                if (!paint.FramePixels.SequenceEqual(previous) || !paint.Undo() || paint.FramePixels[0] != 11)
                    throw new InvalidOperationException("Original skill frame underneath layer");
                if (!view.Skills.CopyFrame()) throw new InvalidOperationException("Copy skill frame");
            }
            if (!view.Skills.NewSkill(Kunio.Client.TeamEditor.SkillsView.Preset.Jump)) throw new InvalidOperationException("New jump");
            view.Skills.Assign(0, true);
            view.Skills.SelectPhase(1);
            if (view.Skills.PreviewHeight != 4) throw new InvalidOperationException("Jump takeoff preview");
            view.Skills.DuplicatePhase();
            if (view.Draft!.CustomSkills[1].Phases[2].Jump != Kunio.Game.Core.Flow.SkillJump.Normal)
                throw new InvalidOperationException("Duplicate takeoff phase");
            view.Skills.RemovePhase();
            if (KunioSession.SpriteImage != null)
            {
                var phases = view.Draft.CustomSkills[1].Phases;
                var jump = phases[1];
                byte[] original = view.Draft.CustomSkills[0].Phases[1].Pixels!;
                int duration = jump.Steps, speed = jump.Speed;
                if (!view.Skills.MovePhase(1, 0) || phases[0] != jump || !view.Skills.PasteFrame() ||
                    jump.Steps != duration || jump.Speed != speed || jump.Jump != SkillJump.Normal ||
                    jump.Pixels == null || jump.Pixels == original || !jump.Pixels.SequenceEqual(original) ||
                    !view.Skills.MovePhase(0, 1) || phases[1] != jump || view.Skills.MovePhase(1, 3))
                    throw new InvalidOperationException("Timeline move or frame-only transfer");
            }
            if (!view.Skills.NewSkill(Kunio.Client.TeamEditor.SkillsView.Preset.Air)) throw new InvalidOperationException("New air skill");
            view.Skills.Assign(0, true);
            if (view.Skills.PreviewHeight <= 4) throw new InvalidOperationException("Air preview");
            foreach (var preset in new[] { MovePreset.Strike, MovePreset.Slide, MovePreset.Knee })
            {
                if (!view.Skills.NewSkill(preset)) throw new InvalidOperationException($"New attack {preset}");
                view.Skills.Assign(0, true);
                view.Skills.SelectPhase(1);
                view.Skills.DuplicatePhase();
                var phases = view.Draft!.CustomSkills[^1].Phases;
                if (phases[1].Attack != phases[2].Attack || phases[1].Effect != phases[2].Effect)
                    throw new InvalidOperationException("Duplicate attack phase");
                view.Skills.RemovePhase();
            }
            bool stored = view.Save();
            var made = view.Entry;
            if (made?.Record.CustomSkills is not [{ Characters: 5, Phases.Count: 3 } move, { Phases.Count: 3 } leap, { InAir: true },
                    var strike, var slide, var knee] || leap.Phases[1].Jump != SkillJump.Normal ||
                strike.Phases[0].Sound != SkillSound.Swing || strike.Phases[1].Attack != SkillAttack.Power ||
                slide.Phases[1] is not { Attack: SkillAttack.Slide, Effect: SkillEffect.Speed } ||
                knee.Phases[1] is not { Attack: SkillAttack.Strike, Jump: SkillJump.Normal, Effect: SkillEffect.Spark } ||
                KunioSession.SpriteImage != null && move.Phases[1].Pixels.IsEmpty || view.Draft!.CustomSkills.Count != 6)
                throw new InvalidOperationException("Skill was not reloaded: " + view.Status);
            if (KunioSession.SpriteImage != null)
            {
                if (move.Phases[1].Pixels[0] != 11 || move.Phases[1].Pixels[1] != 11 ||
                    !leap.Phases[1].Pixels.SequenceEqual(move.Phases[1].Pixels) ||
                    artView.Colour(2 * 16 + 11) != new Color("318af7") ||
                    artView.Colour(7) != new Color("3c8dd7") || artView.Colour(16 + 7) != new Color("3c8dd7") ||
                    artView.Colour(Kunio.Game.Content.TeamFiles.TeamArtSheet.EmblemIndex + 3) != new Color("ec813d"))
                    throw new InvalidOperationException("Saved art or frame changed after reload");
                GD.Print("KUNIO SMOKE PALETTE ok, preview, HEX, cancel, undo, picker, copy, emblem and skill frame reloaded");
                GD.Print("KUNIO SMOKE DRAWING ok, shapes, replace, selection, flip, move, paste, phase order and frame transfer");
                var registered = KunioSession.ArtTeam(made);
                var cell = KunioSession.SpriteImage.PaintedFrame(registered, 0, 0, false).Span;
                if (cell.IsEmpty || cell[0] != 5 || cell[1] != 4 ||
                    !KunioSession.SpriteImage.PaintedFrame(registered, 0, 0, true).IsEmpty ||
                    artView.Art!.Drawing(0, 0, false)?.Layers.Single().Name != "Stripe" ||
                    artView.Art.BadgeLayers.Layers.Single().Pixels[0] != 10 ||
                    move.Phases[1].Layers.IsEmpty || !leap.Phases[1].Layers.SequenceEqual(move.Phases[1].Layers) ||
                    view.Draft.CustomSkills[1].Phases[1].Layers == null)
                    throw new InvalidOperationException("Layered team lost its editable art");
                GD.Print("KUNIO SMOKE LAYERS ok, body, keeper, emblem, skill layers and registered match art reloaded");
                if (Kunio.Client.Ui.MenuSprites.Create(KunioSession.SpriteImage) is { } menu)
                {
                    var rgb = new byte[SkillPhase.Width * SkillPhase.Height * 3];
                    var player = new Kunio.Client.Ui.UiObject(0, 0, SkillPhase.AnchorX, SkillPhase.AnchorY, registered, Facing: true);
                    menu.Draw(rgb, SkillPhase.Width, SkillPhase.Height, new[] { player });
                    if (!rgb.AsSpan(6, 3).SequenceEqual(artView.Art.Colours[0].AsSpan(0, 3)))
                        throw new InvalidOperationException("Layered menu sprite did not use the player's palette");
                }
            }
            CustomSkillSmoke(made.Record);
            ok &= stored && view.Teams.Count == 16 && made?.StableId == "my-teams/team-1" && made.ClassicIndex == 5
                && made.Record.Roster(Kunio.Game.Core.Flow.Teams.FirstCharacter(5), 0) == 0x42 && KunioSession.Content!.Teams.Find("my-teams/team-1") != null
                && art && (KunioSession.SpriteImage == null || made.ArtData != null && KunioSession.ArtTeam(made) >= Kunio.Game.Core.Sprites.T358SpriteImage.Teams);
            string superSteps = OwnSuperSmoke(view, mods, shot!, out bool superOk);       // E27.h: a custom super made, saved, given, refused deletion
            ok &= superOk;
            ok &= view.Entry?.Record.CustomSkills.Count == 6;
            bool deleted = view.Delete();
            ok &= deleted && view.Teams.Count == 15;
            bool superGone = view.Supers.SelectCustom("my-teams/super-1") && view.Supers.DeleteCustom() && KunioSession.Content!.Teams.Supers.Count == 0;
            ok &= superGone && !System.IO.Directory.Exists(System.IO.Path.Combine(mods, "my-teams"));
            if (!ok) throw new InvalidOperationException($"team editor: teams={view.Teams.Count} skipped={skipped.Count} entry={view.Entry?.StableId} shot={shot?.Super}/{shot?.End} looks={looks} exported={exported} roster={roster} saved={stored} art={art} states={states} super=[{superSteps}] deleted={deleted} superGone={superGone} status='{view.Status}'");
            GD.Print($"KUNIO SMOKE TEAM EDITOR ok: {view.Teams.Count} teams, skipped '{skipped[0].Split(':')[0]}', Brazil's super ${shot!.Super:X2} {shot.Frames.Count} frames {shot.End} {looks} ball looks (exported), {states} animation states, roster frame ${roster:X2}, new team with own art saved and deleted; own super: {superSteps}");
        }
        finally
        {
            if (view != null) { _host.RemoveChild(view); view.QueueFree(); }
            Kunio.Client.TeamEditor.TeamEditorView.ModsDir = "";
            Audio.Soundtrack.Reload(RomPicker.ModsFolder());
            KunioSession.Content = saved;                                       // E7.t: the editor's reload replaced the whole session
            (KunioSession.Prg, KunioSession.Rom, KunioSession.RomPath, KunioSession.SourceName) = (savedPrg, savedRom, savedRomPath, savedSource);
            try { System.IO.Directory.Delete(mods, true); } catch (System.IO.IOException) { }
        }
    }
}
