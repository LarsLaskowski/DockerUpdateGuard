# 0072: A registry image configuration environment variable that is not a JSON string is left out

- **Status:** Proposed
- **Date:** 2026-11-28
- **Area:** Registries
- **Source:** Issue #578
- **Supersedes:** —

## Context

Both registry clients read the environment variables of an image configuration (`config.Env`) with
`JsonElement.GetString`, which answers null for a JSON `null` (dropped like a blank item) but throws for a number,
`true`/`false`, an object or an array. The error handler of the lookup then answered the whole image configuration
*failed* with the reason `unexpected error`: the readable variables, the labels, the creation time, operating system
and architecture were lost with it, so base-image resolution stopped for that image and the derived runtime check kept
its earlier findings ([Base images](../areas/base-images.md)). The OCI image specification defines `Env` as an array of
strings, so only a broken or hostile registry sends another kind.
[0071](0071-a-docker-engine-string-list-item-that-is-not-a-json-string-is-left-out.md) decided the same case for the
Docker Engine and left the registry clients to this issue.

## Options considered

1. **Leave the item out and read the others, in both clients, through the reader the Docker Engine already uses
   (chosen)** — the rule of 0071, of a `null` item, and of a label value that is not a string; one shared reader keeps
   the Engine and both registry clients on one rule.
2. **Keep failing the lookup** — one item a real registry never sends would still discard every readable value of the
   configuration, the defect the issue reports, and the Engine would follow a different rule for the same list.
3. **Read the list as empty when any item is not a string** — no partial list, but it discards readable variables for
   no gain, as 0071 rejected.
4. **Leave the item out in each client with its own filter, the Engine's reader kept private** — the same three-line
   rule written three times, which the quality gate's duplication condition and a later fix in one copy only would
   punish.

## Decision

An item of the environment variables of a registry image configuration is read only when it is a JSON string; any
other item is left out without a log entry and the other items are still read, in the OCI and the Docker Hub client
alike. The rules are in [Registries](../areas/registries.md).

## Consequences

- An image configuration lookup that failed only because of such an item now succeeds: base-image resolution goes on
  with its labels, and the derived runtime check reads the remaining variables.
- A configuration blob whose root, or a manifest whose `config`, is not a JSON object still fails the lookup with
  `unexpected error`; that is a separate issue.
- The string lists of the Docker Engine and the registry environment variables share one reader, so a change of the
  rule changes all of them.