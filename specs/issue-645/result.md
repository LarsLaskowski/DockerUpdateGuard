## Lead result: issue #645 (mode `plan`)

**Tier: `patch`.** All five corrections change wording only. The tier can't be `docs` because two of the files are under `docs/areas/` and `docs/decisions/`, which that tier excludes. No production code, logic or dependency changes, and the edits below add up to about 18 changed lines, under `PATCH_MAX_LINES` (30). No new decision record is needed: record 0079 only gets its stale title corrected.
**Security areas touched:** none.
**Grouping:** one issue, so there is no Triage grouping to confirm.

### Verified facts
1. Only `StatusChip` and `ScanStatusIndicator` use `StatusToneFormatter` (`StatusChip.razor.cs:29` gets the CSS name for the `Tone` its callers compute; `ScanStatusIndicator.razor.cs:23`). `SeverityBar.razor.cs:34-37` hard-codes "critical"/"high"/"medium"/"low". `PageHeader` and `SectionPanel` have no tone. **Confirmed.** The text is at `docs/ARCHITECTURE.md:462-466`, not 451-453 as the issue says.
2. `VulnerabilityListCell` is used by `MyImages.razor:75`, `ObservedImages.razor:129` and `RuntimeContainers.razor:111`. `VulnerabilityStatusChips` is used by `VulnerabilityListCell.razor:7`, `SharedBaseImages.razor:75` (page title "Base Images") and also `ImageDetailView.razor:18`, which the issue does not mention. The `Components\Common` paragraph names neither. **Confirmed, with that addition.**
3. Nothing in `src/` contains `MudChart` or `ResourceUsageChartBuilder`. `ResourceHistoryChart.razor` shows no time labels: its range text is "Min … · max …" or "Max … ↓ / … ↑" (`ResourceHistoryChart.razor.cs:112-132`), and `docs/areas/detail-pages.md:169` already documents it. **Confirmed**, so the sentence is removed, not rewritten. It is at `web-ui.md:26-27`, not 38-39.
4. The stray blank line is `docs/areas/web-ui.md:348`. It sits between the `[0095]` and `[0079]` entries, not between `[0078]` and `[0079]` as the issue says. **Confirmed.**
5. The 0079 title is stale: `ScanStatusDisplayFormatter` and `VulnerabilityDisplayFormatter` no longer exist in `src/`. The record is unreleased: `git tag --contains 0cc1baf` (the commit that added it) is empty, and the latest tag on origin is v1.3.11. The stale title appears in three places: the record heading, the index row (`docs/decisions/README.md:147`) and the description in `web-ui.md:349-350`. In `ARCHITECTURE.md:465` it appears only inside the file name of the link. **Confirmed.**

Related defect, not fixed here: the *Decision* section of 0079 still says the two old formatters "stay unchanged for the pages that have not adopted the components". Its *Consequences* section records their removal in #459, so this edit leaves it alone.

### Options considered
- **Rename the 0079 file and its three links:** lost. Git would count a rename-with-edit plus four link changes toward the patch budget, and possibly the whole file if rename detection is off. The README rules don't require the file slug to match the title.
- **Change only the heading, the index title and the web-ui description (chosen).**
- **Item 3, describe the SVG range text in web-ui.md instead of deleting the sentence:** lost, because `detail-pages.md:169` already states it.
- **Item 1, the issue's exact word order:** lost. It would leave the clause "which is the only status mapping since the last page conversion" hanging off "section panel". The order below keeps it attached to `StatusToneFormatter`.

### Exact edits (orchestrator; all files CRLF without a final newline — keep both)
**E1 — `docs/ARCHITECTURE.md` lines 462-464.** Replace:
```
  and the status chip, scan status
  indicator, severity bar, page header and section panel, which take their
  tone from `UI\StatusToneFormatter`
```
with:
```
  the severity bar, page header and section panel, and the status chip and
  scan status indicator, which take their tone from `UI\StatusToneFormatter`
```
The `([decision 0079](…))` line and the "which is the only status mapping since the last page conversion." line after it stay unchanged.

**E2 — `docs/ARCHITECTURE.md`.** After line 447 (`  widgets shared between the image and container detail pages,`), insert:
```
  the vulnerability list cell shared by the My Images, Observed Images and
  Runtime Containers lists and its status chips, which the Base Images list
  and the image detail pages show too,
```

**E3 — `docs/areas/web-ui.md` lines 25-27.** Replace:
```
- Timestamps are shown in UTC as `yyyy-MM-dd HH:mm UTC`, the same for every browser and independent of the time zone and
  culture of the server process. The resource chart labels are UTC too: the first and the last label read
  `MM-dd HH:mm UTC`, the visible labels between them `HH:mm`.
```
with:
```
- Timestamps are shown in UTC as `yyyy-MM-dd HH:mm UTC`, the same for every browser and independent of the time zone and
  culture of the server process.
```

**E4 — `docs/areas/web-ui.md` line 348.** Delete the empty line between the `[0095]` entry and the `[0079]` entry.

**E5 — `docs/decisions/0079-statuses-map-to-tones-in-one-mapping-beside-the-chip-colors-of-unconverted-pages.md` line 1.** Change it to `# 0079: Statuses map to tones in one mapping`. The file name stays.

**E6 — `docs/decisions/README.md:147`.** Change the title cell `Statuses map to tones in one mapping, beside the chip colors of unconverted pages` to `Statuses map to tones in one mapping`. The link, status and date stay.

**E7 — `docs/areas/web-ui.md:350` (the `[0079]` entry's continuation line).** Change `  map to tones in one mapping, beside the chip colors of unconverted pages.` to `  map to tones in one mapping.`

### Acceptance criteria, with the check for each
- **AC1:** the tone sentence names only the status chip and scan status indicator as taking their tone from `StatusToneFormatter` (E1). Check: Reviewer reads it against the code paths in fact 1.
- **AC2:** the `Components\Common` paragraph names the vulnerability list cell and its status chips with their users (E2). Check: Reviewer, against fact 2.
- **AC3:** `web-ui.md` no longer claims chart time labels (E3). Check: `grep -n "MM-dd HH:mm UTC" docs/areas/web-ui.md` finds nothing.
- **AC4:** the *Related decisions* list of `web-ui.md` has no blank line inside it (E4). Check: Reviewer reads the diff.
- **AC5:** the 0079 title reads "Statuses map to tones in one mapping" in the heading, the index row and the `web-ui.md` entry (E5-E7). Check: `grep -rn "chip colors of unconverted pages" docs` matches only inside the unchanged file-name links. `python3 .squad/tools/decision-check.py` passes (index and links).
- **AC6:** gates pass. `python3 .squad/tools/config-check.py`, `python3 .squad/tools/decision-check.py`, *Format check* (the documentation-only row of *Gates of a patch*), and `scope-check.py --tier patch` (expected about 18 changed lines).

**Documentation updates:** the edits above are the whole change. No changelog entry, because nothing user-visible changes. No area document grows (E3 removes about 20 words, E7 removes about 8).

RESULT: DONE
