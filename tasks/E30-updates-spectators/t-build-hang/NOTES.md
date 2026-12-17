# E30.t notes

## Files
- `scripts/Export-Client.ps1`: `MSBUILDDISABLENODEREUSE=1` and `UseSharedCompilation=false` around the Godot export only, restored after.
- `scripts/Test-UpdateRelease.ps1`: its own copy of the workaround removed. `Build-Release.ps1` is unchanged: it exports through
  `Export-Client.ps1`, and its `dotnet` calls do not wait for idle nodes.

## Confirmed
Godot's console wrapper waits for the idle MSBuild nodes its export started. With the old script and its own nodes
(`MSBUILDNODEHANDSHAKESALT`, so that no node of an earlier build was reused) the editor process was gone at 16 s; 25 s later the wrapper
was still there with five `/nodeReuse:true` nodes. It left 0.2 s after those five were stopped.

Why the wait came and went: an export that finds idle nodes of an earlier build uses them, starts none and ends at once.

## Hypotheses
- The compiler server holds the wrapper the same way. Not seen here (one was running already and was used); it is turned off as well.

## Tests
- `Build-Release.ps1 -KeepPack` twice in a row, variables unset before: 85 s (its output through a pipe, as `Test-UpdateRelease.ps1`
  calls it) and 77 s; a 193 MB zip and four manifests each; both variables unset again afterwards.
- `Test-UpdateRelease.ps1`: parses; not run as a whole after the removal. Without `-KeepPack` (the pack rebuilt) not timed.

## Handoff
- None.
