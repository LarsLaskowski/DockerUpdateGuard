# Plan: The Low severity filter lists the advisories the bar counts as low

Source: Issue #643
Tier: standard — the *Severity* filter of the Vulnerabilities page lists different advisories (a behavior change), and no security control changes.
Security areas touched: none

## Problem / root cause

The severity bar counts an advisory whose severity does not parse as one of the four known ones as low
(`Components/Common/SeverityBar.razor.cs:37`, `Summary.LowCount + Summary.OtherCount`, fed by
`VulnerabilityOverviewFormatter.CreateSeveritySummary`, which groups by `ParseSeverity` at
`UI/VulnerabilityOverviewFormatter.cs:19-20`). The *Severity* filter compares the raw severity text with the option
(`Components/Pages/Vulnerabilities.razor.cs:158`, `string.Equals(entity.Severity, _severityFilter, OrdinalIgnoreCase)`),
so an advisory with the text `NotSet` (or an undefined number) is counted under `low` but listed by no option except
`All`. Decision: the filter follows the bar ([0098](../../docs/decisions/0098-the-low-severity-filter-lists-advisories-without-a-known-severity-as-the-bar-counts-them.md)).

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The bar's low segment is low plus unknown | `SeverityBar.razor.cs:37` | confirmed |
| 2 | The page's summary groups by `ParseSeverity`, which returns `NotSet` for a text that does not parse or parses to an undefined value | `VulnerabilityOverviewFormatter.cs:19-20`, `55-63` (`Enum.TryParse` + `Enum.IsDefined`) | confirmed |
| 3 | The filter compares the raw text, case-insensitively | `Vulnerabilities.razor.cs:156-159` | confirmed |
| 4 | The page's severity text is the stored enum's `ToString()`, so an unknown severity arrives as `NotSet` or an undefined number | `ApplicationViewService.cs:1322` | confirmed |
| 5 | The filter options are fixed: `All`, `Critical`, `High`, `Medium`, `Low` | `Vulnerabilities.razor.cs:31` | confirmed |
| 6 | An unknown severity's chip reads `Unknown` in the low tone | `VulnerabilityOverviewFormatter.cs:39-44`, `StatusToneFormatter.cs:88-106` | confirmed |
| 7 | The bar component is shared with the dashboard, which this plan does not change | `Dashboard.razor:157`; only `Vulnerabilities.razor.cs` holds the filter | confirmed |
| 8 | Issue: the bar reads `13 low` while `Low` lists fewer, with the data of `VulnerabilitiesSeverityBarCountsAllAdvisoriesWhileFiltered` | `VulnerabilitiesRenderTests.cs:176-192`, `761-772`: 9 `Low` + 4 `NotSet` → legend `13 low`, `Low` lists 9 | confirmed |
| 9 | Issue: `list-pages.md` documents "only under `All`"; no decision record states it | `docs/areas/list-pages.md:111-112`; `grep` of `docs/decisions/` for the rule finds none | confirmed |
| 10 | #457 set the rule that an advisory of another severity counts as low | issue #457 body, section 2 | confirmed |
| 11 | `ParseSeverity`'s summary ("mapping an unknown or numeric text to not set") is inaccurate: `"1"` parses to `Low` (defined), only an undefined number maps to `NotSet`; no effect, as fact 4 never yields a defined number as text | `Enum.TryParse` accepts numeric text; `IsDefined(1)` is true | confirmed |

## Acceptance criteria

- AC1: On the Vulnerabilities page, for every legend entry of the severity bar, choosing the *Severity* option of the
  same name lists exactly as many advisories as the entry counts, and the four options `Critical`, `High`, `Medium`,
  `Low` together list every advisory once — with known severities in mixed letter case and unknown ones (`NotSet`,
  a text that is no severity, an undefined number, an empty text).
- AC2: `VulnerabilityOverviewFormatter.GetSeverityFilterOption` returns `Critical`, `High`, `Medium` or `Low` for a
  text that parses to that severity, case-insensitively, and `Low` for every other text, `null` and the empty text
  included.
- AC3: `docs/areas/list-pages.md` states that the severity select lists an advisory without a known severity under
  `Low`, as the bar counts it, and no longer says "only under `All`".

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `VulnerabilitiesSeverityFilterListsEachLegendCount` | `src/Tests/DockerUpdateGuard.Tests/VulnerabilitiesRenderTests.cs` |
| AC2 | `VulnerabilityOverviewFormatterGetSeverityFilterOptionReturnsExpectedOption` (data rows) | `src/Tests/DockerUpdateGuard.Tests/VulnerabilityOverviewFormatterTests.cs` |
| AC3 | check: the Reviewer reads the changed paragraph of `docs/areas/list-pages.md` in step 8 | — |

AC1 cases: items built with `CreateItems(count, severityOf)` of the render tests, at most 25 per option (no paging),
with at least `Critical` and `critical`, `HIGH`, `Medium`, `Low` and `low`, `NotSet`, `Negligible`, `7` and `""`.
The test reads the legend (`GetLegend`), and for each entry `{n} {name}` sets the select (`MudSelect<string>`
`ValueChanged`, as `VulnerabilitiesSeverityFilterListsOnlyThatSeverity` does) to the option whose text equals `name`
ignoring case, then asserts the count text `· {n} of {total}` (`.vulnerabilities-count`) and `{n}` rows
(`.vulnerabilities-table__expand`); finally the four options' row counts sum to the total. On the current code it
fails at `Low` (the raw comparison lists only `Low`/`low`).

AC2 data rows: `Critical`, `critical` → `Critical`; `HIGH` → `High`; `Medium` → `Medium`; `low` → `Low`; `NotSet`,
`Negligible`, `7`, `""`, `null` → `Low`.

## Approach

- `VulnerabilityOverviewFormatter` gets `GetSeverityFilterOption` in its `Methods` region (beside `FormatSeverity`):
  `ParseSeverity(severity)`, and `nameof(VulnerabilitySeverity.Low)` when that is `NotSet`, else the parsed value's
  name. It is the one place that says which option lists an advisory; the bar's own unknown-as-low stays in
  `SeverityBar` (it sums counts, not texts), and AC1 pins that both agree.
- `Vulnerabilities.razor.cs:158`: the predicate becomes
  `string.Equals(VulnerabilityOverviewFormatter.GetSeverityFilterOption(entity.Severity), _severityFilter, StringComparison.OrdinalIgnoreCase)`.
  The `All` branch, the options and their labels stay.
- Related defect (fact 11): the Dev corrects `ParseSeverity`'s summary to "mapping a text that is no severity or an
  undefined number to not set"; no behavior changes.
- No new user-visible output: options, labels, legend and chips keep their text.

Early draft PR: no

## Options considered

1. **Filter like the bar (chosen)** — applies #457's rule, which the bar, the chip tone and Web UI's assessment tone
   already follow, to the filter; one page changes. A row under `Low` reads `Unknown`, which stays true.
2. **Unknown as its own segment, legend entry and option** — reverses #457's product rule on both pages with the
   shared bar (the dashboard too), needs a fifth segment color that keeps decision 0087's contrast steps in both
   themes, and changes Web UI's tone rule; a product decision wider than this defect, left to a new issue if wanted.
3. **Keep the filter, legend `low (incl. unknown)`** — explains the number but leaves a legend count no option
   reproduces, so the issue's first criterion cannot hold; it also lengthens the dashboard's legend.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `UI/VulnerabilityOverviewFormatter.cs` | new `GetSeverityFilterOption`; `ParseSeverity` summary corrected |
| DockerUpdateGuard | `Components/Pages/Vulnerabilities.razor.cs` | filter predicate at line 158 |

## Signatures (for the Dev's skeleton)

- `public static string GetSeverityFilterOption(string? severity)` in the `internal static class
  VulnerabilityOverviewFormatter` (XML: summary "Resolves the severity filter option that lists an advisory, a
  severity that is not known counting as low", `<param name="severity">Severity name, if any</param>`,
  `<returns>Filter option</returns>`). One parameter, no keyword name, no nested type.

The page change is no API; the skeleton holds nothing of it, so AC1 fails on the skeleton through the unchanged
predicate.

## Test files

`src/Tests/DockerUpdateGuard.Tests/VulnerabilitiesRenderTests.cs` (AC1) and
`src/Tests/DockerUpdateGuard.Tests/VulnerabilityOverviewFormatterTests.cs` (AC2), both existing.

Existing test code that calls a changed signature: none. Kept unchanged: `VulnerabilitiesSeverityFilterListsOnlyThatSeverity`
(only known severities, same result), `VulnerabilitiesSeverityBarCountsAllAdvisoriesWhileFiltered` (free-text filter
only), `SeverityBarTests` (bar unchanged).

Files of the change no unit test can cover: none.

## Areas

- `docs/areas/list-pages.md (+45 words)`, 2366 words now (counted as `decision-check.py` counts, limit 5000): in *Vulnerabilities page header and panel*, the sentence "The severity
  select lists an advisory without a known severity only under `All`." becomes the rule of AC3 (an advisory is
  listed under the option the bar counts it in, so each legend count is what its option lists); *Related decisions*
  gets the 0098 entry.

## Documentation updates

- `docs/areas/list-pages.md` — as *Areas* says (Dev, after the code is green).
- Swept: `docs/areas/web-ui.md` (bar and tone rules: already "unknown counts as low", unchanged),
  `docs/ARCHITECTURE.md` and `README.md` (no mention of the filter): no change. No changelog file; the PR's
  release-notes label covers the PR template's item.

## Architecture check

No guarantee of `.squad/project.md` is touched: the change is page-local UI filtering in the host project, no I/O,
no entity or service change.

## Security considerations

- [x] No limits.
- [x] No exception reaches a user-visible message: the helper only parses and compares text.

## Decision records

- `docs/decisions/0098-the-low-severity-filter-lists-advisories-without-a-known-severity-as-the-bar-counts-them.md` (Proposed, indexed)

## Out of scope / follow-ups

- Showing unknown severities separately (option 2) on the bar of both pages: a product decision, not filed by this
  run.

## Challenge notes

Devil's Advocate, mode plan, issue #643 (`/home/user/DockerUpdateGuard/specs/issue-643/plan.md`, `/home/user/DockerUpdateGuard/docs/decisions/0098-the-low-severity-filter-lists-advisories-without-a-known-severity-as-the-bar-counts-them.md`)

The plan holds up. I found no major objections. I checked its claims against the code:

- **Bar.** `SeverityBar.razor.cs` adds `LowCount + OtherCount` into the low segment. `VulnerabilityViewMapper.CreateSeveritySummary` puts every key other than Critical, High, Medium and Low into `OtherCount`. `ParseSeverity` uses `TryParse` plus `IsDefined`, so `NotSet`, `Negligible`, `7` and `""` become NotSet, and `"1"` becomes Low (fact 11 is correct). The enum has no `Unknown` or `Negligible` member (`DockerUpdateGuard.Data/Entities/VulnerabilitySeverity.cs`).
- **Filter.** The predicate at `Vulnerabilities.razor.cs:158` compares raw text. The options are fixed at line 31. The bar's input is `_items`, not the filtered list (`Vulnerabilities.razor:36`).
- **Severity text.** `UI/ApplicationViewService.cs:1321` produces the text with `summary.Severity.ToString()`.
- **Test data.** `GetDefaultSeverity` (`VulnerabilitiesRenderTests.cs:761-772`) gives 9 Low and 4 NotSet, so the legend shows "13 low" while the Low option lists 9. This confirms the defect.
- **AC1 count text.** The count text is `· {FormatAdvisoryCount}` (`Vulnerabilities.razor:32`). It only reads `{n} of {total}` when the option hides something. With the mixed data AC1 prescribes, no single option lists every advisory, so the asserted form `· {n} of {total}` holds. The 25-per-option cap does avoid paging.
- **Existing tests.** The only other test that picks `Low` is `VulnerabilitiesSeverityChangeOnLaterPageShowsFirstPage` (`VulnerabilitiesRenderTests.cs:551-558`). Its data is only Medium and Low, so it is unaffected.
- **Alternatives.** Option 2 (show unknown separately) would change the shared bar and reverse the #457 rule. Leaving it out of scope is reasonable. The record is indexed (`docs/decisions/README.md:166`), and `docs/areas/list-pages.md:111-112` holds the sentence AC3 replaces.

Objections:

1. **minor** — The plan treats `VulnerabilitiesSeverityFilterListsOnlyThatSeverity` as a render-test example ("as `VulnerabilitiesSeverityFilterListsOnlyThatSeverity` does"; "Kept unchanged"). That test is actually in `src/Tests/DockerUpdateGuard.Tests/VulnerabilitiesTests.cs:252`. Instruction for the Tester: in `VulnerabilitiesRenderTests.cs`, use that file's own `SelectSeverityAsync` helper (`VulnerabilitiesRenderTests.cs:816`) to set the select, rather than copying the inline `ValueChanged` call from `VulnerabilitiesTests.cs`. Leave the test in `VulnerabilitiesTests.cs` unchanged. Its data is Critical, High, critical and Low only, so the new predicate gives the same result. Why minor: it is a wrong location reference, and the approach is unaffected.
