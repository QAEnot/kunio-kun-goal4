using Kunio.Game.Core;
using System;
using System.IO;
using System.Text.Json;
using Godot;
using Kunio.Client.Boot;
using Kunio.Client.Input;
using Kunio.Client.Settings;
using Kunio.Game.Core.Flow;
using Kunio.Game.Presentation.Modern;

namespace Kunio.Client.Ui.Screens;

public partial class CareerView : UiScreenView
{
    public const string ScenePath = "res://Scenes/Ui/Career.tscn";

    public override void _Process(double delta)
    {
        if (Screen is CareerScreen screen) screen.Frame++;
        base._Process(delta);
    }

    // The smoke uses a unique temporary slot and passes the live match directly, without changing KunioSession.
    private string? _testSlot;
    private ClassicCareer? _testMatch;

    protected override UiScreen CreateScreen(ClientSettings settings)
    {
        var career = ReadPads ? KunioSession.Career : _testMatch;
        bool returning = career != null, badSave = false;
        string? path = ReadPads ? ProjectSettings.GlobalizePath("user://classic-career.json") : _testSlot;
        if (career == null && path != null && File.Exists(path))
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
            if (path == null) return true;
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
        screen.ExtraMusic = KunioSession.SoundImage != null;
        screen.Preview += tune =>
        {
            if (ReadPads) MusicView.Preview(Audio.MenuMusic.Get(this), tune);
        };
        screen.RememberMusic = ReadPads;
        screen.Exit += () =>
        {
            if (!ReadPads) return;
            KunioSession.ResetGame();
            GetTree().ChangeSceneToFile(OptionsScreen.BootScene);
        };
        screen.Kickoff += ram =>
        {
            if (!ReadPads) return;
            LockerRoomView.Track = screen.Track;
            KunioSession.Career = screen.Career;
            KunioSession.StartState = ram;
            GetTree().ChangeSceneToFile("res://Scenes/Match.tscn");
        };
        return screen;
    }

    // Same menu actions as a player. Never read or replace a player's save from a smoke test.
    internal static void Smoke(Node parent, string? shots)
    {
        string slot = Path.Combine(Path.GetTempPath(), $"kunio-career-{Guid.NewGuid():N}.json");
        var view = new CareerView { ReadPads = false, _testSlot = slot };
        string reports = Directory.CreateTempSubdirectory("kunio-career-reports-").FullName;
        Kunio.Game.Core.IMatchObserver? held = null;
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
            Check(CareerScreen.Page.Setup);
            Tap(PadBits.A);
            Check(CareerScreen.Page.League);
            Tap(PadBits.Select);
            Check(CareerScreen.Page.History);
            Tap(PadBits.B);
            Tap(PadBits.Down);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Locker);
            Tap(PadBits.Right);
            Tap(PadBits.Down);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Weather);
            Tap(PadBits.B);
            Tap(PadBits.Down);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Music);
            Tap(PadBits.Right);
            Tap(PadBits.Down);
            Tap(PadBits.Down);
            Tap(PadBits.A);
            Tap(PadBits.Left);
            Tap(PadBits.Up);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Squad);
            Kunio.Client.Boot.ClientSmoke.DragSmoke(view, 37, 54, 152, 54, "bench");
            if (screen.Career!.Player(0) != 6 || screen.Career.Player(6) != 0) throw new InvalidOperationException("Bench drag");
            Kunio.Client.Boot.ClientSmoke.DragSmoke(view, 152, 54, 37, 54);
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
            Kunio.Client.Boot.ClientSmoke.DragSmoke(view, 30, 50 + screen.Career!.FirstItem * 11, 120, 34, "gift");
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
            Kunio.Client.Boot.ClientSmoke.DragSmoke(view, 128, 46, 56, 71);
            Tap(PadBits.B);
            if (screen.Career.Shape != Formation.F212 || screen.Career.Player(0) != 6) throw new InvalidOperationException("Cancelled tactics were applied");
            Tap(PadBits.A);
            Tap(PadBits.Right);
            Tap(PadBits.Down);
            Tap(PadBits.Left);
            Check(CareerScreen.Page.Tactics);
            int defender = screen.Career.Player(4), keeper = screen.Career.Player(5);
            Kunio.Client.Boot.ClientSmoke.DragSmoke(view, 80, 71, 56, 71);
            Tap(PadBits.A);
            Check(CareerScreen.Page.Locker);
            if (screen.Career.Player(4) != keeper || screen.Career.Player(5) != defender)
                throw new InvalidOperationException("Applied career tactics lost the swap");
            byte[]? kickoff = null;
            screen.Kickoff += state => kickoff = state;
            Tap(PadBits.Start);
            var opening = new ClassicMatchState(kickoff);
            if (kickoff == null || opening.RosterIndex(0) != 6 || opening.Mode != 0x81 ||
                (byte)opening.Team(0).Formation != 1 || opening.Team(0).Tactics != 0x54)
                throw new InvalidOperationException("Career squad or match failed");
            var career = screen.Career!;
            void ReturnToMenu(ClassicCareer? match)
            {
                view.QueueFree();
                view = new CareerView { ReadPads = false, _testSlot = slot, _testMatch = match };
                parent.AddChild(view);
                screen = (CareerScreen)view.Screen;
                screen.Kickoff += state => kickoff = state;
            }
            void PlayHalf(int half)
            {
                // Short fixture with a goal already scored. Use the actual pack and both field transitions.
                byte[] state = kickoff ?? throw new InvalidOperationException("No career kickoff");
                kickoff = null;
                new ClassicMatchEditor(state).SetScore(0, 1);
                MatchStarter.SetClock(state, 1);
                using var field = new Video.PpuFrameSource(KunioSession.Prg!, KunioSession.Chr!, state,
                    Kunio.Game.Core.ClassicViewRule.Wide)
                {
                    Hud = ClientText.Hud(view.Settings), Sound = KunioSession.SoundImage
                };
                var art = KunioSession.SpriteImage;
                Loop.MatchRunner.ObserveCareer(field, career, view.Settings, reports, held);
                held = null;
                var palette = KunioSession.Palette;
                var stadium = KunioSession.Stadium;
                if (palette != null) field.UseClassicArt(art, palette, stadium);
                var pixels = new byte[field.Width * field.Height];
                var colours = new byte[Video.PpuFrameSource.ExtraColours];
                bool checkKits = art != null && palette != null;
                bool checkBreak = checkKits && half == 0 && stadium != null;
                void SaveFrame(string name)
                {
                    if (shots == null || palette == null) return;
                    var rgb = new byte[pixels.Length * 3];
                    new Video.NesPalette(palette).ToRgb(pixels, rgb, colours);
                    using var frame = Image.CreateFromData(field.Width, field.Height, false, Image.Format.Rgb8, rgb);
                    frame.SavePng(Path.Combine(shots, name + ".png"));
                }
                for (int i = 0; i < 2500 && field.ReadState().Screen == 0; i++)
                {
                    pads[0] = i % 20 == 0 ? PadBits.A : (byte)0;
                    field.Step(pads);
                    // Wait for live play, past the pitch fade-in.
                    while (checkKits && field.ReadState().Subscreen == 2 && field.TryTake(pixels, null, colours))
                    {
                        if (!field.TakenField || !CheckFieldKits(art!, pixels, colours, half)) continue;
                        SaveFrame($"career-field-{half + 1}");
                        checkKits = false;
                    }
                    // The running figures at half-time require both pack assets. Only the
                    // T358 figures use indices above the NES palette on this screen.
                    while (checkBreak && field.ReadState() is { Subscreen: 8, FadeFlags: 0x80 } && field.TryTake(pixels, null, colours))
                    {
                        if (!field.TakenStadium || !pixels.AsSpan().ContainsAnyInRange((byte)SpritePalettes.FirstColour, byte.MaxValue)) continue;
                        SaveFrame("career-half-time");
                        checkBreak = false;
                    }
                    field.DropQueued();
                }
                if (checkKits) throw new InvalidOperationException($"Career shirts never visible in half {half + 1}");
                if (checkBreak) throw new InvalidOperationException("Missing T358 half-time figures in career");
                if (!career.LeaveField(field.Ram) || career.HalfTime != (half == 0))
                    throw new InvalidOperationException($"Career half {half + 1} stalled");
                held = field.LeaveCareer(career.HalfTime);
                if ((held != null) != career.HalfTime) throw new InvalidOperationException("Career recorder lost");
                ReturnToMenu(career);
            }
            if (new ClassicMatchState(kickoff).FieldTune != 3) throw new InvalidOperationException("Career tune not applied");
            string saved = File.ReadAllText(slot);
            for (int half = 0; half < 2; half++)
            {
                PlayHalf(half);
                if (half == 0)
                {
                    if (screen.Current != CareerScreen.Page.Locker) throw new InvalidOperationException("Half-time locker missing");
                    Tap(PadBits.Right);
                    Tap(PadBits.Up);
                    Tap(PadBits.A);
                    Tap(PadBits.Right);
                    Tap(PadBits.A);
                    Tap(PadBits.Start);
                    var next = new ClassicMatchState(kickoff);
                    if (saved != File.ReadAllText(slot) || kickoff == null || (byte)next.Team(0).Formation != 2 || next.Team(0).Tactics != 0x54)
                        throw new InvalidOperationException("Second half lost tactics");
                }
            }
            Check(CareerScreen.Page.Result);
            var archive = Kunio.Game.Content.Statistics.ReviewEntry.Archive(reports);
            if (archive.Length != 1 || archive[0].Report.Mode != "career" ||
                Directory.GetFiles(Path.Combine(reports, "reports"), "карьера_*.html").Length != 1)
                throw new InvalidOperationException("Expected one career report across both halves");
            ReturnToMenu(null);
            var restored = screen.Career ?? throw new InvalidOperationException("Cannot resume career from disk");
            if (restored.Count != 1 || restored.Meetings(1) != 1 || restored.Player(0) != 6 ||
                restored.Shape != Formation.F221 || restored.Plan != 0x54)
                throw new InvalidOperationException("Career save lost the team or result");
            if (System.Environment.GetEnvironmentVariable("KUNIO_CAREER_SEASON") == "1")
            {
                career = restored;
                Tap(PadBits.A);
                while (career.End == CareerEnd.None)
                {
                    if (career.Count >= 40) throw new InvalidOperationException("Season did not end");
                    if (!career.Cup)
                    {
                        if (career.Qualified) Tap(PadBits.A);
                        else
                        {
                            int opponent = (career.Count + 1) % ClassicCareer.TeamsCount;
                            for (int i = 0; i < opponent; i++) Tap(PadBits.Down);
                            Tap(PadBits.A);
                        }
                    }
                    if (career.Cup)
                    {
                        Check(CareerScreen.Page.Draw);
                        Tap(PadBits.A);
                    }
                    Tap(PadBits.Start);
                    PlayHalf(0);
                    Tap(PadBits.Start);
                    PlayHalf(1);
                    Tap(PadBits.A);
                }
                Check(CareerScreen.Page.Ending);
                if (career.End != CareerEnd.Champion) throw new InvalidOperationException("Cup not won");
                Tap(PadBits.A);
                Check(CareerScreen.Page.History);
                Tap(PadBits.Right);
                Tap(PadBits.B);
                Tap(PadBits.Down);
                Tap(PadBits.A);
                Check(CareerScreen.Page.Draw);
                ReturnToMenu(null);
                Tap(PadBits.A);
                Check(CareerScreen.Page.Ending);
                Tap(PadBits.B);
                Tap(PadBits.Down);
                Tap(PadBits.A);
                Check(CareerScreen.Page.Confirm);
                Tap(PadBits.A);
                if (screen.Career?.End != CareerEnd.Champion) throw new InvalidOperationException("Cancelled restart lost progress");
                Tap(PadBits.Down);
                Tap(PadBits.A);
                Tap(PadBits.Down);
                Tap(PadBits.A);
                Tap(PadBits.Down);
                Tap(PadBits.Right);
                Tap(PadBits.Start);
                ReturnToMenu(null);
                if (screen.Career is not { Count: 0, Humans: 2 }) throw new InvalidOperationException("New co-op season failed");
                GD.Print($"KUNIO SMOKE SEASON ok: {career.Count} games, champion, reload, restart");
            }
            GD.Print("KUNIO SMOKE CAREER ok");
        }
        finally
        {
            held?.End(false);
            Directory.Delete(reports, true);
            view.QueueFree();
            File.Delete(slot);
            File.Delete(slot + ".tmp");
        }
    }

    private static bool CheckFieldKits(Kunio.Game.Core.Sprites.T358SpriteImage art, ReadOnlySpan<byte> pixels,
        ReadOnlySpan<byte> colours, int half)
    {
        Span<byte> expected = stackalloc byte[12]; // Shirt and shorts, including shades, in slots 3-6.
        int visibleSides = 0;
        for (int player = 0; player < SpritePalettes.Objects; player++)
        {
            int side = player & 1;
            int shirt = SpritePalettes.SheetColour(player, 3);
            if (pixels.Contains((byte)shirt)) visibleSides |= 1 << side;
            art.KitColours(KitPick.Default(side).For(player >= 10), expected);
            if (!colours.Slice((shirt - SpritePalettes.FirstColour) * 3, expected.Length).SequenceEqual(expected))
                throw new InvalidOperationException($"Career kit mismatch for player {player} in half {half + 1}");
        }
        return visibleSides == 3;
    }
}
