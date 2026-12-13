Issue #661 (dashboard links lack the shared focus outline): I set the tier to `patch` and wrote no plan.md. Your message asked for one, but my rules say tiers `docs` and `patch` write no plan.md and the tier's details go in this result instead (`.squad/routing.md`, *Tiers*). Please write this result to `result.md` with `squad-notes.py`.

Tier: `patch`. The fix adds three selectors to an existing CSS rule, one test and one documentation bullet, about 22 changed lines outside `specs/`, which is within `PATCH_MAX_LINES` = 30. No production logic, control flow, dependency, permission or schema changes. It is not `patch/security`: app.css is not a security area in `.squad/project.md`, and the change touches no CI or build file.
Security areas touched: none.

## Root cause and verified facts
1. **Confirmed: the three elements are focusable links.** They are all `<a href>` in `src/DockerUpdateGuard/Components/Pages/Dashboard.razor`:
   - footer links at lines 65, 146, 181 and 216;
   - rows at lines 131, 172 and 206;
   - inventory cells at lines 229–248.
2. **Confirmed: their only focus styles are an underline or a background.** In `src/DockerUpdateGuard/wwwroot/app.css`:
   - `.dug-dashboard__row:hover, .dug-dashboard__row:focus-visible { background }` at lines 1608–1611;
   - the footer link `text-decoration: underline` at lines 1648–1651;
   - `.dug-inventory__cell:hover, .dug-inventory__cell:focus-visible { background }` at lines 1734–1737.
3. **Confirmed: MudBlazor removes the browser's own focus ring.** MudBlazor 9.15.0 (`Directory.Packages.props:19`) ships `a:focus-visible{outline:none}` in `/root/.nuget/packages/mudblazor/9.15.0/staticwebassets/MudBlazor.min.css`. That file loads before app.css (`Components/App.razor:10-11`). The selector has specificity (0,1,1); the planned selectors have (0,2,0), so they win.
4. **Confirmed: the shared outline is one grouped rule.** It is app.css lines 348–354 (`.app-nav__link`, `.app-brand`, `.dug-pager__select`, `.mud-button-root` with `:focus-visible`), setting `outline: 2px solid var(--dug-primary); outline-offset: 2px`. No other rule in app.css sets `outline`.
5. **Confirmed: nothing clips an outline drawn outside these elements.** The only `overflow: hidden` rules are `.dug-severity__bar`, `.dug-visually-hidden` and `.dug-meter`. `.dug-panel`, `.dug-dashboard__column` and `.dug-inventory` have none. `.dug-dashboard` uses `container-type: inline-size`, which does not clip painting.
6. **Confirmed: `StylesheetReader.GetDeclarations` (Helper/StylesheetReader.cs) handles grouped rules.** It merges every top-level rule whose selector list contains the selector. So the outline from the grouped rule and the existing background or underline both show up for the same selector.
7. **Confirmed: no existing test breaks.** `AppStylesheetTests.cs:917-918` and `AppStylesheetVulnerabilitiesTests.cs:126` read the grouped rule per selector. `AppStylesheetDashboardRulesUseOnlyTokenColors` stays green because the rule uses only tokens.
8. **No image build check is needed.** Only the content of an existing static asset changes; no asset is added and no manifest or Dockerfile changes.

## Acceptance criteria
- **AC1:** For each of `.dug-dashboard__row:focus-visible`, `.dug-dashboard__footer-link:focus-visible` and `.dug-inventory__cell:focus-visible`, the top-level declarations of app.css (`StylesheetReader.GetDeclarations`) give:
  - `outline` = `2px solid var(--dug-primary)`;
  - `outline-offset` = `2px`.
- **AC2:** The existing focus styles stay as they are. Rows and inventory cells keep `background: var(--dug-surface-subtle)` and footer links keep `text-decoration: underline` on `:focus-visible`.
- **AC3:** `docs/areas/web-ui.md` states which elements draw the 2 px primary focus outline, the three dashboard elements included.

## Exact edits, each with its test or check
1. **Test, written first by `squad-tester` on the unfixed head.** The orchestrator confirms it fails before edit 2; today `GetValueOrDefault("outline")` returns null.
   - File: `src/Tests/DockerUpdateGuard.Tests/AppStylesheetDashboardTests.cs`, a new method at the end of `#region Methods`.
   - Method: `AppStylesheetDashboardFocusableElementsHaveSharedFocusOutline(string selector)`, with `[TestMethod]` and `[TestCategory("AC1")]`.
   - One `[DataRow]` per selector: `".dug-dashboard__row:focus-visible"`, `".dug-dashboard__footer-link:focus-visible"`, `".dug-inventory__cell:focus-visible"`.
   - Body: `StylesheetReader.GetDeclarations(StylesheetReader.ReadHostFile(StylesheetPath), selector)`, then two `Assert.AreEqual` calls for `outline` and `outline-offset` with the AC1 values. Each assert message names the selector.
   - The XML docs include a `<param name="selector">`. About 17 lines; this new method adds no lines to an existing method.
   - Covers AC1.
2. **CSS, by the orchestrator.** In `src/DockerUpdateGuard/wwwroot/app.css` lines 348–351, insert three lines after `.dug-pager__select:focus-visible,`:
   ```
   .dug-dashboard__row:focus-visible,
   .dug-dashboard__footer-link:focus-visible,
   .dug-inventory__cell:focus-visible,
   ```
   - The declarations and every other rule stay unchanged, lines 1608–1611, 1648–1651 and 1734–1737 included (AC2).
   - Keep CRLF line endings.
   - Check: the edit-1 test passes. For AC2, the Reviewer confirms from the diff that those three rules are untouched.
3. **Docs, by the orchestrator.** In `docs/areas/web-ui.md`, insert a new bullet after line 67 (the bullet ending "…announced as `Rescan vulnerabilities`."), before the blank line and `### Pages and routes`. Keep CRLF and wrap near 120 characters:
   `- On keyboard focus the header links, buttons, the pager's page size select and the dashboard's rows, panel footer`
   `  links and inventory cells draw a 2 px outline in the primary color, 2 px off the element; the dashboard elements also keep their background or underline.`
   - The area documents and `docs/ARCHITECTURE.md` describe this outline nowhere else; `list-pages.md:141` only refers to it as "the shared focus outline".
   - Adds about 45 words, well below `AREA_MAX_WORDS`.
   - Check: the Reviewer reads it against edit 2 (AC3).

No changelog file exists; release notes come from the PR label (`bug`).

**Gates of a patch** (production code row): *Format check*, *Analyzer gate*, *Test with coverage*, *Coverage gate*. No decision record is needed: this extends the existing shared outline of #637. Architecture check: no guarantee in `.squad/project.md` is touched.

**Options considered:**
- **Chosen: add the selectors to the one shared rule.** The outline stays defined in one place, as the issue asks.
- **Rejected: separate per-element `outline` declarations.** They would copy the rule three times.
- **Rejected: a negative (`-2px`) offset that keeps the outline inside full-width rows.** It departs from the shared 2 px offset. Since nothing clips (fact 5), the outward outline is fully visible.

## Related defect, not fixed here
MudBlazor's global `a:focus-visible{outline:none}` (fact 3) also removes the focus ring from every other link without its own `:focus-visible` rule: table, breadcrumb and detail-panel links, and the `Back to …` links. These show at most MudBlazor's underline (`.mud-link.mud-link-underline-hover:focus-visible`). Which of them actually show that underline is unverified. Proposed follow-up issue for the orchestrator to create:
- Title: `[UI] Links outside the dashboard show no focus outline`
- Body: "MudBlazor 9.15.0 sets `a:focus-visible{outline:none}`, so links with no project `:focus-visible` rule (table, breadcrumb and detail-panel links, `Back to …`) lose the browser's focus ring and show at most an underline. Expected: every focusable link uses the shared 2 px primary `:focus-visible` outline of app.css, pinned by stylesheet tests. Related: #637, #661."

RESULT: DONE
