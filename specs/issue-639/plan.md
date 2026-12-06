# Plan: Field labels read 13 px and muted secondary text stays inline in two rows

Source: Issue #639
Tier: standard — stylesheet changes that alter what the Vulnerabilities, Observed Images and Base Images pages show (label size, row alignment, placement), no security control.
Security areas touched: none

## Problem / root cause

- **Raised labels.** `app.css:873-876` sets the resting label to 13 px / 500 at specificity (0,3,0). The raised-label
  rules `app.css:878-885` reset `font-size` to 16 px, and MudBlazor 9.14.0 draws a raised label with
  `transform: translate(0, 1.5px) scale(0.75)`, so it shows at 12 px.
- **Vulnerabilities filters.** The page rule `app.css:910-913` (0,4,0) repeats the resting rule and outranks the
  `.mud-shrink ~ …` reset (0,3,1), but not the `:focus-within` and `:has(:-webkit-autofill)` resets (0,4,1): the
  always-raised *Filter* and *Severity* labels show at 9.75 px unless focused (12 px then).
- **(optional).** `ObservedImages.razor:45` puts `<span class="table-secondary">` inside the label; `.table-secondary`
  is `display: block; margin-top: 0.15rem` (`app.css:413-418`), so the Description label takes two lines (38.4 px
  instead of 18 px). The button's `margin-top: 24px` (`app.css:1878-1880`) equals one label line (18 px line height +
  6 px margin, `app.css:1858-1864`), so the Description input and the button no longer line up with the other fields.
- **Instance name.** `SharedBaseImages.razor:64-67` puts the span after the `MudLink` in a line `div`; the block
  span renders below the link, while `docs/areas/list-pages.md:55` says *beside*.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Resting, raised and page-level label rules as described above; the issue's line numbers are stale (now 873, 878, 910, 413, 1878) | `src/DockerUpdateGuard/wwwroot/app.css` read at origin/main 6f95882 | confirmed |
| 2 | MudBlazor 9.14.0 scales every raised `.mud-input-label-inputcontrol` by 0.75 (text, filled, outlined variants) | `~/.nuget/packages/mudblazor/9.14.0/staticwebassets/MudBlazor.min.css`, rules for `.mud-shrink~label…` | confirmed |
| 3 | The Vulnerabilities labels compute to 13 px (visible 9.75 px), a plain raised label to 16 px; with `calc(13px / 0.75)` it computes to 17.333 px, weight 500 stays | Lead's probe: MudBlazor.min.css + app.css + label markup in headless Chrome 1×/4× (scratchpad `probe639`) | confirmed |
| 4 | At 17.333 px the `y` of `Severity` is not clipped by the label's `overflow: hidden` / `line-height: 1.15rem` | probe screenshot at 4× with Inter loaded; AC6 re-checks it on the app | confirmed |
| 5 | Only the two Vulnerabilities filters use MudBlazor floating labels (`Label=` on an input); the registration form uses plain labels | grep of `Components/**/*.razor`; `ObservedImagesRenderTests.cs:329` | confirmed |
| 6 | The *Severity* select always has a value (`All`) | `Vulnerabilities.razor.cs:61` | confirmed |
| 7 | Inline `(optional)`: Description label 18 px like the others; inline instance name: span top 1 px from the link's, starting right of it | same probe | confirmed |
| 8 | `.base-images-table__lines` holds no other `.table-secondary`; `.register-image-form__label` holds only `(optional)` | `SharedBaseImages.razor:45-68`, `ObservedImages.razor:25-60` | confirmed |
| 9 | Tests: `AppStylesheetFieldsAreAtLeastControlHeight` pins 16 px on `_shrunkLabelSelectors` (`AppStylesheetSharedComponentsTests.cs:87-91,673`); nothing checks page-level label rules; `ObservedImagesRenderTests.cs:327` and `SharedBaseImagesRenderTests.cs:156-163` check only the span texts | read | confirmed |

## Acceptance criteria

- AC1: No rule of `app.css` other than the shared resting-label rule and the three shared raised-label rules sets
  `font-size` on a field label (a selector whose last compound contains `.mud-input-label`); the Vulnerabilities
  rule `app.css:910-913` is gone.
- AC2: The three shared raised-label rules (shrunk, focused, autofilled) set `font-size: calc(13px / 0.75)`; the resting rule keeps 13 px and
  weight 500.
- AC3: `.register-image-form__label .table-secondary` is `display: inline` with `margin-top: 0`, so `(optional)` stays
  on the Description label's line.
- AC4: `.base-images-table__lines .table-secondary` is `display: inline` with `margin-left: 0.35rem`, so the instance
  name stands beside the container link.
- AC5: `docs/areas/web-ui.md` and `docs/areas/list-pages.md` state the result (*Documentation updates*).
- AC6: On the running app at 1280 px: the *Filter* and *Severity* labels read 13 px (computed font size × the
  transform's scale) resting, focused and filled, descenders unclipped; the Name, Image reference and Description
  inputs and the button share one top edge (±0.5 px); on Base Images each instance name starts right of its link on
  the same line. Screenshots of the three.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `AppStylesheetOnlySharedLabelRulesSetLabelFontSize` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` |
| AC2 | `AppStylesheetRaisedLabelsCompensateMudBlazorScale` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` |
| AC3 | `AppStylesheetListPagesOptionalHintStaysOnLabelLine` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetListPagesTests.cs` |
| AC4 | `AppStylesheetListPagesInstanceNameStandsBesideLink` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetListPagesTests.cs` |
| AC5 | check: Reviewer reads both area documents against the built CSS in step 8 | — |
| AC6 | manual: Reviewer, in its step-8 round, on the stamped head (below) | — |

AC1 reads every rule in every media context (`GetEntries`), so a later page-level override fails it whatever its
specificity. AC2 compares the exact declaration value (`calc(13px / 0.75)`, whitespace collapsed).

**AC6 build and procedure.** A local run of the branch head: a PostgreSQL container (`docker run postgres`, the
connection string as `README.md` documents), `dotnet run --project src/DockerUpdateGuard`, at least one observed
image, one base image with a linked container and one active finding seeded through `psql` after the migrations
ran; headless Chrome at 1280 × 900 reads the computed values above and saves the screenshots in the scratchpad,
their paths in the report. If the daemon cannot start, the Reviewer reports that as a blocker for the Lead (no
substitute render).

## Approach

1. `app.css`: in the two raised-label rules (`878-881`, `883-885`) replace `font-size: 16px` by
   `font-size: calc(13px / 0.75)`; delete the Vulnerabilities label rule (`910-913`).
2. `app.css`: add after `.register-image-form__label` (`1858-1864`)
   `.register-image-form__label .table-secondary { display: inline; margin-top: 0; }`.
3. `app.css`: add after `.base-images-table .base-images-table__lines` (`1799-1805`)
   `.base-images-table__lines .table-secondary { display: inline; margin-left: 0.35rem; }`.
4. No Razor change. `app.css` is a static web asset: the Dev runs the *Image build check* (`.squad/stack.md`) before
   the review.
5. Tester: remove the 16 px clause (line 673) from `AppStylesheetFieldsAreAtLeastControlHeight`, whose size checks
   move to AC2's test; keep its other checks and categories.

No new user-visible text.

Early draft PR: no — AC6 runs on a local build of the branch head, no CI artifact needed

## Options considered

- Raised labels (Lead decision, [0094](../../docs/decisions/0094-raised-field-labels-are-sized-against-mudblazors-scale-to-read-13-px.md)):
  `calc(13px / 0.75)` chosen; `scale(1)` override lost (copies MudBlazor's per-variant translates); documenting the
  scaled 12 px lost (keeps labels below #452's 13 px); plain labels above the fields lost (markup and accessible-name
  change of a select for a sizing defect). The issue's literal `17.33px` lost to `calc(…)`, which keeps the factor
  visible and exact.
- Instance name: *beside* kept, CSS fixed. Changing `list-pages.md:55` to *below* lost: the line `div` exists to pair
  link and instance, #458 S5 (as the issue quotes it) and the area document put them on one line, and *below* would
  double each line's height in a list of containers (the flat-refresh mockup shows no instance name at all).
- Inline via `display: inline` on the spans (the issue's fix) vs. a flex row on the line `div`: the line `div` has no
  class, and a flex row would need markup changes; the span rule needs none.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `wwwroot/app.css` | steps 1–3 |
| DockerUpdateGuard.Tests | `AppStylesheetSharedComponentsTests.cs`, `AppStylesheetListPagesTests.cs` | new tests, one clause removed |

## Signatures (for the Dev's skeleton)

None: the change adds no API, only stylesheet rules; no skeleton.

## Test files

- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs` (AC1, AC2; the clause of step 5)
- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetListPagesTests.cs` (AC3, AC4)

Existing test code that calls a changed signature: none. `AppStylesheetFieldsAreAtLeastControlHeight` is adapted by
the Tester (step 5); `AppStylesheetVulnerabilitiesFiltersTakeFullWidthBelow960Pixels` reads only widths and stays.

Files no unit test can cover: none (CSS is not in the coverage measure).

## Areas

- `docs/areas/web-ui.md` (+20 words): *Shared display*, the field-label size.
- `docs/areas/list-pages.md` (+8 words): the registration form keeps `(optional)` on the label's line.

## Documentation updates

Dev, after the tests are green:

- `docs/areas/web-ui.md`, *Shared display*, after the 44 px bullet's first sentence: field labels read 13 px at
  weight 500, resting and raised above a focused or filled field; link 0094 under *Related decisions*.
- `docs/areas/list-pages.md:37-38`: `Description` with a muted `(optional)` on the label's line. Line 55 (*beside*)
  and line 109-110 (labels above the filters) already hold and stay.
- `docs/ARCHITECTURE.md`: no statement on label sizes or secondary text (sweep of `app.css`, `label`, `13 px`); none.
- No changelog file; the PR carries the `bug` release-notes label.

## Architecture check

No guarantee of `.squad/project.md` or `docs/ARCHITECTURE.md` is touched: stylesheet only, no route, data or
integration change.

## Security considerations

- [x] No limits.
- [x] No exception reaches the user: none.

## Decision records

- `docs/decisions/0094-raised-field-labels-are-sized-against-mudblazors-scale-to-read-13-px.md` (Proposed)

## Out of scope / follow-ups

- `(optional)` inherits the label's weight 500; the flat-refresh mockup draws it at 400. Not raised by the issue and
  not stated in an area document; no change.

## Challenge notes

Devil's Advocate, mode `plan`, issue #639: I checked `specs/issue-639/plan.md` and `docs/decisions/0094-raised-field-labels-are-sized-against-mudblazors-scale-to-read-13-px.md` against the code at 96a7ebf and against MudBlazor 9.14.0's stylesheet. The plan holds up. I found two minor objections and no major ones.

**What I confirmed**
- **Line numbers and specificity in `src/DockerUpdateGuard/wwwroot/app.css`:**
  - The resting label rule is at 873 (0,3,0).
  - The raised-label rules are at 878–885: (0,3,1) for shrunk, (0,4,1) for focused and autofilled.
  - The Vulnerabilities rule is at 910 (0,4,0).
  - `.table-secondary` is at 413 and is `display: block`.
  - `.base-images-table__lines` is at 1799. `.register-image-form__label` is at 1858. The button's `margin-top: 24px` is at 1878.
  - So the root cause is right: 9.75 px for the two filter labels, 12 px for other raised labels.
- **MudBlazor:** it scales every raised `.mud-input-label-inputcontrol` by 0.75, and the label's `line-height: 1.15rem` is fixed. A 17.333 px font therefore keeps the same line box as before.
- **Which fields use floating labels:** only `Vulnerabilities.razor:46` and `:55` set `Label=`, both in the default Text variant. The registration form uses plain `<label>`s (`ObservedImages.razor:25-60`). `.base-images-table__lines` and `.register-image-form__label` hold no other `.table-secondary`.
- **Instance name spacing:** Blazor drops the whitespace-only text node between `</MudLink>` and the `<span>` (`SharedBaseImages.razor:64-67`). So `margin-left: 0.35rem` is the only gap, and it is needed.
- **Need, scope and alternatives:** a CSS-only fix with no Razor change fits the issue. Neither the scope nor the tier needs to change.

**Objections**

1. `minor` — **Decision record 0094 claims too much for outlined fields.**
   - The record says "every field label reads 13 px … resting and raised". That is not true for an outlined floating label.
   - MudBlazor sizes the outlined border's gap from a hidden `legend` at a fixed `font-size: .75rem` (12 px) with inherited weight. Rule: `.mud-input.mud-input-outlined>.mud-input-outlined-border legend{…font-size:.75rem…}` in `~/.nuget/packages/mudblazor/9.14.0/staticwebassets/MudBlazor.min.css`.
   - A 13 px, weight-500 label would therefore be wider than the gap, and the border line would cross its last characters.
   - No field shows this today, because both floating labels are the Text variant.
   - Instruction for the Lead: add to *Consequences* of 0094 that an outlined field with a floating label would also need the legend sized to 13 px at weight 500, or keep the plain label above the field.

2. `minor` — **Step 5 leaves a stale test summary.**
   - Step 5 removes only the 16 px clause from `AppStylesheetFieldsAreAtLeastControlHeight` (`src/Tests/DockerUpdateGuard.Tests/AppStylesheetSharedComponentsTests.cs:673`).
   - Its XML summary (line 657) still says "the shrunk floating label (shrunk, focused, autofilled) is 16 px".
   - Instruction for the Tester: remove that part of the summary in the same edit. Use `_shrunkLabelSelectors` (lines 87–91) in the new AC2 test so that all three raised selectors are checked for `calc(13px / 0.75)`.
