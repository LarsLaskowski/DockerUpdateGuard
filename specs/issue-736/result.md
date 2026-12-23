**Tier: `patch`.** The change is two CSS width literals in `app.css`, the two test data rows that pin them, and the two sentences that describe them. It has no logic, control flow, markup, dependency, permission or schema change. It comes to about 15 changed lines outside `specs/` (limit 30).
**Security areas touched:** none.
**Decision record:** no new one. 0106 is edited in place. It is unreleased: its file is not in tag `v1.4.0`, the newest tag on origin. Its decision (pixel widths sized for the longest value) stays as it is; only one consequence becomes untrue.

## Problem / root cause
The column widths include the cell padding.
- From 1200 px the column is 124 px minus 2 × 16 px padding, which leaves 92 px.
- Below 1200 px it is 104 px minus 2 × 6 px padding, which also leaves 92 px.

The date needs 92.28 px (Inter 14 px, tabular figures, MudBlazor body2 letter spacing of 0.01071em). `overflow-wrap: anywhere` plus the hyphen then breaks it.

## Verified facts
I checked these with a static Chromium page in the scratchpad. It used the shipped `app.css`, the Inter font and the MudBlazor 9.17.0 stylesheet, a hand-written copy of the table markup, and a 15 px scrollbar allowance. I did not run the application itself.

| Claim | Result |
| --- | --- |
| The date breaks today | Confirmed at 961, 1024, 1199, 1200, 1280 and 1440 px |
| The date is 92.3 px wide and the column leaves 92 px | Confirmed (92.28 px; tabular figures make every date equally wide) |
| 108 px / 128 px fixes it | Confirmed at the same six widths: 96 px left, no date breaks, including the smaller resolved date under *Status* |
| Side effects | No head word or chip breaks and the table does not outgrow its panel (536 px at a 961 px window). *Advisory* and *Package* lose 2 px each. The sample texts that break in them (`CVE-2026-0001`, the word `certificates`) are the same ones as before. |
| "*Advisory* and *Package* … are narrower at 1200 px than at 1199 px" | Still true (116/120 px against 165/179 px inner width) |

## Options considered
- **108 px / 128 px (chosen):** leaves 3.7 px of reserve for rounding.
- **106 px / 126 px:** also works, but leaves only 1.7 px.
- **110 px / 130 px:** takes more from the text columns for no gain.

## Acceptance criteria
- **AC1:** Above 960 px the table still has a fixed layout and the width of its panel. Covered by the existing, unchanged `AppStylesheetVulnerabilityFindingsTableStaysInsidePanelAbove960Px`.
- **AC2:** *First seen* is 128 px wide from 1200 px and 108 px from 961 px to 1199 px. The other three sized columns keep their widths. Covered by `AppStylesheetVulnerabilityFindingsTableColumnWidthsMatchWindowWidth` with the two rows adapted in edit 2.
- **AC3:** `docs/areas/detail-pages.md` (*Vulnerability findings table*) states the new widths and that no date breaks from 961 px, and 0106 no longer says the date can break. The Reviewer checks this by reading.

The criterion ids match the `TestCategory` values these tests already carry. A unit test cannot measure rendered text, so the evidence that no date breaks is the browser measurement above.

## Exact edits (orchestrator)
All files use CRLF; keep it. The test file has no final newline.

**1. `src/DockerUpdateGuard/wwwroot/app.css`**, selector `.vulnerability-findings-table .vulnerability-findings-table__first-seen`. Covered by AC2's test.
- In `@media (min-width: 960.02px)`: `width: 124px;` → `width: 128px;`
- In `@media (min-width: 960.02px) and (max-width: 1199.98px)`: `width: 104px;` → `width: 108px;`
- Leave the `width: 104px;` of `__severity` in the first block unchanged.

**2. `src/Tests/DockerUpdateGuard.Tests/AppStylesheetVulnerabilityFindingsTableTests.cs`**
- `[DataRow(TableContext, "first-seen", "124px")]` → `[DataRow(TableContext, "first-seen", "128px")]`
- `[DataRow(NarrowContext, "first-seen", "104px")]` → `[DataRow(NarrowContext, "first-seen", "108px")]`

Apply this edit before edit 1: both rows must fail on the unfixed stylesheet. No Tester launch is needed, because the covering test exists and only its expected values change.

**3. `docs/areas/detail-pages.md`**, *Vulnerability findings table*, last bullet (no net growth)
- Replace
  `  *First seen* 124 px and *Status* 122 px; below 1200 px they are 84 px, 11.5 %, 104 px and 112 px, and the horizontal`
  with
  `  *First seen* 128 px and *Status* 122 px; below 1200 px they are 84 px, 11.5 %, 108 px and 112 px, and the horizontal`
- Replace the two lines
  `  at 1200 px than at 1199 px. From 961 px no head word or chip breaks; the date in *First seen*`
  `  can break at its hyphen.`
  with the one line
  `  at 1200 px than at 1199 px. From 961 px no head word, chip or date breaks.`

**4. `docs/decisions/0106-the-vulnerability-findings-table-sizes-its-fixed-values-in-pixels.md`**, *Consequences*, first bullet
- Replace
  `- The date in *First seen* can still break at its hyphen: it is 92.3 px wide and its column leaves 92 px.`
  with
  `- The date in *First seen* is 92.3 px wide and its column leaves 96 px, so it stays whole; the time wraps below it.`
- Status, date and index row stay unchanged.

I searched `docs/` and `README.md` for `124`, `104`, `92 px` and `92.3`. No other sentence states these widths. `ARCHITECTURE.md` needs no edit.

## Checks
- `scope-check.py --tier patch`
- `gate-stamp.py` with this check for the stylesheet: `--check "dotnet test src/Tests/DockerUpdateGuard.Tests/DockerUpdateGuard.Tests.csproj -c Release --no-build --filter FullyQualifiedName~AppStylesheetVulnerabilityFindingsTableTests"`. It needs a current Release build.
- I did not run the *Analyzer gate* on the test file. It last changed in #737, and only two string literals change here, so I expect no diagnostics.
- `figure-check.py` may flag `104` in `detail-pages.md`. That is the *Severity* width from 1200 px, which is still correct.

RESULT: DONE
