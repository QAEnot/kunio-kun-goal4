# E37.e.1

Bound the pending application handshake table to Welcome.MaxPlayerId (64) while preserving active peers. AttemptLimiter now expires all sources on the next access, with at most 4096 addresses per limiter and at most Limit entries for each one. The budget matches the existing dedicated refusal cache. Saturation temporarily rejects new sources until expiry. AdminQueue now accepts and drains at most the HTTP connection limit (16) per batch, returning 503 on overflow. 22/22 network and 14/14 server tests passed. These are state bounds, not a network flood guarantee.
