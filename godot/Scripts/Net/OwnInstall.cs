using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kunio.Game.Net.Update;
using Kunio.Game.Update;

namespace Kunio.Client.Net;

/// <summary>
/// E30.h (docs/UPDATES.md §4): the packages a listen server offers: the client and the editor of the install it runs from (the
/// exe's folder with <c>manifest.json</c> and <c>manifest.editor.json</c>, E30.f), as the dedicated server's <c>--update</c> reads a
/// release (<c>Kunio.Game.Server.UpdateRelease</c>; the Godot project does not reference the server). Runs on a background thread,
/// started when this client hosts (E30.q).
/// </summary>
public static class OwnInstall
{
    /// <summary>The store of <paramref name="gameDir"/>'s client and editor (null when neither is there or valid), deflated into
    /// <paramref name="cacheDir"/>; what it found goes to <paramref name="lines"/> (the caller's, read after it finished), the
    /// time it took included.</summary>
    public static UpdateStore? Store(string gameDir, string cacheDir, List<string> lines)
    {
        var sources = new List<UpdateSource>();
        foreach (string component in new[] { PackageManifest.Client, PackageManifest.Editor })
        {
            string file = Path.Combine(gameDir, PackageManifest.FileName(component));
            if (!File.Exists(file)) continue;
            byte[] bytes;
            try { bytes = File.ReadAllBytes(file); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { lines.Add($"update: {file}: {e.Message}"); continue; }
            if (!PackageManifest.TryParse(bytes, out PackageManifest? m, out string? error)) { lines.Add($"update: {file}: {error}"); continue; }
            if (m!.Component != component || m.Protocol is < 0 or > ushort.MaxValue || m.Simulation is < 0 or > ushort.MaxValue)
            { lines.Add($"update: {file}: not a {component} manifest"); continue; }
            var files = m.Files.Select(f => new UpdateSourceFile(f.Path, f.Size, f.Sha256)).ToList();
            sources.Add(new UpdateSource(m.Component, m.Version, m.Platform, (ushort)m.Protocol, (ushort)m.Simulation, bytes, files,
                path => File.OpenRead(Path.Combine(gameDir, path.Replace('/', Path.DirectorySeparatorChar)))));
        }
        if (sources.Count == 0) { lines.Add("update: no manifests next to the game: no update offered"); return null; }
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var store = new UpdateStore(sources, cacheDir);
        foreach (string w in store.Warnings) lines.Add($"update: left out: {w}");
        long raw = sources.Sum(s => s.Files.Sum(f => f.Size));
        foreach (UpdatePackage p in store.Packages)
            lines.Add($"update: offering {p.Name} {p.Version}: {p.FileCount - 1} files, {p.DeflatedSize / 1e6:0.0} MB deflated");
        lines.Add($"update: {store.Packages.Count} packages ready in {watch.Elapsed.TotalSeconds:0.0} s "
            + $"({raw / 1e6:0.0} MB in the manifests, checked and deflated)");                    // E30.q: the deflate's cost, once per hosted room
        if (store.Packages.Count > 0) return store;
        store.Dispose();
        return null;
    }
}
