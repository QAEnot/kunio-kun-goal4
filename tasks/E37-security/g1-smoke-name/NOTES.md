# E37.g.1

- [x] After E37 isolated the smoke sessions from disk, the release test typed a key into an empty profile without the name supplied by the script. A local headless join never reached the connection. The release script expects e30p-accept and e30p-decline.
- [x] JoinScreen now supplies exactly those names in memory in the two test modes, skips the headless clipboard prompt and leaves live profiles and validation intact.
- [x] NetConfigsTests passed 8/8. The Godot project built with zero warnings and errors. The integrated release run belongs to E37.g.
