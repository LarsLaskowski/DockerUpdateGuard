# 0112: A pin moves to the direct replacement of its container, by name

- **Status:** Proposed
- **Date:** 2026-12-24
- **Area:** Update detection
- **Source:** Issue #291
- **Supersedes:** —

## Context

A pin is stored for a container ID, and every image update replaces the container and its ID. Without a rule the pin
would be lost by the update it recommends. The Product Manager decided that a pin follows its container by name. Pins
of containers that no longer exist stay stored, so a careless rule could bring back a pin the user has cleared.

## Options considered

1. **Move the pin in the first scan that records the new container, from the container last recorded under its name** —
   a cleared pin never returns, since a known container receives none; needs no migration. Chosen.
2. **Move the most recent pin stored under the name, whenever the container has none** — clearing a pin would revive an
   older one with the next scan.
3. **Store pins by name or compose service** — changes the table, and a name is unique only among containers existing at
   the same time.
4. **Do not move pins** — the user would pin again after every update.

## Decision

A pin moves only from the direct predecessor of the same name on the same Docker instance, once that container is gone
and in the first scan that records its replacement; the move is saved before the scan evaluates anything. The rule is in
[Update detection](../areas/update-detection.md).

## Consequences

- A pin is lost when the replacement has another name (a Swarm task), or when its first scan still finds the old
  container because an update tool renames one of the two meanwhile. The user pins again.
- Saving the move first keeps a pin cleared at the same moment from failing the save of the whole scan. If the scan
  fails afterwards, the pin already belongs to the new container.
