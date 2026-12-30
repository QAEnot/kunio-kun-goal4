using System;
using System.Linq;
using System.Threading;
using Kunio.Client.Settings;
using Kunio.Client.Video;
using Kunio.Game.Core;
using Kunio.Game.Core.Flow;

namespace Kunio.Client.Loop;

/// <summary>Exercise the first field frames during versus. The worker never reads the session or touches a Godot node.
/// A skipped presentation or reset just stops the disposable run at the next step boundary.</summary>
internal sealed class KickoffWarmup
{
    internal const int Steps = 24;
    private volatile bool _cancelled;
    private volatile bool _finished;
    private string? _error = "cancelled";
    private long _elapsed;

    internal bool Finished => _finished;
    internal bool Succeeded => _finished && _error == null;
    internal string Result => !_finished ? "cancelled" : _error ?? $"done ms={_elapsed}";

    internal void Cancel() => _cancelled = true;

    internal void Start(ClassicPrgRom rom, byte[] chr, byte[] start, ClassicViewRule view, MatchConfig config,
        TeamRecord[]? teams, byte[]? humans, ClientSettings settings)
    {
        // The pack images are read-only. Own the RAM, rules, team overrides, controls and HUD.
        byte[] state = (byte[])start.Clone();
        var rules = MatchRules.ForPlay(config, holdsBreaks: true);
        var records = teams?.Select(t => t.Clone()).ToArray();
        HumanControl? controls = null;
        if (humans != null)
        {
            controls = new HumanControl();
            controls.Load(humans);
        }
        var hud = ClientText.CreateHud(settings);
        var worker = new Thread(() =>
        {
            try
            {
                if (_cancelled) return;
                long began = Environment.TickCount64;
                using var source = new PpuFrameSource(rom, chr, state, view)
                {
                    Rules = rules, Teams = records, Humans = controls, Hud = hud
                };
                hud.WarmUp();
                var pads = new byte[controls == null ? 4 : HumanControl.Humans];
                for (int step = 0; step < Steps; step++)
                {
                    if (_cancelled) return;
                    source.Step(pads);
                    source.DropQueued();
                }
                _elapsed = Environment.TickCount64 - began;
                _error = null;
            }
            catch (Exception error)
            {
                // Optional work must not terminate the client. The live path still handles its own errors.
                _error = $"skipped {error.GetType().Name}";
            }
            finally { _finished = true; }
        }) { IsBackground = true, Name = "Kunio kickoff", Priority = ThreadPriority.BelowNormal };
        worker.Start();
    }
}
