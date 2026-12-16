---
id: E29.k
title: "Deploy: SSH tunnel guide, Docker, systemd, release archive"
status: done
estimate: 45m
depends: E29.h, E29.j
scope: deploy/; docs/BUILD.md; scripts/Build-Release.ps1; tasks/E29-server-admin/k-deploy/
owner:
assignee: claude
needs:
---

# E29.k Deploy of the admin panel

Before you start: read `tasks/README.md` and `AGENTS.md`.

## Goal
An operator can turn the panel on and reach it from home: `deploy/README.md` (and the release's Russian README) explains
`admin-port`/`admin-token-file`, the SSH tunnel (`ssh -L 7780:127.0.0.1:7780 user@vds`, PuTTY/Windows OpenSSH variants), the CLI,
and what never to do (open the admin port in the firewall).

## Context
Docker: the image binds `--admin-bind 0.0.0.0` inside the container; the compose/run example publishes `127.0.0.1:7780:7780` only.
systemd unit: token file in the working directory with owner-only permissions.

## Read first
- `docs/ADMIN.md`; `deploy/README.md`, `deploy/Dockerfile`, `deploy/kunio-server.service`, `deploy/server.conf`, `deploy/release/`;
  `scripts/Build-Release.ps1`, `docs/BUILD.md`.

## Steps
1. server.conf: commented `admin-port`, `admin-token-file`, `admin-bind` lines.
2. Dockerfile/run example and systemd unit updates.
3. Russian guide in the release folder; Build-Release includes it.

## Do not
- Do not publish the admin port beyond loopback in any example.

## Verify
`docker build` if Docker is available (else note it); a dry run of the tunnel on localhost (two ports) described in `NOTES.md`.

## Done when
- [ ] Docs and deploy files updated; committed with `E29.k: …`.
