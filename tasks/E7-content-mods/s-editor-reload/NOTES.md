# E7.s notes

Smoke TEAM EDITOR failed after E7.l's merge: its mods folder holds a deliberately broken mod, and the editor's reload after a save
treated any skipped mod as a failed save (the team was written). Now Save succeeds when the saved team is in the reloaded registry,
Delete when the deleted one is gone; skipped mods are appended to the status line. Reload errors (no pack, base pack invalid)
are caught by Save and Delete.
