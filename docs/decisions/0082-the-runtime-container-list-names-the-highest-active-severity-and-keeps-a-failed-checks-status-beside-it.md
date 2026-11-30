# 0082: The runtime container list names the highest active severity and keeps a failed check's status beside it

- **Status:** Proposed
- **Date:** 2026-11-30
- **Area:** Web UI
- **Source:** Issue #455
- **Supersedes:** —

## Context

The flat refresh (#450) gives the Runtime Containers list a Vulnerabilities column of its own. Issue #455 replaces the
*Runtime vulnerabilities* chip and the compact severity chips by one chip and one line: the highest severity present
and `{count} active · {breakdown}`. The list item carries two independent values: the image version's stored
assessment status and its active findings. A failed or unavailable check leaves the findings of an earlier check active
while the status turns `Failed` or `Unavailable`. Until now the count line showed the stored assessment message, which
after such a check is the failure message, so the failure was visible. A severity chip alone would hide it.

## Options considered

1. **Severity chip, and the status chip beside it whenever the status is not `Findings detected` (chosen)** — the
   failed check stays visible in the row as a red `Failed` chip; such rows show two chips.
2. **Severity chip only** — the mockup's look in every row, but after a failed check the row looks as if the findings
   were current, and nothing says the check failed.
3. **Status chip only, in the tone of the highest severity** — one chip per row, but `Findings detected` says less than
   the severity the issue asks for, and a failed check would still lose its severity.
4. **Keep the assessment message as the count line** — shows the failure text, but the line no longer carries the
   severities the removed chips showed.

## Decision

With active findings the Vulnerabilities cell of the runtime container list shows the highest active severity as its
chip and the severity counts as its count line; a status other than `Findings detected` is shown as a second chip
beside it. The texts, tones and order are stated in [Web UI](../areas/web-ui.md).

## Consequences

The stored assessment message no longer appears on the list; the detail page still shows it. The pages converted later
in #450 (My Images, Observed Images) can take the same cell; whether they do is decided in their issues.
