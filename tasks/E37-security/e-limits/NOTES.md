# E37.e

ResourceLimitTests verified 2 player slots, 0 or 1 additional spectator slots, Full when both quotas are exhausted, normal leave and immediate reuse. The silent handshake was active at 4990 ms and closed by 5040 ms while play continued. PlayerSessions released its token at exactly 300000 ms. 25/25 lifecycle and 3/3 in-memory stress tests passed.

| Owner | Observed policy |
| --- | --- |
| DTLS | Cookie precedes allocation, 16 workers, 16 queued datagrams per pending link, 96 sessions, 5 s handshake, idle sweep on traffic. |
| ServerHandshake | 5 s deadline and 1 s reject linger. AttemptLimiter counts three failures per address in 60 s. |
| Lobby and PlayerSessions | Up to 32 players and 32 spectators, default 16 spectators. Fallback to the other role is intentional. |
| UpdateTransfer | Up to 256 queued requests per peer, a shared byte budget with 50 ms burst, queue removed on leave. |
| ModTransfer | Client total capped at 64 MiB. |
| AdminHost | 16 HTTP connections and 64 KiB body cap. AdminQueue waits 2 s for a result. |

Handoff to E37.e.1 for global expiry of inactive failure entries and bounds on pending state. No production capacity claim or external load tests.
