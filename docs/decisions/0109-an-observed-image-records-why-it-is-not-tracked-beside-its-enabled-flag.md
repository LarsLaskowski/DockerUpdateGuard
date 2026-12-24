# 0109: An observed image records why it is not tracked beside its enabled flag

- **Status:** Accepted
- **Date:** 2026-12-24
- **Area:** Image catalog
- **Source:** Issue #282
- **Supersedes:** —

## Context

An observed image had one flag, `IsEnabled`, and only the Docker Hub account discovery cleared it. Discovery enabled
every listed repository again on each run, so nothing could tell a repository missing from the account from one the
user no longer wants. The Product Manager decided that users disable, enable and delete observed images and that
discovery respects it: a disabled image stays disabled, a deleted own image is not created again.

Discovery reads the tags of every repository over the network, so a run can last minutes, and its entities are loaded
at its start. A user's change in that time must not be overwritten when the run saves.

## Options considered

1. **Keep `IsEnabled` and add a stored reason** (none, disabled by the user, missing from the account, ignored), both
   written by one entity method — the queries that filter on `IsEnabled` keep working and existing rows map without
   loss; two columns can disagree if code writes the flag alone. Chosen.
2. **Replace `IsEnabled` with one state enum** — no pair that can disagree, but every query, index and test that
   filters on the flag changes in a bug fix.
3. **A tombstone table keyed by registry and repository** — a deleted own image could really be removed, but the table
   duplicates an identity the catalog holds, and discovery already loads all discovered rows.

Against a change during a discovery run:

4. **Read an image's row again after its tag lookup and save each repository on its own** — leaves a window of
   milliseconds, needs one small query per repository. Chosen.
5. **A concurrency token on the state** — closes the window, but one conflict fails the save of a run and every other
   writer of the row has to handle it.

## Decision

An observed image stores the reason it is not tracked beside `IsEnabled`, which is true exactly when there is no
reason; a deleted own image stays as an *ignored* row, a deleted manual image is removed. Discovery changes only
enabled and missing images and reads an image's state again right before it writes it. The states and transitions are in
[Image catalog](../areas/image-catalog.md#observed-images).

## Consequences

- The flag and the reason are written only through the entity's method; a direct write of the flag breaks the pair.
- Ignored rows stay until the user restores them. Pages treat them as absent, so every new query over observed images
  has to decide between enabled ones and all but ignored ones.
- A user change in the milliseconds between that read and its save can still be lost; the user repeats it.
- A scan that commits in the milliseconds of a manual image's delete can leave an active finding without an image, or
  make the delete fail once; the user repeats it.
- A discovery run that is aborted keeps the repositories it has already synchronized.
- A rollback to an earlier version loses the reasons, and its next discovery run enables disabled and ignored images.
