# Result: issue #735

**Tier: `patch`.** This is one Razor cell's markup (a wrapper, an existing class, a utility class), one extended test and one area-document sentence. That makes about 25 changed lines (limit 30), with no logic, control flow, dependency, permission or schema change. The files are in no security area, so it is not `patch/security`.
**Security areas touched:** none.
**Decision record:** none. The fix applies the wrapping chip row `VulnerabilityListCell` and `SharedBaseImages` already use.

## Root cause

In `BaseImageChainTable.razor` the status chip, each severity chip and the `{n} active · {source}` text are direct children of the *Vulnerabilities* `<td>`. Up to 960 px `app.css` makes each cell of a `.section-table` a flex row (`display: flex; justify-content: space-between`) without `flex-wrap`. Every child becomes a flex item on one line, and `.dug-chip` is `white-space: nowrap`, so the chips hold the card open.

## Verified facts

Measured in headless Chrome with the shipped `app.css`, MudBlazor 9.17.0 CSS and hand-built markup of the cell, not the running app. The rows compare the old markup with the edit below, using `Findings detected` and four severity chips.

| Window | Old: needs / has | New: needs / has |
| --- | --- | --- |
| 320 px, counts of 3 | 564 / 239 px | 254 / 254 px |
| 600 px, counts of 3 | 564 / 511 px | 526 / 526 px |
| 960 px, counts of 3 | 564 / 542 px | 542 / 542 px |
| 700 px, counts of 128 | 626 / 611 px | 626 / 626 px |
| 961 px, both counts | 511 / 511 px | 511 / 511 px |
| 1200 px, both counts | 750 / 750 px | 750 / 750 px |

- The issue's claim is **confirmed**. Its 570 px is 564 px here, and its panel widths differ by a few px. The available width also differs between old and new where only one of them has a vertical scrollbar.
- With the new markup no chip leaves its cell at 320, 360, 400, 480, 600, 700 or 960 px, for counts of 3 and 128.
- The wrapper alone is not enough. At 320 px `Findings detected` beside the label still sticks out of the card, so the cell itself must wrap too (`flex-wrap`).
- `flex-wrap` is a MudBlazor utility class (`.flex-wrap{flex-wrap:wrap !important}`). Above 960 px the cell is a table cell, so the class has no effect there.
- Side effect above 960 px: the chips stand 0.35rem apart, as on the list pages, and the row is about 5 to 9 px taller. The table still fits its panel.

## Acceptance criteria

- **AC1:** In *Base image chain* the status chip and all severity chips stand in one wrapping chip row (`dug-vulnerability-cell__chips`). The row and the `{n} active · {source}` line are together in a single block, which is the cell's only child element.
- **AC2:** The *Vulnerabilities* cell carries `flex-wrap`, so up to 960 px the block moves below the label when it does not fit beside it, and the card stays inside its panel.

## Exact edits

Keep CRLF line endings and no final newline.

### 1. `src/DockerUpdateGuard/Components/Common/BaseImageChainTable.razor` (orchestrator)

Covered by the test below. Replace the whole `<MudTd DataLabel="Vulnerabilities">…</MudTd>` with:

```razor
            <MudTd DataLabel="Vulnerabilities" Class="flex-wrap">
                <div>
                    <span class="dug-vulnerability-cell__chips">
                        <StatusChip Text="@context.VulnerabilityAssessment.Status" Tone="@StatusToneFormatter.GetStatusTone(context.VulnerabilityAssessment.Status, context.VulnerabilityAssessment.SeveritySummary)" />
                        <VulnerabilitySeverityChips Summary="context.VulnerabilityAssessment.SeveritySummary" />
                    </span>
                    <span class="table-secondary">@($"{context.VulnerabilityAssessment.ActiveFindingCount} active · {context.VulnerabilityAssessment.Source}")</span>
                </div>
            </MudTd>
```

### 2. `docs/areas/detail-pages.md`, *Layout* (orchestrator, +25 words, about 3,075 of 5,000)

Covered by *Format check* and the review. Replace the line `- Up to 960 px the tables show as cards; above 960 px every table shows as a table with its head.` with:

```markdown
- Up to 960 px the tables show as cards; above 960 px every table shows as a table with its head. In the cards of
  *Base image chain* the chips of *Vulnerabilities* wrap inside the card; a chip row too wide to stand beside the
  label starts below it.
```

The sentence "every other status chip stays on one line" stays true, because each chip stays whole. I found no other document that needs a change, and the repository has no changelog.

## Test (`squad-tester`, on the unfixed head, before the edits)

Extend the existing test `BaseImageChainTableWithBaseImagesShowsRowsAndColumns` in `src/Tests/DockerUpdateGuard.Tests/BaseImageChainTableTests.cs`. A new test would break the line budget.

- Keep `[TestCategory("AC5")]` and add `[TestCategory("AC1")]` and `[TestCategory("AC2")]`.
- After the existing assertions on `vulnerabilities`, add these, at most 8 lines, each with an assert message:
  - **AC1:** `vulnerabilities.Children` has exactly one element. This fails without the `<div>`.
  - **AC1:** the trimmed texts of `vulnerabilities.QuerySelectorAll("div > .dug-vulnerability-cell__chips > .dug-chip")` are exactly `Findings detected`, `2 High`, in that order. This fails without the chip row, or when a chip stands outside it.
  - **AC2:** `vulnerabilities.ClassList.Contains("flex-wrap")` is true. This fails without the class.

All three conditions are false on the unfixed head, so the test must fail there. The existing assertions stay unchanged and must still pass after the edits. The method grows from about 52 to about 62 lines. I could not read the RH2008 limit from the analyzer, but test methods of over 120 lines exist on `main`. I did not run the *Analyzer gate*, so diagnostics these files already carry are unchecked.

Unit tests cannot check layout widths. The measurements above are the evidence for those.

## Gates

*Gates of a patch*, row "production code": *Format check*, *Analyzer gate*, *Test with coverage*, *Coverage gate*. Also run `scope-check.py --tier patch`. No `--check` command is needed, because the change touches no stylesheet, script or configuration file.

## Alternatives rejected

- **`flex-wrap` on the cell without a wrapper:** it fits, but `space-between` spreads the chips across each line with uneven gaps.
- **A new rule in `app.css`:** it has the same effect as the utility class, but costs more lines and a stylesheet test.

RESULT: DONE
