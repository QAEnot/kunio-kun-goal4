# E2.1.b ? mode replay

Added MesenModeCaptureTests.cs with strict hybrid RAM/schedule replay and optional JSON report. Six finished private B6 configurations replayed successfully in Release (1 test passed, no skips). Unported leaves use recorded effects; this is not autonomous full-match proof. Initial and final partial steps are excluded. Detailed per-capture frontiers are printed by the test and exported with KUNIO_MODE_REPORT. Next: replace reported recorded-effect leaves and widen recording windows.
