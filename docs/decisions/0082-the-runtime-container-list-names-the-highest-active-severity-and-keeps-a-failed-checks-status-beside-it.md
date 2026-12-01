# 0082: The list pages name the highest active severity and keep a failed check's status beside it

- **Status:** Accepted
- **Date:** 2026-12-01
- **Area:** List pages
- **Source:** Issue #455, Issue #458
- **Supersedes:** —

## Context

The flat refresh (#450) gives the Runtime Containers list a Vulnerabilities column of its own. Issue #455 replaces the
*Runtime vulnerabilities* chip and the compact severity chips by one chip and one line: the highest severity present
and `{count} active · {breakdown}`. The list item carries two independent values: the image version's stored
assessment status and its active findings. A failed or unavailable check leaves the findings of an earlier check active
while the status turns `Failed` or `Unavailable`. Until now the count line showed the stored assessment message, which
after such a check is the failure message, so the failure was visible. A severity chip alone would hide it.

Issue #458 makes the #455 cell a shared component for My Images, Observed Images and Runtime Containers, but words its
count line `{count} active · {message}`; on Base Images it asks for one chip, the highest severity or the status. Both
image lists showed the compact severity chips and the message line until then.

## Options considered

1. **Severity chip, and the status chip beside it whenever the status is not `Findings detected` (chosen)** — the
   failed check stays visible in the row as a red `Failed` chip; such rows show two chips.
2. **Severity chip only** — the mockup's look in every row, but after a failed check the row looks as if the findings
   were current, and nothing says the check failed. On Base Images, as #458 words it, the same defect.
3. **Status chip only, in the tone of the highest severity** — one chip per row, but `Findings detected` says less than
   the severity the issue asks for, and a failed check would still lose its severity.
4. **Keep the assessment message as the count line** — shows the failure text, but the line no longer carries the
   severities the removed chips showed. In #458 this is the issue's wording of the shared cell; it would change the
   Runtime Containers list that #455 just settled and drop the breakdown from all three lists.

## Decision

With active findings the Vulnerabilities cell of the runtime container, My Images and Observed Images lists — one
shared component — shows the highest active severity as its chip and the severity counts as its count line; a status
other than `Findings detected` is shown as a second chip beside it. The Base Images list shows the same chips with its
own `{count} active · {source}` line. The texts and order are stated in [List pages](../areas/list-pages.md), the tones in [Web UI](../areas/web-ui.md).

## Consequences

The stored assessment message no longer appears on the runtime container, My Images and Observed Images lists; their
detail pages still show it. The Base Images list keeps the message but loses the per-severity counts of its compact
chips. One rule (status beside the severity) decides the chips of all four lists, so it changes in one place.