using System;
using System.IO;
using System.Linq;
using Godot;
using Kunio.Client.Audio;
using Kunio.Client.Boot;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    internal Action<MusicTrack>? TrackImported;

    private void ArchiveButton(Node parent, bool export)
    {
        var label = export ? L("Экспорт ZIP", "Export ZIP") : L("Импорт ZIP", "Import ZIP");
        var dialog = new FileDialog
        {
            Access = FileDialog.AccessEnum.Filesystem, Filters = new[] { "*.zip ; Stadium ZIP" },
            FileMode = export ? FileDialog.FileModeEnum.SaveFile : FileDialog.FileModeEnum.OpenFile,
            Title = label + L("  •  Стадион целиком", "  •  Complete stadium")
        };
        AddChild(dialog);
        dialog.FileSelected += path => ArchiveAction(() =>
        {
            if (export) ExportArchive(path);
            else PreviewArchive(StadiumArchive.Read(path));
        });
        AddButton(parent, label, () =>
        {
            if (export)
            {
                string name = string.Concat(_name.Text.Trim().Split(Path.GetInvalidFileNameChars()));
                dialog.CurrentFile = (name.Length > 0 ? name : "stadium") + ".stadium.zip";
            }
            dialog.PopupCenteredRatio(0.75f);
        }).TooltipText = export
            ? L("Текущий проект с анимациями, настройками и полным NSF выбранной дорожки.",
                "Current design with animations, settings and the selected track’s complete NSF.")
            : L("Проверить архив и добавить стадион как копию.", "Check the archive and import a new copy.");
    }

    private void ArchiveAction(Action action)
    {
        try { action(); }
        catch (Exception e) when (Soundtrack.Error(e))
        {
            Message(L("Ошибка архива • ", "Archive error • ") + e.Message);
        }
    }

    private void ExportArchive(string path)
    {
        if (!path.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(L("Выберите файл .zip", "Choose a .zip file"));
        var design = CurrentDesign();
        if (design.Music != "" && !Soundtrack.Library.Tracks.ContainsKey(design.Music))
            throw new InvalidDataException(L("Выберите доступный трек или «Как в игре».", "Choose an available track or Game default."));
        StadiumArchive.Export(path, design, Soundtrack.Library, StadiumChoice.Emblem);
        Message(L("Архив создан • ", "Exported • ") + path);
    }

    private void PreviewArchive(StadiumArchive archive)
    {
        string prompt = L("Добавить стадион «", "Add stadium “") + _library.ImportName(archive) + L("»?", "”?") +
            L("\nСлоёв • ", "\nLayers • ") + archive.Layers;
        if (archive.Track is { } track)
        {
            string name = track.Name.Length <= 40 ? track.Name : track.Name[..39] + "…";
            prompt += $"\n♫  {name}  (#{track.Number})\n" + (Soundtrack.Library.Tracks.ContainsKey(track.Id)
                ? L("Сохраним местные настройки трека.", "Keep the local track settings.")
                : L("Добавим дорожку в «Музыку».", "Add this track to Music."));
        }
        else prompt += L("\nМузыка • Как в игре", "\nMusic • Game default");
        prompt += L("\nНазначения команд сохранятся.", "\nTeam assignments will stay unchanged.");
        if (_dirty) prompt += L("\nТекущие несохранённые правки будут потеряны.", "\nUnsaved stadium edits will be lost.");
        Confirm(prompt, () => ArchiveAction(() => InstallArchive(archive)));
    }

    private void InstallArchive(StadiumArchive archive)
    {
        if (archive.Track is { } song)
        {
            using var decoder = Soundtrack.Open(archive.MusicBytes(), song);
            decoder.Mix(new float[800], 1);
        }
        var imported = _library.Import(archive);
        if (archive.Track != null)
        {
            Soundtrack.Reload(TeamEditorView.ModsDir);
            if (Soundtrack.Library.Tracks.TryGetValue(imported.Music, out var track)) TrackImported?.Invoke(track);
        }
        Open(imported);
        Message(L("Добавлен стадион • ", "Added stadium • ") + imported.Name);
    }

    private void SmokeArchive()
    {
        var path = Path.Combine(TeamEditorView.ModsDir, "stadium.zip");
        var old = CurrentDesign();
        var home = _library.For()?.Id;
        ExportArchive(path);
        var archive = StadiumArchive.Read(path);
        InstallArchive(archive);
        var copy = new StadiumLibrary(TeamEditorView.ModsDir).Designs.Single(s => s.Id == _draft.Id);
        if (copy.Id == old.Id || copy.Name == old.Name || _library.For()?.Id != home ||
            copy.Objects.Length != old.Objects.Length || !copy.Objects.Any(o => o.Animation != null) ||
            StadiumChoice.Skin(copy) == null) throw new InvalidOperationException("Stadium archive");
        if (System.Environment.GetEnvironmentVariable("KUNIO_TEST_NSF") is { Length: > 0 } nsf)
        {
            var source = NsfSource.Read(nsf);
            var song = new MusicTrack(source.Hash, 1, "Stadium test", "Archive", "Test");
            var staging = Path.Combine(TeamEditorView.ModsDir, "source");
            new MusicLibrary(staging).Save(source, new[] { song });
            StadiumArchive.Export(path, old with { Music = song.Id }, new MusicLibrary(staging), StadiumChoice.Emblem);
            InstallArchive(StadiumArchive.Read(path));
            if (CurrentDesign().Music != song.Id || !Soundtrack.Library.Owned(song.Id))
                throw new InvalidOperationException("Stadium archive soundtrack");
            GD.Print("KUNIO SMOKE STADIUM ZIP NSF decode, install and selection OK");
        }
        GD.Print("KUNIO SMOKE STADIUM ZIP draft, name collision, animation, assignment and reload OK");
    }
}
