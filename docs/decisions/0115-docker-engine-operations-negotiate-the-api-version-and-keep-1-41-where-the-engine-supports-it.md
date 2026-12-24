# 0115: Docker Engine operations negotiate the API version and keep 1.41 where the Engine supports it

- **Status:** Proposed
- **Date:** 2026-12-24
- **Area:** Docker instances
- **Source:** Issue #749
- **Supersedes:** —

## Context

Every Engine request used the fixed API version 1.41. Docker Engine 29.0 to 29.2 refuses versions below 1.44 by default,
29.3 lowered that to 1.40, and an operator can set any minimum, so an instance could fail altogether because of its
Engine's settings. An Engine older than API 1.41 refuses the fixed version as well. The Engine reports its newest and its
oldest supported version at `/version`, which it answers without a version prefix whatever its minimum is; the
`Api-Version` header of `/_ping` carries only the newest.

## Options considered

1. **Read `/version` at the first request of each operation and use 1.41 unless the Engine's range excludes it
   (chosen)** — Engines that work today keep the version they are read with, and an upgraded Engine or a changed minimum
   is picked up without state; costs one more small request per operation.
2. **Take the newest common version from the `Api-Version` header of `/_ping`, as the Docker CLI does** — moves every
   instance to another version at once, and cannot tell that the Engine's minimum is above the supported range.
3. **Keep the negotiated version with the pooled connection** — saves the extra request, but an Engine upgraded or
   reconfigured in place keeps failing until the version is discarded, which needs detecting the refusal by its status
   and text.
4. **Send 1.41 and retry with the minimum named in the refusal** — rests on the wording of an error message.
5. **Send requests without a version** — the Engine API requires the version since 1.25, and the answers would follow the
   newest version of each Engine, unverified ones included.
6. **Raise the fixed version to 1.44** — breaks every Engine before 25.0 and the next higher minimum again.
7. **Fail the operation when `/version` is refused or unreadable** — a socket proxy that allows only the paths used so
   far would lose an instance that works today.

## Decision

Each Engine operation reads the Engine's version range first and uses API version 1.41, or the closest version the
Engine supports within the range DockerUpdateGuard supports; it falls back to 1.41 when the Engine's answer names no
readable version and fails with a fixed message when the ranges do not meet.

The behavior is in [Docker instances](../areas/docker-instances.md#transports).

## Consequences

- The supported range has an upper end: an Engine whose minimum lies above it fails with a message until the range is
  raised after checking the Engine API's changes for the fields that are read.
- Image inspect and history calls made one by one each send the extra request.
- Behind a proxy that refuses `/version`, an Engine with a higher minimum still fails with the Engine's own refusal.
- The planned agent (#746) can use the same negotiation.
