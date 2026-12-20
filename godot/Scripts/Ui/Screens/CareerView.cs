using System;
using System.IO;
using System.Text.Json;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Ui.Screens;

public partial class CareerView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Career.tscn";

    public override void _Process(double delta)
    {
        if (Screen is CareerScreen screen) screen.Frame++;
        base._Process(delta);
    }

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        var career = KunioSession.Career;
        bool returning = career != null, badSave = false;
        string path = ProjectSettings.GlobalizePath("user://classic-career.json");
        if (ReadPads && career == null && File.Exists(path))
        {
            try
            {
                if (new FileInfo(path).Length > 65536) throw new InvalidDataException("Career save too large.");
                var data = JsonSerializer.Deserialize<CareerSave>(File.ReadAllText(path));
                career = ClassicCareer.Load(KunioSession.Prg!, data!);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or
                ArgumentException or InvalidOperationException or InvalidDataException)
            {
                badSave = true;
                GD.PushWarning($"Cannot load classic career: {e.Message}");
            }
        }
        bool Save(ClassicCareer game)
        {
            if (!ReadPads) return true;
            try
            {
                File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(game.Save()));
                File.Move(path + ".tmp", path, true);
                return true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                GD.PushWarning($"Cannot save classic career: {e.Message}");
                return false;
            }
        }
        var screen = new CareerScreen(ClientText.For(settings), KunioSession.Prg!, career, returning, badSave, Save);
        screen.Exit += () =>
        {
            if (!ReadPads) return;
            KunioSession.ResetGame();
            GetTree().ChangeSceneToFile(OptionsScreen.BootScene);
        };
        screen.Kickoff += ram =>
        {
            if (!ReadPads) return;
            KunioSession.Career = screen.Career;
            KunioSession.StartState = ram;
            GetTree().ChangeSceneToFile("res://Scenes/Match.tscn");
        };
        return screen;
    }

    // Same menu actions as a player. Never read or replace a player's save from a smoke test.
    internal static void Smoke(Node parent, string? shots)
    {
        var view = new CareerView { ReadPads = false };
        parent.AddChild(view);
        try
        {
            var screen = (CareerScreen)view.Screen;
            byte[] pads = new byte[4];
            void Tap(byte b) { pads[0] = b; screen.Update(pads); pads[0] = 0; screen.Update(pads); }
            void Check(CareerScreen.Page page)
            {
                if (screen.Current != page) throw new InvalidOperationException($"Career expected {page}");
                view.Redraw();
                if (shots != null) view.SavePng(Path.Combine(shots, $"career-{page}.png"));
            }
            Check(CareerScreen.Page.Home);
            Tap(PadBits.A);
            Check(CareerScreen.Page.League);
            Tap(PadBits.Down);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Locker);
            Tap(PadBits.Down);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Squad);
            Tap(PadBits.A);
            Tap(PadBits.Right);
            Tap(PadBits.A);
            Tap(PadBits.B);
            Tap(PadBits.Down);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Talk);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Profile);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Reply);
            if (screen.Career!.Mood(6) == 8) throw new InvalidOperationException("Conversation had no effect");
            Tap(PadBits.A);
            Tap(PadBits.Down);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Gifts);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Given);
            if (!screen.Career.Equipped(6, CareerItem.Towel)) throw new InvalidOperationException("Missing gift");
            Tap(PadBits.A);
            Tap(PadBits.B);
            Check(CareerScreen.Page.Profile);
            Tap(PadBits.B);
            Tap(PadBits.B);
            Tap(PadBits.Down);
            Tap(PadBits.Down);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Phone);
            Tap(PadBits.Down);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Call);
            Tap(PadBits.B);
            Tap(PadBits.B);
            Tap(PadBits.Up);
            Tap(PadBits.A);
            Tap(PadBits.Right);
            Tap(PadBits.B);
            if (screen.Career.Shape != Formation.F212) throw new InvalidOperationException("Cancelled tactics were applied");
            Tap(PadBits.A);
            Tap(PadBits.Right);
            Tap(PadBits.Down);
            Tap(PadBits.Left);
            Check(CareerScreen.Page.Tactics);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Locker);
            byte[]? kickoff = null;
            screen.Kickoff += state => kickoff = state;
            Tap(PadBits.Start);
            if (kickoff == null || kickoff[0x532] != 6 || kickoff[0x57] != 0x81 || kickoff[0x530] != 1 || kickoff[0x5D3] != 0x54)
                throw new InvalidOperationException("Career squad or match failed");
            var career = screen.Career!;
            for (int half = 0; half < 2; half++)
            {
                // Short fixture with a goal already scored. Use the actual pack and both field transitions.
                kickoff[0x52E] = 1;
                MatchStarter.SetClock(kickoff, 1);
                using var field = new Video.PpuFrameSource(KunioSession.Prg!, KunioSession.Chr!, kickoff,
                    Kunio.Game.Core.ClassicViewRule.Wide) { Hud = ClientText.Hud(view.Settings) };
                if (KunioSession.SpriteImage is { } art && KunioSession.Palette is { } palette)
                    field.UseT358Players(art, palette);
                for (int i = 0; i < 2500 && field.Ram[0x58] == 0; i++)
                {
                    pads[0] = i % 20 == 0 ? PadBits.A : (byte)0;
                    field.Step(pads);
                    field.DropQueued();
                }
                if (!career.LeaveField(field.Ram) || career.HalfTime != (half == 0))
                    throw new InvalidOperationException($"Career half {half + 1} stalled");
                if (half == 0)
                {
                    screen = new CareerScreen(ClientText.For(view.Settings), KunioSession.Prg!, career, true, false,
                        _ => throw new InvalidOperationException("Unexpected mid-match save"));
                    if (screen.Current != CareerScreen.Page.Locker) throw new InvalidOperationException("Half-time locker missing");
                    screen.Kickoff += state => kickoff = state;
                    Tap(PadBits.Up);
                    Tap(PadBits.Up);
                    Tap(PadBits.A);
                    Tap(PadBits.Right);
                    Tap(PadBits.A);
                    Tap(PadBits.Start);
                    if (kickoff[0x530] != 2 || kickoff[0x5D3] != 0x54)
                        throw new InvalidOperationException("Second half lost tactics");
                }
            }
            var restored = ClassicCareer.Load(KunioSession.Prg!,
                JsonSerializer.Deserialize<CareerSave>(JsonSerializer.Serialize(career.Save()))!);
            if (restored.Count != 1 || restored.Meetings(1) != 1 || restored.Player(0) != 6 ||
                restored.Shape != Formation.F221 || restored.Plan != 0x54)
                throw new InvalidOperationException("Career save lost the team or result");
            GD.Print("KUNIO SMOKE CAREER ok");
        }
        finally { view.QueueFree(); }
    }
}
