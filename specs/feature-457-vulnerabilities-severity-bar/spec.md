# Spec: Vulnerabilities page with a severity bar and without row rails

Source: Issue #457
Status: Draft

## Problem

On the Vulnerabilities page (`/vulnerabilities`) every advisory row has a colored rail on its left edge as well as the
severity chip in the row: the same information twice, in a style the flat refresh (#450) drops. The page gives no
overview of how the advisories are distributed over the severities, so a user has to page through the table or
filter four times to find out. The button that expands a row has no accessible name or state, so a screen reader
announces an unnamed button. The header still has an eyebrow label, and the panel repeats the page description.
The target layout, the column table and the texts are the issue's (#457, *Scope*); this spec links to them rather
than restating every pixel value.

## Scenarios

- S1: Given active advisories, when the user opens `/vulnerabilities`, then the page header shows `Vulnerabilities`
  with the description `Active advisories across all images, with the images and running containers each one
  affects.` (no eyebrow), followed by one panel. Its header shows, on the left, `Active advisories · {n}` (the
  ` · {n}` muted) and under it the severity bar with its legend, at most 360 px wide; on the right, the field
  `Filter` (placeholder `Advisory, title or package`, clearable) and the select `Severity` (`All`, `Critical`, `High`,
  `Medium`, `Low`), each with its label above. The panel has no description line under its title.
- S2: Given 31 active advisories, when the user types into `Filter` or picks a severity so that only 4 match, then the
  title reads `Active advisories · 4 of 31`, the table lists the 4, and the severity bar and its legend still show all
  31. When the filter is cleared the title reads `Active advisories · 31` again.
- S3: Given the table, then each row shows, without a colored rail: the expand button; the advisory identifier
  (semibold; a link that opens in a new tab when the reference is an absolute `http` or `https` address) with the
  title below it when there is one; the severity as a chip in the tone of its severity with `CVSS 9.8` below it when
  a score exists; the packages and the fixed versions joined with a comma, or `—`; the number of affected images and
  of running containers.
- S4: Given a collapsed row, then its expand button shows a downward chevron and is announced as `Show affected
  images`, collapsed (`aria-expanded="false"`). When the user activates it, the row and a detail below it take the
  subtle surface background; the detail, indented to the start of the *Advisory* column, shows the label `Affected
  images` and one image reference per line, linked to the image's detail page when the image is an observed image
  and plain text otherwise. The button now shows an upward chevron and is announced as `Hide affected images`,
  expanded (`aria-expanded="true"`). Activating it again collapses the row.
- S5: Given more than 25 matching advisories, then the bottom of the panel shows, right-aligned below a hairline,
  `Rows per page` with a select (25, 50, 100), the range (`1–25 of 31`) and the buttons `Previous page` and `Next
  page`; a button that cannot move is disabled with a muted icon. Given 25 or fewer matches, no pager is shown.
- S6: Given a window narrower than 960 px, then each row is a card in which the expand button can still be reached,
  and the filter field and the severity select each take the full width of the panel header.
- S7: While the advisories load, the page shows the table skeleton of the panel `Active advisories`.

## Errors and edge cases

- E1: The filter matches no advisory: the table shows `No advisories match the current filter.`, the title reads
  `Active advisories · 0 of {n}`, the bar still shows all advisories, and no pager is shown.
- E2: An advisory has no known severity (`NotSet`): the bar counts it as low, as the shared severity bar does
  ([Web UI](../../docs/areas/web-ui.md), *Shared display*), its chip uses the low tone, and, as today, the severity
  select lists it only under `All` — so the bar's low count may exceed what `Low` lists.
- E3: No active advisory at all: the page shows today's empty panel `No active vulnerability findings have been
  recorded yet.` with no count and no bar.
- E4: Loading fails: the page shows today's error alert in place of the skeleton.
- E5: A filter is set but hides nothing (every advisory matches): the title reads `Active advisories · {n}`, not
  `{n} of {n}`.
- E6: An expanded row that a filter hides stays expanded when it shows again, as today.

## Non-functional requirements

- N1: The page has no horizontal overflow at window widths of 390, 768 and 1280 px.
- N2: The expand button and the pager buttons are 44 × 44 px; the filter field and the severity select are at least
  44 px high.
- N3: The page keeps its persistent component state: the prerendered advisories are reused by the interactive render
  without a second load.

## Acceptance criteria

- AC1: The page shows the shared page header with the title and description of S1 and no eyebrow, and one panel
  `Active advisories` without a description line whose header holds the count, the severity bar with its legend, the
  labelled `Filter` field with its placeholder and the `Severity` select with its five options (S1, S6).
- AC2: The panel title reads `Active advisories · {all}` when no advisory is hidden and `Active advisories ·
  {matching} of {all}` when the filter or the severity select hides at least one (S2, E1, E5).
- AC3: The severity bar shows the distribution of all active advisories regardless of the filter, an advisory without
  a known severity counted as low (S2, E1, E2).
- AC4: No table row carries a severity rail class, `app.css` has no `.dug-rail-*` rule, and each row shows the cells of
  S3 with the severity as a chip in its severity's tone (S3, E2).
- AC5: The expand button carries `aria-label` `Show affected images` and `aria-expanded="false"` when collapsed and
  `Hide affected images` and `aria-expanded="true"` when expanded; an expanded row and its detail have the subtle
  background, and the detail shows the label `Affected images` with each observed image linked to its detail page and
  every other image as plain text (S4, E6).
- AC6: The advisories listed, their order, the free-text and severity filter rules, the page sizes, the advisory link
  rule, the empty-filter text, the empty and error states and the persistent component state behave as before (S2,
  S3, E1, E3, E4, N3).
- AC7: The pager is shown only when more than 25 advisories match, with `Rows per page`, the range and the buttons
  labelled `Previous page` and `Next page` (S5, E1).
- AC8: At 390, 768 and 1280 px the page has no horizontal overflow; below 960 px the rows are cards with a reachable
  expand button and the filter and select take the full width (S6, N1, N2).
- AC9: `docs/areas/web-ui.md` describes the page's severity overview, the count in the panel title and the expand
  button's accessible name (S1–S5).

## Out of scope

- A deep link that opens the page with a filter set.
- Sorting by clicking a column head.
- The header navigation of the target image (#454).
- Changing which severities the severity select offers or how it matches an advisory without a known severity (E2).
- S7's skeleton needs no criterion: the page already shows `TableSkeleton` for `Active advisories` while loading.

## Open questions

- Does the issue's "including those of the mobile card layout" name rail rules that exist? Answered: no — `app.css`
  has exactly four `.dug-rail-*` rules (critical, high, medium, low), none in a media query; `Vulnerabilities.razor.cs`
  is their only user (`GetSeverityRailClass`), and `VulnerabilitiesTests` asserts `dug-rail-critical`.
- Does today's page link only `http`/`https` references, as the issue says "as today"? Answered: yes — the view
  service passes the reference through `VulnerabilityViewMapper.SanitizeHttpUrl`, which returns null for anything but
  an absolute `http` or `https` address, and the page links only a non-blank reference.
- Which severity texts can an advisory carry? Answered: the highest `VulnerabilitySeverity` of its findings as text —
  `Critical`, `High`, `Medium`, `Low` or `NotSet`; `NotSet` is the "other" severity of AC3 and E2.
- Does a severity summary for all advisories exist? Answered: no — the dashboard's summary counts only advisories of
  running containers; the page's bar counts the page's own advisory list (a plan decision how).
- Are the pager texts MudBlazor's defaults? Answered: they are fixed by the issue (`Rows per page`, `1–25 of 31` with
  an en dash); whether `MudTablePager` renders them unchanged is a third-party rendering detail the plan checks with a
  probe before it plans the markup.

## Area documents

- `docs/areas/web-ui.md`, *Pages and routes*: the `/vulnerabilities` row adds the severity bar of all active
  advisories and the count `{matching} of {all}` in the panel title; the Vulnerabilities bullet keeps its filter,
  paging and link rules and adds that the bar ignores the filter and that the expand button is announced as `Show
  affected images` / `Hide affected images`

## Challenge notes

Devil's Advocate, mode `spec`, for `/home/user/DockerUpdateGuard/specs/feature-457-vulnerabilities-severity-bar/spec.md` (issue #457)

The spec holds up on the main points, and I have no major objections. I checked each `Answered:` open question against the code and found nothing that contradicts them:
- **Rails:** `app.css` has exactly four `.dug-rail-*` rules (lines 994–1009), none inside a media query. `Vulnerabilities.razor.cs:116` is their only user, and `VulnerabilitiesTests.cs:164` is the only test that asserts one.
- **Severity of an advisory:** it is the highest severity of its findings, written as text (`ApplicationViewService` `Severity = advisoryGroup.Max(...).ToString()`).
- **Low tone for unknown severities:** `StatusToneFormatter.GetSeverityTone` maps anything unknown to Low, so the low tone in E2 is right.
- **Severity bar:** `SeverityBar` adds `OtherCount` to the low segment, which matches AC3 and E2.
- **Pager:** today it is shown only when `filteredItems.Count > 25` (`Vulnerabilities.razor`, `PagerContent`).
- **Expanded rows:** they are kept in `_expandedAdvisoryIds` and survive filtering, which matches E6.

Minor objections. Each is written as an instruction for the spec's *Challenge notes*:

1. **Chip text for `NotSet` is not specified (S3, E2, AC4).** Today's chip prints the raw enum text `NotSet` (`Vulnerabilities.razor:97`, `@context.Severity`). The refreshed runtime container list shows `Unknown` in the low tone (`docs/areas/web-ui.md`, *Shared display*), and so does `VulnerabilitySeverityChips.razor:23`. State which text the chip shows for an advisory without a known severity, so the test can assert it. Either keep `NotSet` as today or use `Unknown` to match the rest of the refresh.

2. **The `SectionPanel` header cannot render the target layout as it stands.** `SectionPanel.razor` renders `Title` as a plain string inside `<h2 class="dug-panel__title">`, with `HeaderContent` in a sibling div. That allows no muted ` · {n}` part inside the title and no bar under the title in the left group. The component has 14 users. If the plan extends it, add a constraint (for example to *Out of scope* or N-level): every other panel renders unchanged. Also say whether the accessible title of the `h2` includes the count.

3. **The pager may show more buttons than the issue wants (AC7 and S5).** As far as I recall MudBlazor's markup (I could not inspect the 9.14.0 package here), `MudTablePager` renders first-page and last-page buttons as well as previous and next. AC7 as written passes even with four buttons. The issue wants exactly two icon buttons. Change the wording to "only the buttons `Previous page` and `Next page`", and have the plan's MudBlazor probe confirm the default markup.

4. **Edge case missing: filtering while on a later page.** A user on page 2 of 31 types a filter that leaves 4 matches. The pager is then hidden, but `MudTable` keeps its current page. I did not verify whether MudBlazor 9.14 clamps the page in that case. Add an edge case saying the table lists the matching advisories from their first page, and have the Tester cover it. If today's page shows an empty table there, that is a defect this layout makes more visible, and the Lead decides whether it is in scope.

5. **AC8 cannot be checked by a bUnit test as written.** "No horizontal overflow at 390, 768 and 1280 px" needs a browser. Earlier refresh pull requests checked layout with stylesheet tests (`AppStylesheetRuntimeContainersTests.cs` in #603). Either narrow AC8 to stylesheet rules (for example full width below 960 px, no fixed widths over 390 px), or mark it as a `manual:` check so the plan names who runs it and on which build (`.squad/routing.md`, *Criteria verified only in CI*).

6. **Two loose ends in cleanup and documentation.**
   - *Dead helper:* once the chip uses `StatusChip` with `StatusToneFormatter.GetSeverityTone`, nothing calls `VulnerabilityDisplayFormatter.GetSeverityColor` any more. Its only caller is `Vulnerabilities.razor.cs:108`; `GetStatusColor` keeps five callers. State that the helper and its test (`VulnerabilityDisplayFormatterTests.cs:32`) are removed, so no dead code is left behind (issue §6).
   - *Wording for AC9:* the *Shared display* bullet in `docs/areas/web-ui.md` says the severity bar shows "the active findings". For this page, the documentation should say the bar counts advisories, one per advisory at its highest severity.
