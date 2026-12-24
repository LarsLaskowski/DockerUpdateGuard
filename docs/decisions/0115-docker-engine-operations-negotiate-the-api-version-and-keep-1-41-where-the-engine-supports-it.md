# 0115: Docker Engine operations negotiate the API version and keep 1.41 where the Engine supports it

- **Status:** Proposed
- **Date:** 2026-12-24
- **Area:** Docker instances
- **Source:** Issue #749
- **Supersedes:** —

## Context

Every Engine request used the fixed API version 1.41. Docker Engine 29.0 to 29.2 refuses versions below 1.44 by default,
29.3 lowered that to 1.40, and an operator can set any minimum, so an instance could fail altogether because of its
Engine's settings. An Engine older than API 1.41 can refuse the fixed version as well. Both refusals are a 400.

The Engine reports its newest and its oldest supported version at `/version`, which it answers without a version prefix
whatever its minimum is; the `Api-Version` header of `/_ping` carries only the newest. `/version` is no cheap call: it
asks containerd and starts two helper programs (about 7 ms against 0.6 ms for a container list), and with a stalled
containerd it does not answer while the container list still does.

## Options considered

1. **Start each operation with 1.41 and read `/version` only when the first request is answered 400 (chosen)** — Engines
   that work today see exactly the requests they see now; needs the status only, not the error text, and keeps no state
   beyond the operation. An Engine that refuses 1.41 costs two more requests per operation.
2. **Read `/version` before the first request of every operation** — simpler, but adds the costlier call to every
   operation, single image inspects included, and fails a discovery whose list would answer when `/version` hangs.
3. **Take the newest common version from the `Api-Version` header of `/_ping`, as the Docker CLI does** — moves every
   instance to another version at once, and cannot tell that the Engine's minimum is above the supported range.
4. **Keep the negotiated version with the pooled connection** — saves the extra requests, but an Engine upgraded or
   reconfigured in place must then be detected and the version discarded.
5. **Repeat with the minimum named in the text of the 400** — rests on the wording of an error message.
6. **Send requests without a version** — the Engine API requires the version since 1.25, and the answers would follow the
   newest version of each Engine, unverified ones included.
7. **Raise the fixed version to 1.44** — breaks every Engine before 25.0 and the next higher minimum again.

## Decision

Each Engine operation starts with API version 1.41. When its first request is answered 400, it reads the Engine's version
range and goes on with the closest version both sides support, fails with a fixed message when the ranges do not meet,
and otherwise lets the 400 stand.

The behavior is in [Docker instances](../areas/docker-instances.md#transports).

## Consequences

- The supported range has an upper end: an Engine whose minimum lies above it fails with a message until the range is
  raised after checking the Engine API's changes for the fields that are read.
- Only on an Engine that refuses 1.41 does an operation depend on `/version`: every single image inspect or history call
  sends two more requests, and a stalled containerd fails it.
- A 400 for another reason (an invalid image reference) also leads to one `/version` request before it is reported.
- Behind a proxy that refuses `/version`, an Engine with a higher minimum still fails with the Engine's own refusal.
- The planned agent (#746) can use the same negotiation.
