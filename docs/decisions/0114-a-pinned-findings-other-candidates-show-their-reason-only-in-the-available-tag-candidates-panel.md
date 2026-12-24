# 0114: A pinned finding's other candidates show their reason only in the Available tag candidates panel

- **Status:** Accepted
- **Date:** 2026-12-24
- **Area:** Detail pages
- **Source:** Issue #291
- **Supersedes:** — (amends [0092](0092-tag-candidate-chips-carry-no-tooltip-because-their-reason-is-the-findings-summary.md): the
  candidates of a pinned container's finding can have a reason that is not the finding's summary, and the *Update
  findings* table still shows no reason per candidate)

## Context

Record 0092 removed the tooltip of the candidate chips because every candidate's reason was the finding's summary in the
same row, and asked for a visible place in the table should candidates get a reason of their own. With a pin
([0111](0111-a-pinned-tag-replaces-the-update-target-and-the-major-upgrade-policy.md)) they do: the summary speaks of the
pinned tag, while the other candidates come from the normal evaluation and carry its summary. Only runtime containers
have pins, and their detail page also has the *Available tag candidates* panel with a `Reason` column.

## Options considered

1. **Leave the table and rely on the panel's `Reason` column (chosen)** — readable for every user on the same page;
   the table alone does not explain the other candidates.
2. **A reason line per chip in the table** — repeats one and the same sentence for up to 49 candidates and duplicates the
   panel.
3. **One line under the chips with the shared reason** — a third text in the row for what the panel already says; it
   would also need a rule for candidates with different reasons.
4. **Store the pinned summary as the reason of every candidate** — keeps 0092 literally, but tells the user that another
   tag is a candidate because of the pin, which is wrong.

## Decision

The *Update findings* table shows candidates as chips without a reason, also for a pinned container; the reason of each
candidate is read in the *Available tag candidates* panel of the same page. The display is described in
[Detail pages](../areas/detail-pages.md).

## Consequences

- A candidate the panel hides, such as one older than the running image, shows its chip in the table without its reason.
- If a page without that panel gets candidates with reasons of their own, the table needs a visible place for them.