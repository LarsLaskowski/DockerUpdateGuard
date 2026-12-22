# Plan: Notice with a reload link when the circuit ends on an unhandled error

Source: Issue #711
Tier: standard — a behavior change (a new notice on every page, one static component and stylesheet rules); it creates, changes or removes no security control.
Security areas touched: none

## Problem / root cause

When a circuit ends on an unhandled error the server sends `JS.Error`; `blazor.web.js` then stops the connection, skips
its reconnect UI and shows only the element `#blazor-error-ui` (facts 1, 2). `Components/App.razor` renders no such
element (fact 3), so nothing appears. The connection notice of #704 stays hidden because the marker of the first
interactive render is still in the document (fact 4).

## Verified facts

`blazor.web.js` is `~/.nuget/packages/microsoft.aspnetcore.app.internal.assets/11.0.1/staticwebassets/_framework/blazor.web.js`.

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | `JS.Error` sets `_renderingFailed`, stops the connection and calls `So()`; `onclose` calls the reconnection handler only when `_renderingFailed` is false | `blazor.web.js`: `n.on("JS.Error",e=>{this._renderingFailed=!0,this.unhandledError(e),So()})` and the `n.onclose` handler | confirmed |
| 2 | `So()` sets the inline style `display: block` on `#blazor-error-ui`, then gives every `.reload` inside it a click handler that calls `location.reload()` and prevents the default action. Blazor's link interception ignores a click whose default is prevented | `blazor.web.js`: `function So()`; `if(e.defaultPrevented)return` in `qe` | confirmed |
| 3 | The application has no `#blazor-error-ui`, no `ErrorBoundary` and no script of its own | grep of `src/DockerUpdateGuard` | confirmed |
| 4 | The handler of `JS.Error` removes nothing from the document, so the marker `.connection-ready` stays after a crash | `blazor.web.js`, the handler of fact 1; end to end in the browser check, cases (a1) and (a2) | confirmed |
| 5 | `So()` also runs when the connection start fails after a successful negotiation because neither WebSocket nor long polling can connect (a dropped connection, say); a failed negotiation does not call it. When a proxy answers the long-polling request with an HTTP error status (502, 504, 403, 404), the start neither fails nor ends, so `So()` does not run | `blazor.web.js`, `catch` of `startConnection`: `if(…"FailedToNegotiateWithServerError"===e.errorType)throw e;So()`; the long-polling `connect()` only sets `_closeError` for a status other than 200 and does not reject; the Reviewer's browser check in round 1 (nothing revealed within 130 s) | confirmed |
| 6 | `reconnect()` uses the same `startConnection`, so a reconnect attempt that fails this way reveals the element too, and nothing hides it again when a later attempt succeeds | `blazor.web.js`: `reconnect()`, `hide()` of the reconnect dialog, the only two writers of the element's `display` (`So()` and `.dismiss`) | confirmed |
| 7 | MudBlazor 9.16.0 already styles the id: `#blazor-error-ui` (error background, `box-shadow`, `display: none`, `left: 0`, `width: 100%`, `z-index: 9999`) and `#blazor-error-ui .reload` (`color: inherit`) | `~/.nuget/packages/mudblazor/9.16.0/staticwebassets/MudBlazor.min.css` | confirmed |
| 8 | `app.css` is loaded after `MudBlazor.min.css`, so its rules win at equal specificity; a class selector would lose against the id | `Components/App.razor` | confirmed |
| 9 | MudBlazor's dialog overlay lies at z-index 1401, its snackbars at 1500, tooltips at 1600; the connection notice lies at 1400 | `MudBlazor.xml` (`ZIndex` defaults), `.mud-overlay-dialog` in `MudBlazor.min.css`, `app.css` | confirmed |
| 10 | `--dug-text` and `--dug-link` on `--dug-surface` have tested contrast in both themes | `AppStylesheetTests` contrast pairs | confirmed |
| 11 | Record 0102 is unreleased: its commit `1fb9bc0` is not in `v1.4.0`, the newest tag | `git ls-remote --tags origin`, `git merge-base --is-ancestor` | confirmed |
| 12 | A request re-executed for `/error` or `/not-found` renders no connection notice, yet its page starts a circuit, whose marker appears only after its first interactive render | `ConnectionNotice.razor.cs` (`IsShown`); `Program.cs` lines 32 and 37; `ConnectionReadyMarker.razor.cs` (`OnAfterRender`); record 0102, *Context* | confirmed |
| 13 | `MainLayout.OnAfterRenderAsync` awaits the drawer's focus call outside its `try`, so a JavaScript error in it is an unhandled server-side error of a lifecycle method; the call goes through `Blazor._internal.domWrapper`, which the browser console can reach | `MainLayout.razor.cs` lines 549–557; `blazor.web.js`: `_internal:{…domWrapper:$e…}`; the resulting crash end to end in browser check (a2) | confirmed |

The issue's claims are facts 1, 3 and 4 and hold. Its sentence that the connection notice "covers only a circuit that never
delivered a render" is record 0102.

## Acceptance criteria

- AC1: Every page holds the circuit error notice outside the interactive routes and without a render mode, and it is not
  displayed until `blazor.web.js` reveals it. On a page that carries the marker of an interactive render, nothing in the
  stylesheet hides the revealed notice.
- AC2: The notice is `<div id="blazor-error-ui" role="alert">` with one paragraph that holds exactly the text `An
  unexpected error has ended the connection to the server. Controls on this page may no longer react until it is
  reloaded.` followed by the link `Reload page` with the class `reload` and `href="."`, without `target`. It has no close
  button and shows nothing of the error itself.
- AC3: A page that holds the connection notice and lacks the marker never shows the circuit error notice, also when
  `blazor.web.js` reveals it (fact 5). A page re-executed for `/error` or `/not-found`, which holds no connection notice
  (fact 12), shows the circuit error notice when `blazor.web.js` reveals it, with or without the marker. The connection
  notice keeps its text, delay and hiding.
- AC4: The notice is a bar fixed at the bottom of the window, centered, at most 640 px wide, with `--dug-text` and
  `--dug-link` on `--dug-surface` and no shadow, fits a 320 px wide viewport without horizontal scrolling, and lies above
  an open dialog's overlay.
- AC5: The change adds no script file, no inline script, no inline event handler and no `style` attribute.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `AppTests.AppRendersCircuitErrorNoticeOutsideInteractiveRoutes`, `AppStylesheetCircuitErrorNoticeTests.AppStylesheetCircuitErrorNoticeHiddenUntilFrameworkRevealsIt` | `AppTests.cs`, `AppStylesheetCircuitErrorNoticeTests.cs` |
| AC2 | `CircuitErrorNoticeTests.CircuitErrorNoticeRendersAlertWithTextAndReloadLink` | `CircuitErrorNoticeTests.cs` |
| AC3 | `AppStylesheetCircuitErrorNoticeTests.AppStylesheetCircuitErrorNoticeInvisibleOnlyBesideUnmarkedConnectionNotice` | `AppStylesheetCircuitErrorNoticeTests.cs` |
| AC4 | `AppStylesheetCircuitErrorNoticeTests.AppStylesheetCircuitErrorNoticeUsesTextLinkAndSurfaceTokens`, `AppStylesheetCircuitErrorNoticeTests.AppStylesheetCircuitErrorNoticeFitsNarrowViewport`, `AppStylesheetCircuitErrorNoticeTests.AppStylesheetCircuitErrorNoticeLiesAboveDialogOverlay` | `AppStylesheetCircuitErrorNoticeTests.cs` |
| AC5 | `CircuitErrorNoticeTests.CircuitErrorNoticeMarkupHasNoInlineHandlerOrStyle`; the existing `AppTests.AppLoadsEveryScriptFromFile` stays green | `CircuitErrorNoticeTests.cs`, `AppTests.cs` |

`…HiddenUntilFrameworkRevealsIt` asserts `display: none` without `!important` (which would beat the inline style of
fact 2) and that no other rule naming `#blazor-error-ui` sets `display`, or sets `visibility` outside
the rule of AC3. The AC3 test asserts the exact selector of *Approach* and that it is the only rule hiding the
revealed notice, so a page without `.connection-notice` is not matched.

Browser check of AC1–AC4, in addition: manual: the Reviewer, in its round, on a local Release run of the stamped head (a
PostgreSQL cluster in `/tmp`, headless Chrome at 320 px and 1280 px, as for #704):

- (a1) client-side: once a page is interactive, remove rendered nodes (not the marker) in the browser console and use a
  control that updates them, so a render batch fails to apply;
- (a2) server-side: on a freshly loaded interactive page below 1360 px, replace `Blazor._internal.domWrapper.focus` in the
  console by a function that throws, then open the drawer with the menu button (fact 13); the server log shows the
  unhandled exception. In both cases the notice appears, the marker is still in the document, no reconnect dialog shows,
  and the link reloads the same address into a working page;
- (b) with every `GET /_blazor` answered 504 and negotiation passing (nginx, as in #704): only the connection notice
  appears, after 10 seconds;
- (b2) an unknown address, whose re-executed not-found page has no connection notice: with WebSocket and long-polling
  connections dropped after a passing negotiation, the circuit error notice appears beside the page's message; in the
  setup of (b) no notice appears (accepted limit, *Approach*);
- (c) a page left alone for 15 seconds shows neither notice;
- (d) the notice at 320 px in both themes, and its link can be clicked while a dialog is open.

## Approach

**Component.** New static component `Components/Layout/CircuitErrorNotice.razor` with code-behind, built like
`ConnectionNotice`: the texts are private constants, the markup is that of AC2, the paragraph with the class
`circuit-error-notice__text`. It has no parameters and no condition: unlike the connection notice it names no cause that
could be wrong on an error page, so it is rendered there too. `App.razor` renders `<CircuitErrorNotice />` directly
before `<ConnectionNotice />`; the latter must stay directly before `<Routes>` (existing test).

The text says "may no longer react" because of fact 6: after a disturbed reconnect the notice can stand on a page that
works again, and reloading is right in both cases.

**Accepted limit** (decided after review round 1). Behind a proxy that answers long polling with an HTTP error status, an
error page shows no notice (fact 5), as before this change. Its message and links work without a circuit, and every page
with a connection notice still reports the problem. Showing one there needs the connection notice on error pages, which
record 0102 rejects, a script (option 4), or a delayed reveal of a text that claims an error nobody detected.

**Stylesheet** (`wwwroot/app.css`, at the connection notice's rules). Selectors use the id because of facts 7 and 8.

- The declarations both notices need move into one rule `.connection-notice, #blazor-error-ui`: `position`,
  `inset-inline`, `bottom`, `margin-inline`, `max-width`, `padding`, `background`, `color`, both `border` declarations,
  `border-radius`, `overflow-wrap`, with today's values. `.connection-notice` keeps `z-index`, `visibility` and
  `animation`.
- `#blazor-error-ui { display: none; width: auto; z-index: 9999; box-shadow: none; }` — `width` and `box-shadow` undo
  fact 7 (kept out of the shared rule: an existing test forbids a width in any rule naming `.connection-notice`), the
  z-index lies above fact 9.
- `body:has(.connection-notice):not(:has(.connection-ready)) #blazor-error-ui { visibility: hidden; }` — AC3; on an error
  page (fact 12) it does not match, so the revealed notice shows. `visibility` works beside the inline
  `display: block`, and a browser without `:has()` drops the rule and still shows the notice.
- `.connection-notice__text, .circuit-error-notice__text { margin: 0; }` and `.connection-notice__link, #blazor-error-ui
  .reload { color: var(--dug-link); text-decoration: underline; }`.

No selector may get a second block of its own (`css:S4666`).

Layout: one bar, the paragraph with the link at its end; no heading, no close button.

Early draft PR: no

## Options considered

1. **The framework's `#blazor-error-ui`, static and styled as the connection notice, held back only while
   the connection notice stands in for it (chosen)** — no script; the framework reveals it and wires the reload link.
2. **The same element without that condition** — lost: on a failed start (fact 5) it would cover the connection notice, which
   names the likely cause and its remedy.
3. **An `ErrorBoundary` around the page body** — lost: it catches only errors of rendering and event handling below it,
   not a failed render batch or errors outside the body; it could be added independently.
4. **A script or JavaScript initializer that watches the circuit** — lost: the issue excludes inline script, a script file
   has no test runner (record 0102), and the framework already does this.
5. **A dismiss button** — lost: it would let the user hide the only sign that the page is dead; reloading clears the
   notice also in the case of fact 6.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| `DockerUpdateGuard` | `Components/Layout/CircuitErrorNotice.razor`, `CircuitErrorNotice.razor.cs` | new |
| `DockerUpdateGuard` | `Components/App.razor` | one line |
| `DockerUpdateGuard` | `wwwroot/app.css` | rules above |

## Signatures (for the Dev's skeleton)

- `public partial class CircuitErrorNotice : ComponentBase` (namespace `DockerUpdateGuard.Components.Layout`)

The skeleton's `.razor` file renders nothing; the constants, the line in `App.razor` and the stylesheet belong to the
implementation.

## Test files

In `src/Tests/DockerUpdateGuard.Tests/`: `CircuitErrorNoticeTests.cs` (new), `AppStylesheetCircuitErrorNoticeTests.cs`
(new), `AppTests.cs` (one test added). `ConnectionNoticeTests` and `AppStylesheetConnectionNoticeTests` stay unchanged and
green: `StylesheetReader.GetDeclarations` merges rules with a selector list.

Existing test code that calls a changed signature: none.

Files of the change no unit test can cover: none. A new `.razor` file and a changed static web asset need the *Image build
check*, run by the Dev after the implementation.

## Areas

- `docs/areas/layout-navigation.md (+150 words)`
- `docs/areas/hosting.md (+25 words)`
- `docs/areas/web-ui.md (+0 words)`

The latter stays unchanged: its sentence that a lost connection stops the page being interactive "until the
browser reconnects or the page is reloaded" remains true, and the document is close to its size limit.

## Documentation updates

All by the Dev, once the code is green:

- `docs/areas/layout-navigation.md`: *Scope* (the notices for a missing connection and for one ended by an error); new
  `### Circuit error notice` after *Connection notice* (when it shows, text, link, place, error pages included, no error
  detail); *Limits and errors*: replace "and the notice does not cover a connection that ends on an unhandled error" by a
  link to the new section, and state the two limits of record 0105 (on a page that
  has the connection notice, a circuit that fails before its first render shows that notice, not this one, while an error
  page shows this one, or none when a proxy answers long polling with an HTTP error status; the notice can remain after a disturbed reconnect); the sentence "The layout shows no error of
  its own" gets this exception; the `:has()` sentence; *Related decisions* 0105.
- `docs/areas/README.md`: the index row of *Layout and navigation* names the circuit error notice.
- `docs/areas/hosting.md (+25 words)`: the table under *Limits and errors* gets a row "Unhandled error in an interactive
  page" after the row of the unhandled request exception, pointing to the new section.
- `docs/ARCHITECTURE.md`, §9 *Layout*: one sentence on `CircuitErrorNotice` beside `ConnectionNotice`, linking 0105.

`README.md` and `INSTALL.md`: none; the repository has no changelog file.

## Architecture check

No guarantee of `.squad/project.md` is touched. The render mode, the layering and the static asset pipeline stay.

## Security considerations

- [x] Byte or length limits on parsed input: no limits.
- [x] Exceptions that can reach a user-visible message: none; the notice is fixed text, and `blazor.web.js` writes the
  error only to the browser console, as today.

## Decision records

- `docs/decisions/0105-the-circuit-error-notice-is-the-frameworks-error-element-and-yields-to-the-connection-notice.md`
  (Proposed)
- `docs/decisions/0102-the-connection-notice-is-revealed-by-the-stylesheet-until-an-interactive-render-marks-the-page.md`
  (unreleased, edited in place: *Consequences* points to 0105 instead of a follow-up issue)

## Challenge

1. *Major: the condition of AC3 leaves an error page silent when its circuit fails before the first interactive render.*
   Accepted: such a page has no connection notice to take over (fact 12). The hiding rule now also requires
   `.connection-notice` in the document. Changed: AC3, its test, the rule in *Approach*, browser check (b2), record 0105 and
   the planned text of *Limits and errors*. Check (b2) uses the not-found page, which needs no product change to fail; the
   `/error` page takes the same path, since both only lack the connection notice.
2. *Minor: browser check (a) covers only a client-side render failure.* Accepted: (a2) adds an unhandled server-side
   exception in a lifecycle method without changing product code (fact 13).

## Out of scope / follow-ups

None.
