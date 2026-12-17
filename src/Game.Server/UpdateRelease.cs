using Kunio.Game.Net.Update;
using Kunio.Game.Update;

namespace Kunio.Game.Server;

/// <summary>
/// E30.g (docs/UPDATES.md §4): <c>--update &lt;dir&gt;</c>, an unpacked release (<c>game/</c>, <c>server/</c> and their manifests,
/// E30.f): every component whose manifest is there becomes a package of an <see cref="UpdateStore"/>; files are checked and
/// deflated once at start into a cache folder under the system's temp folder (deleted when the server stops).
/// </summary>
public static class UpdateRelease
{
    /// <summary>The components and the release folder each lives in (<see cref="PackageManifest.FileName"/> inside it).</summary>
    public static readonly (string Component, string Folder)[] Components =
    {
        (PackageManifest.Client, "game"), (PackageManifest.Editor, "game"),
        (PackageManifest.ServerWindowsX64, "server"), (PackageManifest.ServerLinuxX64, "server"),
    };

    /// <summary>The sources found in <paramref name="dir"/>; a bad manifest is logged and skipped.</summary>
    public static List<UpdateSource> Sources(string dir, Action<string> log)
    {
        var sources = new List<UpdateSource>();
        foreach ((string component, string folder) in Components)
        {
            string root = Path.Combine(dir, folder);
            string file = Path.Combine(root, PackageManifest.FileName(component));
            if (!File.Exists(file)) continue;
            byte[] bytes;
            try { bytes = File.ReadAllBytes(file); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log($"update: {file}: {e.Message}"); continue; }
            if (!PackageManifest.TryParse(bytes, out PackageManifest? m, out string? error)) { log($"update: {file}: {error}"); continue; }
            if (m!.Component != component) { log($"update: {file}: component '{m.Component}', expected '{component}'"); continue; }
            if (m.Protocol is < 0 or > ushort.MaxValue || m.Simulation is < 0 or > ushort.MaxValue)
            { log($"update: {file}: protocol or simulation out of range"); continue; }
            var files = m.Files.Select(f => new UpdateSourceFile(f.Path, f.Size, f.Sha256)).ToList();
            sources.Add(new UpdateSource(m.Component, m.Version, m.Platform, (ushort)m.Protocol, (ushort)m.Simulation, bytes, files,
                path => File.OpenRead(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)))));
        }
        return sources;
    }

    /// <summary>The store of <paramref name="dir"/>'s packages (null when there are none), deflated into
    /// <paramref name="cacheDir"/> (default: a new folder under the temp folder).</summary>
    public static UpdateStore? Load(string dir, Action<string> log, string? cacheDir = null)
    {
        if (!Directory.Exists(dir)) { log($"update: {dir} is not a folder: no packages offered"); return null; }
        List<UpdateSource> sources = Sources(dir, log);
        if (sources.Count == 0) { log($"update: no manifests in {dir}: no packages offered"); return null; }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var store = new UpdateStore(sources, cacheDir ?? Path.Combine(Path.GetTempPath(), $"kunio-update-{Environment.ProcessId}"));
        foreach (string w in store.Warnings) log($"update: left out: {w}");
        foreach (UpdatePackage p in store.Packages)
            log($"update: {p.Name} {p.Version} ({p.Platform}, protocol {p.Protocol}, simulation {p.Simulation}): {p.FileCount - 1} files, "
                + $"{p.DeflatedSize / 1e6:0.0} MB deflated");
        log($"update: {store.Packages.Count} packages ready in {watch.Elapsed.TotalSeconds:0.0} s");
        if (store.Packages.Count > 0) return store;
        store.Dispose();
        return null;
    }
}
