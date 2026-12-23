**Tier: `patch`.** The fix is one CSS declaration scoped by a new selector, plus tests and one documentation sentence. It changes no logic, markup or dependency. A scratch copy came to 21 changed lines (limit 30), and `scope-check.py --tier patch` passed.
**Security areas touched:** none. **Decision record:** none (a layout fix below the threshold). **plan.md:** none, as the tier says.

## Root cause and verified facts

- `.dug-chip` in `src/DockerUpdateGuard/wwwroot/app.css` (line 523) sets `white-space: nowrap`. The sentence is rendered as a `StatusChip` in two places:
  - `Components/Common/ImageDetailView.razor:143`, used by My Image and Observed Image detail
  - `Components/Pages/RuntimeContainerDetail.razor:233`
- By reading: in both places the chip is a direct child of `.dug-panel__body` (`SectionPanel.razor`). No other `StatusChip` is. The others stand in a header title row, a `dd`, a table cell or a dashboard row, so the new selector reaches only this sentence.
- Browser probe: Chrome with the real `app.css` and MudBlazor 9.16.0 CSS, on hand-written markup of the page container, detail grid and panel. It was not the running application.

| Sentence | Window | Page width now | Page width with fix | Chip with fix |
| --- | --- | --- | --- | --- |
| `1 of 1` | 320 px | 327 px | 320 px | wraps to two lines |
| `12 of 34` | 320 px | 345 px | 320 px | wraps to two lines |
| `1234 of 5678` | 320 px | 375 px | 320 px | wraps to two lines |
| all three | 1280 px | 1280 px | 1280 px | one line |

- The issue's 345 px for `12 of 34` is confirmed. For `1 of 1` I measured 327 px, not 335 px; the defect is the same.
- A short chip (`Recommended`) in the same panel body stays on one line with the fix, because the chip only wraps when it is wider than its panel.
- **Not verified:** whether anything else on the full pages is wider than 320 px. The criteria therefore cover this chip only.

## Acceptance criteria

- **AC1:** On My Image, Observed Image and Runtime Container detail, the chip `Updating may resolve up to {n} of {m} active findings` wraps inside its panel when the panel is narrower than the sentence. It does not widen the page from 320 px.
- **AC2:** Every other status chip stays on one line. The hint keeps its text, info tone and position.

## Edits

**1. Tester, on the unfixed head, before the other edits.** This is the one new test. Add it to `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs`, directly after `AppStylesheetChipClassesUseTheirTokenPair`:

```csharp
    /// <summary>
    /// Verify a chip that stands directly in a panel body wraps, while every other chip stays on one line
    /// </summary>
    [TestMethod]
    [TestCategory("AC1")]
    [TestCategory("AC2")]
    public void AppStylesheetChipWrapsOnlyDirectlyInPanelBody()
    {
        Assert.AreEqual("normal", GetDeclarations(".dug-panel__body > .dug-chip").GetValueOrDefault("white-space"), "A chip directly in a panel body must wrap instead of widening the page");
        Assert.AreEqual("nowrap", GetDeclarations(".dug-chip").GetValueOrDefault("white-space"), "Every other chip must stay on one line");
    }
```

Expected failure on the unfixed head: the first assertion, because the selector has no rule yet.

**2. Orchestrator: `src/DockerUpdateGuard/wwwroot/app.css`.** Insert after the `.dug-chip--low` block and before `.dug-status`. The selector is new in the file, so it causes no `css:S4666`.

```css
.dug-panel__body > .dug-chip {
    white-space: normal;
}

```

Covered by the test in edit 1.

**3. Orchestrator: `src/Tests/DockerUpdateGuard.Tests/RuntimeContainerDetailTests.cs`, line 174.** This ties the page's markup to the CSS selector. Change `component.FindAll(".dug-chip").Single(` to `component.FindAll(".dug-panel__body > .dug-chip").Single(`. Leave the rest of the line as it is.

**4. Orchestrator: `src/Tests/DockerUpdateGuard.Tests/ObservedImageDetailTests.cs`, method `ObservedImageDetailWithFixableFindingsShowsFixableSummaryAndUpdateHint`.** Add this after the last assertion. It covers the `ImageDetailView` that both image pages share.

```csharp
            Assert.HasCount(1, component.FindAll(".dug-panel__body > .dug-chip"), "The hint must stand directly in the panel body, where a chip wraps");
```

Edits 3 and 4 pass on the unfixed head too, because they only pin the existing markup. Only edit 1 has to fail first.

**5. Orchestrator: `docs/areas/detail-pages.md` (+31 words, now 2796 of 5000), section *Layout*.** Add after the line ending `so wide values wrap instead of overflowing the page.`:

```
  The info chip `Updating may resolve up to {n} of {m} active findings` wraps when its panel is narrower than the
  sentence; every other status chip stays on one line.
```

Checked by the Reviewer against the CSS. Nothing else in the documentation becomes untrue: `web-ui.md`, *Shared display*, describes chip tones only, and `ARCHITECTURE.md` says nothing about wrapping.

The C# and CSS files use CRLF; keep it.

## Gates

- **Stylesheet check for `gate-stamp.py`:** `--check "dotnet test src/Tests/DockerUpdateGuard.Tests/DockerUpdateGuard.Tests.csproj -c Release --no-build --filter FullyQualifiedName~AppStylesheetSharedComponentsTests"`
- **Results on the scratch copy with all five edits** (copy since deleted, nothing changed in the repository):
  - *Analyzer gate*: PASS, 0 diagnostics in changed files, so no suppression or extra fix is needed
  - *Format check*: clean
  - The new test and the fixable-findings tests matching the filter: 4 of 4 passed
- I did not run the new test without the fix. Confirming that it fails is still yours, as in step 5.

## Options considered

- **Scoped CSS rule (chosen):** smallest change; keeps the documented info chip and the one-line chips.
- **Show the sentence as plain text** (the issue allows it): changes the documented look on three pages and the tests that pin the info chip, with no gain at 320 px.
- **Remove `nowrap` from `.dug-chip`:** short status chips would wrap in narrow table cells, against the issue.
- **A wrap parameter on `StatusChip`:** a new component API and code in three files, for one sentence.

**For the PR:** the title could be `[UI] Wrap the update hint chip on the detail pages at 320 px`. The PR carries its release-notes label (`docs/CONTRIBUTING.md`).

RESULT: DONE
