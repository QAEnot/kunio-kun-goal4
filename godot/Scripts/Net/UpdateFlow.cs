using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using Kunio.Game.Net.Authentication;
using Kunio.Game.Net.Client;
using Kunio.Game.Net.Messages;
using Kunio.Game.Update;

namespace Kunio.Client.Net;

/// <summary>
/// E30.h (docs/UPDATES.md §3, §4, §7): the server's UpdateOffer to the own client and what the player does with it: each component
/// ticked or not, Скачать (UpdateChoice with the mask, then the <see cref="PackageDownloader"/> into <c>versions/&lt;v&gt;/.staging/</c>
/// over PackageRequest / PackageChunk), or decline (UpdateChoice 0: a client of the room's protocol and simulation keeps playing, decision
/// 2026-12-17; another one watches). A version already installed or staged is offered to start instead of a download; the start itself
/// is the updater's (E30.i, <see cref="UpdateLauncher"/>). The lobby screen draws it (<see cref="LobbyScreen"/>).
/// E30.m: the downloader runs its heavy steps (inflate, SHA-256, copies, the final check) on its worker and is ticked every frame
/// (<see cref="Tick"/>, from the scene tree's process_frame while a download runs): requests the server did not answer are sent
/// again, a silent server fails the download (<c>net.update.stalled</c>); Скачать again resumes from the parts.
/// </summary>
public sealed class UpdateFlow : IDisposable
{
    public enum Step
    {
        /// <summary>The dialog: the components to tick, Скачать, decline.</summary>
        Offered,
        Downloading,
        /// <summary>Downloaded and verified into the staging folder: Перезапустить в версии X.</summary>
        Staged,
        /// <summary>The player declined (the client keeps its role, or watches).</summary>
        Declined,
        Failed,
    }

    private readonly NetClient _client;
    private readonly bool[] _ticked;
    private SceneTree? _frames;

    public UpdateFlow(NetClient client, UpdateOffer offer, InstallLayout? layout)
    {
        _client = client;
        Offer = offer;
        Layout = layout;
        _ticked = new bool[offer.Packages.Count];
        if (offer.Packages.FirstOrDefault(p => p.Name == PackageManifest.Client) is { } c)
            Present = layout?.Find(PackageManifest.Client, c.Version, c.ManifestSha256, offer.Protocol, offer.SimulationVersion);
        for (int i = 0; i < _ticked.Length; i++)                                // «предлагать обновить всё»: all ticked but what is there
            _ticked[i] = !IsPresent(i);
        if (Present is { Staged: true }) Now = Step.Staged;
        Measure();
    }

    /// <summary>E30.r: what will really travel (null: nothing to download here). Until it is ready the dialog shows no sizes.</summary>
    public DownloadEstimate? Estimate { get; private set; }

    /// <summary>E30.r: about how many bytes each package of the offer brings with the ticks as they are (a file the ticked packages
    /// share counts once), by index; null while it is not known.</summary>
    public IReadOnlyDictionary<int, long>? Sizes() =>
        Estimate is { Ready: true } e ? e.Sizes(Enumerable.Range(0, _ticked.Length).Where(i => _ticked[i]).ToArray()) : null;

    // Asks for the manifests of what is not on disk yet (again after a failed download: its parts count).
    private void Measure()
    {
        Estimate = null;
        if (Layout == null || Now == Step.Staged) return;
        var missing = new List<OfferedPackage>();
        for (int i = 0; i < _ticked.Length; i++)
            if (!IsPresent(i) && PackagePaths.ValidVersion(Offer.Packages[i].Version)) missing.Add(Package(i));
        if (missing.Count == 0) return;
        Estimate = new DownloadEstimate(Layout, missing, (package, file, offset) => _client.Send(new PackageRequest(package, file, offset)));
        Estimate.Start();
    }

    private OfferedPackage Package(int i)
    {
        PackageOffer p = Offer.Packages[i];
        return new OfferedPackage(i, p.Name, p.Version, p.Platform, (long)Math.Min(p.Size, long.MaxValue), p.ManifestSha256);
    }

    public UpdateOffer Offer { get; }
    public InstallLayout? Layout { get; }
    public Step Now { get; private set; }

    /// <summary>The dialog or the download view is put away (the room's own screens show; the download goes on).</summary>
    public bool Hidden { get; set; }

    public PackageDownloader? Downloader { get; private set; }

    /// <summary>The room's client version already on disk (installed in <c>versions/</c> or the own folder, or staged).</summary>
    public InstalledPackage? Present { get; private set; }

    /// <summary>This client can play in the room without the update: the same protocol and simulation (another game version is fine).</summary>
    public bool Optional => Offer.Protocol == Hello.CurrentProtocol && Offer.SimulationVersion == Kunio.Game.Core.SimulationVersion.Current;

    /// <summary>The version the packages are of (the client package's, else the server's game version).</summary>
    public string Version => Offer.Packages.FirstOrDefault(p => p.Name == PackageManifest.Client)?.Version
        ?? (Offer.Packages.Count > 0 ? Offer.Packages[0].Version : Offer.GameVersion);

    public bool Ticked(int i) => _ticked[i];

    public bool AnyTicked => _ticked.Any(t => t);

    /// <summary>Package <paramref name="i"/> needs no download: its version's component is installed or staged.</summary>
    public bool IsPresent(int i)
    {
        PackageOffer p = Offer.Packages[i];
        if (Layout == null) return false;
        return Layout.Find(p.Name, p.Version, p.ManifestSha256, Offer.Protocol, Offer.SimulationVersion) is not null;
    }

    /// <summary>Why nothing can be downloaded here (null: it can).</summary>
    public string? CannotDownload(Kunio.Game.Content.Text.Strings text)
    {
        if (Layout == null) return text["net.update.no_install"];
        if (!PackagePaths.ValidVersion(Version)) return text.Format("net.update.bad_version", Version);
        if (Offer.Packages.Where((_, i) => _ticked[i]).Any(p => p.Version != Version)) return text.Format("net.update.bad_version", Version);
        return null;
    }

    public void Toggle(int i)
    {
        if (Now is Step.Offered or Step.Failed or Step.Declined && i >= 0 && i < _ticked.Length) _ticked[i] = !_ticked[i];
    }

    /// <summary>Скачать: tells the server the choice and starts the download of the ticked packages.</summary>
    public void Accept(Kunio.Game.Content.Text.Strings text)
    {
        if (Now == Step.Downloading || !AnyTicked || CannotDownload(text) != null) return;
        int mask = 0;
        var chosen = new List<OfferedPackage>();
        for (int i = 0; i < _ticked.Length; i++)
        {
            if (!_ticked[i]) continue;
            mask |= 1 << i;
            chosen.Add(Package(i));
        }
        _client.Send(new UpdateChoice(mask));
        Downloader?.Dispose();                                                  // waits for its worker: the parts are free to resume
        Downloader = new PackageDownloader(Layout!, Version, chosen, (package, file, offset) => _client.Send(new PackageRequest(package, file, offset)),
            background: true);
        Downloader.Log += line => NetSession.AddLog("update: " + line);
        NetSession.AddLog($"update: downloading {string.Join(", ", chosen.Select(p => p.Name))} {Version} into {Downloader.StagingDir}");
        Now = Step.Downloading;
        Hidden = false;
        Downloader.Start();
        Listen(true);
        Settle();
    }

    /// <summary>Without the update: UpdateChoice 0; the client keeps playing (same protocol and simulation) or watches.</summary>
    public void Decline()
    {
        if (Now == Step.Downloading) return;
        _client.Send(new UpdateChoice(0));
        NetSession.AddLog(Optional ? "update: declined, playing on with " + Hello.CurrentGameVersion : "update: declined, watching");
        Now = Step.Declined;
        Hidden = true;
    }

    /// <summary>E30.m: every frame while downloading: the downloader applies its worker's results and checks its timeouts.</summary>
    public void Tick()
    {
        if (Downloader == null || Now != Step.Downloading) return;
        Downloader.Tick();
        Settle();
    }

    /// <summary>E30.m: the failure line of the dialog: the stalled server's own text (Скачать resumes), else the error.</summary>
    public string FailureText(Kunio.Game.Content.Text.Strings text) => Downloader is { Stalled: true }
        ? text["net.update.stalled"]
        : Downloader?.Error == PackageDownloader.PublisherError ? text["net.update.untrusted"]
        : text.Format("net.update.failed", Downloader?.Error ?? "");

    /// <summary>E30.m: the download action's label: «Продолжить загрузку» after a failure that kept parts (a stall), else Скачать.</summary>
    public string GetLabel(Kunio.Game.Content.Text.Strings text) => text[Now == Step.Failed && Downloader is { Stalled: true } ? "net.update.retry" : "net.update.get"];

    // Ticks from the scene tree's process_frame while downloading (the lobby's screens change; the flow outlives them).
    private void Listen(bool on)
    {
        if (on && _frames == null && Engine.GetMainLoop() is SceneTree tree)
        {
            _frames = tree;
            tree.ProcessFrame += Tick;
        }
        else if (!on && _frames != null)
        {
            _frames.ProcessFrame -= Tick;
            _frames = null;
        }
    }

    public void OnChunk(PackageChunk chunk)
    {
        if (Now != Step.Downloading && Estimate is { Ready: false, Error: null } e)
        {
            e.OnChunk(chunk.Package, chunk.File, chunk.Offset, chunk.Data);
            if (e.Error != null) NetSession.AddLog("update: the download's size is unknown: " + e.Error);
            return;
        }
        if (Downloader == null || Now != Step.Downloading) return;
        Downloader.OnChunk(chunk.Package, chunk.File, chunk.Offset, chunk.Data);
        Settle();
    }

    // The download's end shows the dialog again (Перезапустить в версии X, or the error).
    private void Settle()
    {
        if (Downloader is not { } d || Now != Step.Downloading) return;
        if (d.State != DownloadState.Running) Listen(false);
        if (d.State == DownloadState.Staged)
        {
            Now = Step.Staged;
            Hidden = false;
            if (Offer.Packages.FirstOrDefault(p => p.Name == PackageManifest.Client) is { } c)
                Present = Layout!.Find(PackageManifest.Client, c.Version, c.ManifestSha256, Offer.Protocol, Offer.SimulationVersion) ?? Present;
        }
        else if (d.State == DownloadState.Failed)
        {
            Now = Step.Failed;
            Hidden = false;
            Measure();
        }
    }

    /// <summary>A component's name for the dialog (Игра, Редактор команд, Сервер windows-x64).</summary>
    public static string Label(Kunio.Game.Content.Text.Strings text, PackageOffer p) => p.Name switch
    {
        PackageManifest.Client => text["net.update.client"],
        PackageManifest.Editor => text["net.update.editor"],
        _ => text.Format("net.update.server", p.Platform),
    };

    /// <summary>Bytes in MiB with one decimal (as the waiting screen's progress).</summary>
    public static string Mib(long bytes) => (bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture);

    public void Dispose()
    {
        Listen(false);
        Downloader?.Dispose();
    }
}

/// <summary>
/// E30.h, E30.i: starting another installed or staged version from the game (docs/UPDATES.md §7). An installed one (<c>&lt;root&gt;/game/</c>
/// or <c>versions/&lt;v&gt;/game/</c>) is started directly; a staged one goes through <c>Kunio.Updater</c>, which waits for this process to
/// exit, moves <c>versions/&lt;v&gt;/.staging/game/</c> to <c>versions/&lt;v&gt;/game/</c> (only packages with their
/// <c>.complete-&lt;component&gt;</c> marker), copies <c>packs/</c> and <c>mods/</c>, and starts the new exe; both with
/// <c>--join &lt;address&gt;</c> (the key is asked again), then the game quits (<see cref="Kunio.Client.Boot.VersionLauncher"/>).
/// </summary>
public static class UpdateLauncher
{
    /// <summary>A release install with its updater (a development build shows the actions disabled with <c>net.update.later</c>).</summary>
    public static bool Available => Kunio.Client.Boot.VersionLauncher.UpdaterPath != null;

    /// <summary>Restarts in <paramref name="target"/> joining <paramref name="address"/>; false (nothing done) when it cannot start.</summary>
    public static System.Threading.Tasks.Task<bool> Restart(RoomInfoView dialog, InstalledPackage target, string address)
    {
        string? join = address.Length > 0 ? address : null;
        NetSession.AddLog($"update: {(target.Staged ? "restart" : "start")} in {target.Manifest.Version} ({target.EntryPath}{(join != null ? ", --join " + join : "")})");
        return target.Staged
            ? Kunio.Client.Boot.VersionLauncher.RunUpdater(dialog, target, join)
            : Kunio.Client.Boot.VersionLauncher.Launch(dialog, target.EntryPath, join);
    }
}
