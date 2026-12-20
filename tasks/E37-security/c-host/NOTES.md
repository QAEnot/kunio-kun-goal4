# E37.c

Removed name-based promotion, including the ServerOptions property. Both legacy CLI and config are explicitly rejected with migration guidance. Config defaults remain first-player hosting. Admin action tests and new duplicate-name, takeover, departure and migration tests passed. 13/13 admin tests. Initial net filter 24/25 due to the pre-existing E33.b MaxPlayersRejectsTheNextAuthAsFull which ignores spectator fallback. Left that case unchanged. E37.e covers both filled quotas. E37.c.1 updates release examples.
