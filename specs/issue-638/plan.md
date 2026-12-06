# Plan: Table links render in the MudBlazor primary color instead of --dug-link

Source: Issue #638
Tier: standard — the rendered color of 19 links and the fallback condition of the own-image text change for users; no security control is involved.
Security areas touched: none

## Problem / root cause

Every `MudLink` renders a color class `mud-{color}-text`; without a `Color` attribute it is `mud-primary-text`
(fact 1). MudBlazor's stylesheet declares `.mud-primary-text{color:var(--mud-palette-primary) !important}` (fact 2),
which beats `.table-link { color: var(--dug-link) }` (`app.css:403`) and `.table-secondary { color:
var(--dug-text-muted) }` (`app.css:413`). So the 19 `MudLink`s that carry one of these classes (fact 4) render the
theme primary: in the light theme `#2563EB` instead of `--dug-link` `#1D4ED8`; the own-image line
(`RuntimeContainerCell.razor:12`, `Class="table-secondary"`) renders primary instead of muted in **both** themes
(dark: `#7AA7FF` instead of `#9BA5B3`), a wider effect than the issue states.

The issue's preferred fix, `Color="Color.Inherit"`, does not work: it renders `mud-inherit-text`, which MudBlazor
declares as `color:inherit !important` (facts 1, 2), so the link would take the cell's text color. `Color.Default`
renders `mud-default-text`, for which no rule exists (fact 3): the project class decides.

Related defect (in the issue): `RuntimeContainerCell.razor:12` falls back to `linked image` only for `null`, so an
empty or white-space name renders `Own image · ` plus nothing. The same name, from the same mapping, is rendered
without any fallback by the *Observed own image* entry of the Runtime Container detail
(`RuntimeContainerDetail.razor:77`): a blank name gives a link with no text.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | `MudLink` (9.14.0) renders `mud-primary-text` without `Color`, `mud-inherit-text` with `Color.Inherit`, `mud-default-text` with `Color.Default` | bUnit probe in a scratch worktree (`BlazorTestContextFactory`, `MudLink` with `Class="table-link"`): `class="mud-typography mud-link mud-primary-text mud-link-underline-hover table-link"`, `… mud-inherit-text …`, `… mud-default-text …` | confirmed |
| 2 | `.mud-primary-text{color:var(--mud-palette-primary) !important;…}` and `.mud-inherit-text{color:inherit !important}` | `~/.nuget/packages/mudblazor/9.14.0/staticwebassets/MudBlazor.min.css` | confirmed |
| 3 | No rule styles `mud-default-text`, neither MudBlazor's stylesheet nor the theme provider nor `app.css` | `grep -c mud-default-text MudBlazor.min.css` → 0; `strings -el MudBlazor.dll` has no `default-text` rule text; `app.css` has no `mud-` link rule | confirmed |
| 4 | 24 `MudLink`s in `Components`, none sets `Color`; 19 carry `Class` (`table-link`, or `table-secondary` at `RuntimeContainerCell.razor:12`); the 5 without class are the `Back to …` links (`DockerInstanceDetail.razor:62`, `RuntimeContainerDetail.razor:318`, `ObservedImageDetail.razor:26`, `MyImageDetail.razor:26`) and `Open own image` (`ObservedImages.razor:17`) | `grep -rn "<MudLink" src --include=*.razor`; no `MudLink` in `.cs` | confirmed |
| 5 | The issue's file lines are right: `RuntimeContainerCell.razor:1,12`, `MyImages.razor:40`, `ObservedImages.razor:103`, `DockerInstances.razor:52`, `SharedBaseImages.razor:65` | read | confirmed |
| 6 | Light theme primary `#2563EB` (`MainLayout.razor.cs:127`), dark `#7AA7FF` (`:148`); `--dug-link` `#1D4ED8` / `#7AA7FF`, `--dug-text-muted` `#5B6471` / `#9BA5B3` (`app.css:25,30,80,85`) | read | confirmed |
| 7 | "In the dark theme both values happen to be #7AA7FF" holds for `table-link` only; the `table-secondary` link differs in both themes | facts 2, 6 | confirmed |
| 8 | `Color.Inherit` (the issue's preferred fix) lets the class decide | facts 1, 2 | refuted |
| 9 | `AppStylesheetTests.AppStylesheetLinksAndSparklinesUseTokenColors` (`:654`) checks only the `.table-link` declarations | read | confirmed |
| 10 | `LinkedObservedImageName` is `linkedObservedImage?.Name` (`ApplicationViewService.cs:1390,1904`); registration rejects a blank name (`ObservedImageRegistrationRules.cs:78`), so a blank name comes only from stored data | read | confirmed |
| 11 | No existing test asserts a `mud-*-text` class or the exact class list of a link | `grep -rn "mud-primary-text\|mud-inherit-text" src/Tests` → none | confirmed |

## Acceptance criteria

- AC1: Every `MudLink` with `table-link` renders the class `mud-default-text` and neither `mud-primary-text` nor
  `mud-inherit-text`, so `.table-link` decides its color (`--dug-link`) in both themes — checked on the links the
  issue names: the container link of the runtime container cell and the name links of My Images, Observed Images,
  Docker Instances and the container links of Shared Base Images.
- AC2: The own-image link of the runtime container cell (`table-secondary`) renders `mud-default-text` and neither
  `mud-primary-text` nor `mud-inherit-text`, so it is muted (`--dug-text-muted`).
- AC3: Every `MudLink` start tag in a `.razor` file under the host project's `Components` folder that has a `Class`
  attribute (name matched case-insensitively) also has `Color="Color.Default"` (or `Color="@Color.Default"`); the guard checks at least the two tags of
  `RuntimeContainerCell.razor`, so it cannot pass on an empty set.
- AC4: The own-image link of the runtime container cell reads `Own image · linked image`, and the *Observed own
  image* link of the Runtime Container detail reads `linked image`, when `LinkedObservedImageName` is `null`, empty or
  white space only (decided by `string.IsNullOrWhiteSpace` in `OwnImageNameFormatter.Format`); otherwise they read
  `Own image · {name}` and `{name}`.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `RuntimeContainerCellLinksUseDefaultLinkColor` (container link), `MyImagesNameLinkUsesDefaultLinkColor`, `ObservedImagesNameLinkUsesDefaultLinkColor`, `DockerInstancesNameLinkUsesDefaultLinkColor`, `SharedBaseImagesContainerLinkUsesDefaultLinkColor` | `RuntimeContainerCellTests.cs`, `MyImagesRenderTests.cs`, `ObservedImagesRenderTests.cs`, `DockerInstancesRenderTests.cs`, `SharedBaseImagesRenderTests.cs` |
| AC2 | `RuntimeContainerCellLinksUseDefaultLinkColor` (own-image link, same test, both links asserted) | `RuntimeContainerCellTests.cs` |
| AC3 | `AppStylesheetClassedMudLinksSetDefaultColor` | `AppStylesheetLinkColorTests.cs` |
| AC4 | `RuntimeContainerCellOwnImageWithBlankNameShowsLinkedImage` (`[DataRow("")]`, `[DataRow("   ")]`; the existing null and named cell tests stay unchanged); `RuntimeContainerDetailOwnImageWithBlankNameShowsLinkedImage` (`[DataRow(null)]`, `[DataRow("")]`, `[DataRow("   ")]`: link text `linked image`) | `RuntimeContainerCellTests.cs`, `RuntimeContainerDetailRenderTests.cs` |

All AC1/AC2/AC4 tests and the AC3 guard fail on the current code (primary class present; 19 classed tags without
`Color`; blank name renders `Own image · `, and an empty link on the detail page). The AC1/AC2 class assertion (contains `mud-default-text`, contains
neither `mud-primary-text` nor `mud-inherit-text`, on the element's class list) is used in five test files: it lives
once in a new test helper `Helper/LinkColorAssert.cs` (Tester).

The AC3 guard reads each file with `StylesheetReader.ReadHostFile` (normalizes `\r\n`; its normalizer is already
tested), enumerates `Components/**/*.razor` under `HostProjectDirectory.GetPath()`, takes each start tag with a
regex `<MudLink\b[^>]*>` (timeout set, as the existing tests do), and reports every tag with a class attribute
(`(?i)\bclass\s*=`) but without the color attribute (matched exactly: `Color="Color.Default"` or
`Color="@Color.Default"`), by file. A tag cut short at a `>` inside an attribute value loses its later attributes and fails
the guard — fail closed.

## Approach

1. Add `Color="Color.Default"` to each of the 19 classed `MudLink`s (fact 4): `DockerInstanceDetail.razor:10,50`,
   `RuntimeContainerDetail.razor:12,19,27,77`, `MyImages.razor:40`, `SharedBaseImages.razor:65`,
   `ObservedImageDetail.razor:14`, `MyImageDetail.razor:14`, `ObservedImages.razor:103`, `DockerInstances.razor:52`,
   `Vulnerabilities.razor:92,130`, `ImageDetailView.razor:11,120`, `RuntimeContainerCell.razor:1,12`,
   `VulnerabilityFindingsTable.razor:43`. The attribute stands directly after `Href` (after `rel` where present).
   The five classless links stay primary (*Out of scope*).
2. New shared helper `UI/OwnImageNameFormatter.cs` (beside `ListPageMetaFormatter`, internal static, `Methods`
   region): `Format` returns `"linked image"` when `string.IsNullOrWhiteSpace(name)`, the name otherwise. Both
   renderings of the name use it: `RuntimeContainerCell.razor:12` renders
   `@($"Own image · {OwnImageNameFormatter.Format(Container.LinkedObservedImageName)}")`,
   `RuntimeContainerDetail.razor:77` renders `@OwnImageNameFormatter.Format(_detail.LinkedObservedImageName)` as the
   link text. `RuntimeContainerCell.razor.cs` is unchanged.
3. No CSS change; `app.css` keeps `.table-link` and `.table-secondary` as they are.

New user-visible output only on the detail page: the link text `linked image` in place of an empty link, no layout
change; the cell's `Own image · linked image` exists already.

Early draft PR: no

## Options considered

1. **`Color="Color.Default"` on every classed `MudLink`, kept by a markup guard (chosen)** — the project class alone
   decides; no `!important` in `app.css`.
2. **`Color="Color.Inherit"` (the issue's preference)** — refuted by facts 1–2: `mud-inherit-text` is
   `color: inherit !important` and also beats the class.
3. **`.mud-link.table-link` / `.mud-link.table-secondary` rules with `!important` (the issue's alternative)** — fights
   MudBlazor's `!important`, its outcome hinges on specificity and load order against a stylesheet the project does not
   control, and every new color class needs another such rule.
4. **Theme primary set to `#1D4ED8`** — recolors buttons and every primary element and leaves the own-image line blue.

Recorded in `docs/decisions/0093-links-styled-by-a-project-class-set-mudblazors-default-color.md`.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | the 12 `.razor` files of Approach 1 | `Color="Color.Default"` on classed `MudLink`s |
| DockerUpdateGuard | `UI/OwnImageNameFormatter.cs` (new) | blank-name fallback |
| DockerUpdateGuard | `RuntimeContainerCell.razor:12`, `RuntimeContainerDetail.razor:77` | link text through the formatter |
| DockerUpdateGuard.Tests | test files of *Test files* | new tests, new helper |

## Signatures (for the Dev's skeleton)

- `internal static class OwnImageNameFormatter` in `src/DockerUpdateGuard/UI/OwnImageNameFormatter.cs`, namespace
  `DockerUpdateGuard.UI`, with `public static string Format(string? name)`.

The skeleton holds nothing real: the two razor call sites switch to the formatter in step 6.

## Test files

- `src/Tests/DockerUpdateGuard.Tests/RuntimeContainerCellTests.cs` (AC1, AC2, AC4)
- `src/Tests/DockerUpdateGuard.Tests/MyImagesRenderTests.cs` (AC1)
- `src/Tests/DockerUpdateGuard.Tests/ObservedImagesRenderTests.cs` (AC1)
- `src/Tests/DockerUpdateGuard.Tests/DockerInstancesRenderTests.cs` (AC1)
- `src/Tests/DockerUpdateGuard.Tests/SharedBaseImagesRenderTests.cs` (AC1)
- `src/Tests/DockerUpdateGuard.Tests/RuntimeContainerDetailRenderTests.cs` (AC4)
- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetLinkColorTests.cs` (new, class `AppStylesheetLinkColorTests`, AC3)
- `src/Tests/DockerUpdateGuard.Tests/Helper/LinkColorAssert.cs` (new internal static helper)

Existing test code that calls a changed signature: none. Existing tests selecting `a.table-link` /
`a.table-secondary` (fact 11) keep passing: the classes stay.

Files of the change no unit test can cover: none.

## Areas

- `docs/areas/web-ui.md` (4823 words, +60 words): *Shared display* gains the link colors; *Related decisions* gains
  0093. Stays under `AREA_MAX_WORDS`.
- `docs/areas/detail-pages.md` (2326 words, +16 words): the own-image fallback text of the container cell and of the
  *Observed own image* entry.

## Documentation updates

All by the Dev, once the code is green:

- `docs/areas/web-ui.md`, *Shared display*: a bullet stating that links to a list or detail page — in tables,
  breadcrumbs and detail panels — are semibold in the theme's link color, the `Own image · …` line under a container
  is a link in the muted text color, and the `Back to …` and `Open own image` links take the theme's primary color.
  *Related decisions*: a line for 0093.
- `docs/areas/detail-pages.md:140`: `Own image · {name}` gains "(`Own image · linked image` when the image has no
  name)"; `:46` *Observed own image*: "a link to the own image, named `linked image` when the image has no name, else
  `No linked own image`".
- `docs/ARCHITECTURE.md`, *MudBlazor theme* bullet (`:414`): one sentence that a `MudLink` with a project class sets
  MudBlazor's `Default` color so the class decides its color, linking decision 0093.
- No `README.md`, changelog or `.squad/` change (sweep: no enumeration of links or colors in `README.md`, `INSTALL.md`
  or `list-pages.md`, which says only "semibold links").

## Architecture check

No guarantee of `.squad/project.md` or `docs/ARCHITECTURE.md` changes; the token layer on MudBlazor gets one
documented rule (above). Contrast stays at least 4.5:1: `--dug-link` and `--dug-text-muted` are tokens already held to
it (*Light and dark mode*).

## Security considerations

- [x] No limits.
- [x] No exception reaches a user-visible message: none.

## Decision records

- `docs/decisions/0093-links-styled-by-a-project-class-set-mudblazors-default-color.md` (Proposed)

## Challenge

1. **Major — `RuntimeContainerDetail.razor:77` has the same blank-name defect.** Accepted: AC4 covers the detail
   link (`linked image`), the fallback moves into one shared `OwnImageNameFormatter` used by both renderings,
   `RuntimeContainerDetailRenderTests` gets `RuntimeContainerDetailOwnImageWithBlankNameShowsLinkedImage`, and
   `detail-pages.md:46` is amended; removed from *Out of scope*.
2. **Minor — the AC3 guard must match the class attribute case-insensitively.** Accepted: AC3 and the guard match
   `(?i)\bclass\s*=`; the color attribute stays an exact match, so a differently cased one fails the guard (fail
   closed).

## Out of scope / follow-ups

- The five classless links stay MudBlazor primary; no document asks otherwise.
- A MudBlazor update adding a `mud-default-text` rule would not be caught by the tests (decision 0093,
  *Consequences*).