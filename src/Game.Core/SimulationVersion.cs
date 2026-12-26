namespace Kunio.Game.Core
{
    /// <summary>
    /// E30.b (docs/UPDATES.md §1): the version of Game.Core's deterministic results. Two builds with the same value step a match to
    /// the same states, so a client of another game version can still watch (full spectator) or play when protocol and content
    /// match too (developer 2026-12-17). Bump it whenever a gameplay change alters a result: the golden test
    /// (SimulationVersionTests) pins a reference match's hash to this value and fails until both are renewed.
    /// </summary>
    public static class SimulationVersion
    {
        public const ushort Current = 18;
    }
}
