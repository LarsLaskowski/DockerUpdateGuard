# Plan: Notice when the interactive connection never starts, and reverse proxy requirements

Source: Issue #704
Tier: standard — a behavior change (a new notice on every page, CSS and two components) with documentation; it creates, changes or removes no security control.
Security areas touched: Host names the UI answers (documentation only: the reverse proxy examples forward `Host`, which `AllowedHosts` compares)

## Problem / root cause

Every page is prerendered and then waits for the Blazor Server circuit at `/_blazor` (`Components/App.razor`: `Routes`
and `HeadOutlet` with `@rendermode="InteractiveServer"`, `_framework/blazor.web.js`). A reverse proxy that does not
forward the WebSocket upgrade, or that ends long polling after its read timeout, keeps the circuit from delivering its
first render, so the page looks complete and no control reacts. Nothing tells the user why: when the start of the
connection fails, `blazor.web.js` (11.0.1) only shows an element `#blazor-error-ui`, which the application does not
have, and its reconnect UI is called only from the `onclose` handler of a connection that had started (Verified
facts 2–3). The documentation states no proxy requirement (fact 6).

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The whole UI is interactive at the root; the error pages render in the same tree (`MainLayout` as default layout) | `Components/App.razor`, `Components/Routes.razor`, `Pages/Error.razor`, `Pages/NotFound.razor`; `Program.cs` lines 32 and 37 re-execute `/error` and `/not-found` | confirmed |
| 2 | A failed connection start shows only `#blazor-error-ui` (function `So`), and the reconnection handler runs only from `onclose` | `~/.nuget/packages/microsoft.aspnetcore.app.internal.assets/11.0.1/staticwebassets/_framework/blazor.web.js`: `try{await n.start(),this.handleConnectionUp()}catch(e){…So()…}`; `n.onclose(e=>{…this._options.reconnectionHandler.onConnectionDown(…)})` | confirmed |
| 3 | The application has no `#blazor-error-ui`, no `components-reconnect-modal`, no script of its own | grep of `src/DockerUpdateGuard` for `blazor-error-ui`, `components-reconnect`: no hit; `wwwroot` holds `app.css`, `favicon.svg`, `fonts/` | confirmed |
| 4 | The issue's claim of a content security policy and security headers in `hosting.md` | grep for `Content-Security-Policy`, `X-Frame`, `nonce` in the repository: no hit; `hosting.md` names none (the change still adds no inline script or handler) | refuted |
| 5 | `OnAfterRender` never runs in prerendering or static rendering, only in an interactive renderer after a render batch | ASP.NET Core component lifecycle (Blazor docs, *OnAfterRender{Async}*); the marker's tests pin it with `HtmlRenderer` and bUnit | confirmed |
| 6 | No document states the WebSocket, timeout or buffering requirement of a reverse proxy | grep `-i "proxy\|websocket"` of `README.md`, `INSTALL.md`, `DOCKER.md`, `docs/`: only `AllowedHosts`, forwarded headers (#283) and the perimeter | confirmed |
| 7 | bUnit throws `MissingRendererInfoException` when a component reads `RendererInfo` unset; `MainLayoutRenderTests` and `MainLayoutPersistentStateTests` set none, so the marker uses `OnAfterRender`, not `RendererInfo` | `bunit.dll` 2.15.2 strings; `BlazorTestContextFactory.Create` sets none | confirmed |
| 8 | The stylesheet's reduced-motion rule shortens `animation-duration` and `transition-duration` only, not `animation-delay` | `wwwroot/app.css`, `@media (prefers-reduced-motion: reduce)` | confirmed |
| 9 | `:has()` is already used and accepted for the theme | `app.css` dark token block; [decision 0077](../../docs/decisions/0077-the-dark-theme-tokens-apply-to-the-whole-document-while-the-layout-is-dark.md) | confirmed |
| 10 | `--dug-text` and `--dug-link` on `--dug-surface` are in the contrast table of both themes | `AppStylesheetTests._textTokens`, `_groundTokens`, `GetContrastPairs` | confirmed |
| 11 | `UseExceptionHandler` sets `IExceptionHandlerFeature`, `UseStatusCodePagesWithReExecute` sets `IStatusCodeReExecuteFeature` on the re-executed request | ASP.NET Core docs, *Handle errors* | confirmed |
| 12 | On the reference host, recreating the Synology DSM reverse proxy rule with the custom headers `Upgrade: $http_upgrade` and `Connection: $connection_upgrade` fixed every symptom | Product Manager's report (log, intake row) | confirmed |
| 13 | nginx: WebSocket needs `proxy_http_version 1.1` and both headers; `proxy_read_timeout` defaults to 60 s; Caddy and Traefik forward WebSocket upgrades without configuration; proxy managers have a WebSocket switch; DSM offers a WebSocket preset for the two headers | to verify: the Dev opens the vendor documentation pages while writing the documentation (step 6); a page the session cannot open goes to the Product Manager before step 9 (*Pages the session cannot open*) | unverified |
| 14 | Chrome announces a `role="alert"` element when it turns from `visibility: hidden` to visible | to verify: not measured in this run; AC4 rests on the role and the visible text only | unverified |

A circuit that started and then ends on an unhandled error also leaves the page dead without a notice:
`JS.Error` sets `_renderingFailed`, calls `So()`, and `onclose` then skips the reconnect UI (fact 2's file). A related
defect outside this issue: proposed as a follow-up (*Out of scope*).

## Acceptance criteria

- AC1: `docs/areas/hosting.md` states the reverse proxy requirement (forward `/_blazor` as WebSocket over HTTP/1.1
  with `Upgrade` and `Connection`; a read timeout of several minutes and no response buffering for `/_blazor`; one
  application instance), gives an nginx example and notes for Caddy, Traefik, the WebSocket switch of proxy managers
  and the Synology DSM custom headers, and has a *Troubleshooting* entry (symptom, cause, check, fix); `README.md`,
  `INSTALL.md` and `DOCKER.md` link to it. No host name, address or port of the reference host appears.
- AC2: While no interactive render has reached the page, the connection notice becomes visible 10 seconds after the
  page loaded; once the first interactive render has arrived it is hidden and stays hidden, also when that render
  arrives after the notice showed.
- AC3: The notice is not visible during the first 10 seconds, stays hidden during a reconnect of a page whose circuit
  had rendered, and is not rendered at all on a request re-executed by the exception handler (`/error`) or the status
  code pages (`/not-found`).
- AC4: The notice is `<div class="connection-notice" role="alert">` with one paragraph holding exactly the text
  `Interactive features are unavailable: the connection to the server could not be established. A reverse proxy in
  front of DockerUpdateGuard must forward WebSocket connections.` followed by a link `Reverse proxy requirements` to
  `https://github.com/LarsLaskowski/DockerUpdateGuard/blob/main/docs/areas/hosting.md#reverse-proxy` with
  `rel="noreferrer"` and no `target`; its colors are `--dug-text` and `--dug-link` on `--dug-surface`, and it fits a
  320 px wide viewport without horizontal scrolling.
- AC5: The notice and `App.razor` carry no inline event handler (`on…` attribute), no `style` attribute and no inline
  script: every `<script>` of `App.razor` has a `src`, and the change adds no script file.

Issue criterion 6 is done: #699, #700 and #701 were closed on the reporter's confirmation.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | check: the Reviewer, step 8, reads the four documents against AC1; third-party statements as fact 13 | — |
| AC2 | `ConnectionReadyMarkerTests.ConnectionReadyMarkerStaticRenderRendersNothing`, `ConnectionReadyMarkerTests.ConnectionReadyMarkerInteractiveRenderRendersHiddenMarker`, `MainLayoutRenderTests.MainLayoutInteractiveRenderContainsConnectionReadyMarker`, `AppTests.AppRendersConnectionNoticeOutsideInteractiveRoutes`, `AppStylesheetConnectionNoticeTests.AppStylesheetConnectionNoticeRevealsAfterTenSecondDelay`, `AppStylesheetConnectionNoticeTests.AppStylesheetConnectionNoticeHiddenWhileReadyMarkerPresent` | `ConnectionReadyMarkerTests.cs`, `MainLayoutRenderTests.cs`, `AppTests.cs`, `AppStylesheetConnectionNoticeTests.cs` |
| AC3 | `ConnectionReadyMarkerTests.ConnectionReadyMarkerRenderAfterFirstKeepsMarker`, `ConnectionNoticeTests.ConnectionNoticeExceptionReExecutionRendersNothing`, `ConnectionNoticeTests.ConnectionNoticeStatusCodeReExecutionRendersNothing`, `AppStylesheetConnectionNoticeTests.AppStylesheetConnectionNoticeRevealsAfterTenSecondDelay` | `ConnectionReadyMarkerTests.cs`, `ConnectionNoticeTests.cs`, `AppStylesheetConnectionNoticeTests.cs` |
| AC4 | `ConnectionNoticeTests.ConnectionNoticeOrdinaryRequestRendersAlertWithTextAndLink`, `AppStylesheetConnectionNoticeTests.AppStylesheetConnectionNoticeUsesTextLinkAndSurfaceTokens`, `AppStylesheetConnectionNoticeTests.AppStylesheetConnectionNoticeFitsNarrowViewport` | `ConnectionNoticeTests.cs`, `AppStylesheetConnectionNoticeTests.cs` |
| AC5 | `ConnectionNoticeTests.ConnectionNoticeMarkupHasNoInlineHandlerOrStyle`, `AppTests.AppLoadsEveryScriptFromFile` | `ConnectionNoticeTests.cs`, `AppTests.cs` |

Browser check of AC2–AC4, in addition: manual: the Reviewer, in its round, on a local Release run of the stamped head
(PostgreSQL in Docker), with headless Chrome at 320 px and 1280 px: (a) through a scratch proxy that answers every
`/_blazor` request with 404, a screenshot after 15 s shows the notice and one at 5 s does not; (b) directly, no notice
after 15 s; (c) `curl` of an unknown path and of a path that throws hold no `connection-notice` markup, `curl /` holds
it. `ConnectionNoticeTests` builds a `DefaultHttpContext` with the feature set; the stylesheet tests read `app.css`
through `StylesheetReader` (CRLF already normalized there).

## Approach

**Notice.** New static component `Components/Layout/ConnectionNotice.razor(.cs)`, rendered by `App.razor` as
`<ConnectionNotice />` directly before `<Routes @rendermode="InteractiveServer" />`, without a render mode, so it
stays outside the DOM Blazor manages and exists without a circuit. It renders the markup of AC4 unless the cascaded
`HttpContext` carries `IExceptionHandlerFeature` or `IStatusCodeReExecuteFeature` (fact 11; a missing `HttpContext`
renders the notice). Link URL and texts are private constants of the component.

**Marker.** New component `Components/Layout/ConnectionReadyMarker.razor(.cs)`: a private `bool` set in
`OnAfterRender(firstRender: true)` followed by `StateHasChanged()`; it renders `<span class="connection-ready"
hidden></span>` only once set and never removes it. `MainLayout.razor` renders `<ConnectionReadyMarker />` as the last
child of `.app-shell` (one line). Prerender and static rendering never run `OnAfterRender` (fact 5); the marker
reaches the DOM only through a render batch the browser applied, so it proves a working circuit; Blazor keeps the DOM
during a reconnect.

**Reveal (`wwwroot/app.css`, one place, no script).**
- `.connection-notice`: `position: fixed; inset-inline: 12px; bottom: 12px; margin-inline: auto; max-width: 640px;
  z-index: 1400; padding: 12px 16px; background: var(--dug-surface); color: var(--dug-text); border: 1px solid
  var(--dug-border); border-inline-start: 4px solid var(--dug-attention); border-radius: var(--dug-radius-md);
  overflow-wrap: anywhere; visibility: hidden; animation: connection-notice-reveal 0s linear 10s forwards;` — no
  `width` or `min-width`.
- `@keyframes connection-notice-reveal { to { visibility: visible; } }` — the 10 s sit in the delay, which the
  reduced-motion rule leaves alone (fact 8).
- `body:has(.connection-ready) .connection-notice { display: none; }` (fact 9).
- `.connection-notice__text { margin: 0; }`, `.connection-notice__link { color: var(--dug-link); text-decoration:
  underline; }`.

Layout of the new output: a single bar fixed at the bottom of the viewport, centered, at most 640 px wide, 12 px from
the viewport edges; the text paragraph with the link at its end; no heading, no close button (the notice is
non-modal and hides itself).

A circuit that started and is lost later keeps Blazor's reconnect UI (fact 2); the notice covers the circuit that
never delivered a render.

Early draft PR: no

## Options considered

1. **Stylesheet reveal plus an interactive marker (chosen)** — no script, works without a circuit, every part
   unit-testable (markup by bUnit and `HtmlRenderer`, timing and hiding in `app.css`); a delay fixed in CSS.
2. **A script file (`wwwroot/js/`) with a timer and a check for the marker or a JS initializer
   (`afterServerStarted`)** — inserted text is announced more reliably (fact 14), but the file has no test runner, needs
   a coverage exclusion in `ci.yml` (a CI change) and a record, and SonarQube's JavaScript rules arrive only after the
   PR.
3. **`Blazor.start` with a custom reconnection handler (`autostart="false"`)** — the issue's suggestion; the handler is
   never called when the start fails (fact 2), which is the reporter's case, and it replaces the built-in reconnect UI.
4. **An element `#blazor-error-ui`** — shown by `blazor.web.js` on a failed start, but also on any circuit error
   (`JS.Error`), so its text cannot name the proxy; not shown when long polling starts and then fails.
5. **Server-side connection state (a `CircuitHandler`)** — the issue's other suggestion; a server cannot show anything
   in a page whose circuit never connects.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Components/Layout/ConnectionNotice.razor`, `.razor.cs` | new |
| DockerUpdateGuard | `Components/Layout/ConnectionReadyMarker.razor`, `.razor.cs` | new |
| DockerUpdateGuard | `Components/App.razor` | one line: `<ConnectionNotice />` |
| DockerUpdateGuard | `Components/Layout/MainLayout.razor` | one line: `<ConnectionReadyMarker />` |
| DockerUpdateGuard | `wwwroot/app.css` | the rules of *Approach* |

## Signatures (for the Dev's skeleton)

- `public partial class ConnectionNotice : ComponentBase` (namespace `DockerUpdateGuard.Components.Layout`)
- `[CascadingParameter] public HttpContext? HttpContext { get; set; }` on `ConnectionNotice`
- `public partial class ConnectionReadyMarker : ComponentBase` (same namespace)
- `protected override void OnAfterRender(bool firstRender)` on `ConnectionReadyMarker`

The skeleton's `.razor` files render nothing; the `App.razor` and `MainLayout.razor` lines belong to the implementation,
so `AppTests.AppRendersConnectionNoticeOutsideInteractiveRoutes` and the `MainLayoutRenderTests` test fail on it.

## Test files

`src/Tests/DockerUpdateGuard.Tests/ConnectionNoticeTests.cs` (new), `ConnectionReadyMarkerTests.cs` (new),
`AppStylesheetConnectionNoticeTests.cs` (new), `AppTests.cs` and `MainLayoutRenderTests.cs` (one test each added).

Existing test code that calls a changed signature: none. `MainLayoutRenderTests` and `MainLayoutPersistentStateTests`
render the marker after this change; no assertion counts the children of `.app-shell`, so they stay unchanged.

Files of the change no unit test can cover: none.

## Areas

- `docs/areas/hosting.md (+450 words)`: *Scope* names the reverse proxy requirements; new `### Reverse proxy` under
  *Behavior* (anchor `#reverse-proxy`, the link target of AC4) with the requirement, the nginx example and the notes;
  `### Troubleshooting` under *Limits and errors* ("Pages render, but no control reacts").
- `docs/areas/layout-navigation.md (+130 words)`: *Scope* names the connection notice; new `### Connection notice`
  (when it shows and hides, where, its text and link, not on the re-executed error pages, a lost circuit left to the
  reconnect UI); *Limits and errors* no longer says the layout shows no error of its own; *Related decisions* gets
  0102.

- `docs/areas/web-ui.md (+0 words)`: unchanged; its sentence on a lost connection stays true.

## Documentation updates

All by the Dev, after the code is green:

- the two area documents above, and their index rows in `docs/areas/README.md` (Hosting: "reverse proxy
  requirements"; Layout and navigation: "the connection notice");
- `docs/ARCHITECTURE.md` §9, *Layout* bullet: one sentence on `ConnectionNotice` in `App` and the marker in
  `MainLayout`, linking decision 0102;
- `README.md`, *Notes for Docker-based deployments*: a bullet that a reverse proxy must forward WebSocket connections,
  linking `docs/areas/hosting.md#reverse-proxy`;
- `INSTALL.md`, *Troubleshooting*: a sentence linking the hosting troubleshooting entry;
- `DOCKER.md`, *Troubleshooting*: a new entry "Pages load, but no button reacts", two sentences and the link.

Example host names are `example.lan` names as elsewhere; the upstream is the container's port `8080`. Nothing of the
reference host. The Synology DSM setting is named as a generic example (Product Manager's permission).

Sweep: `docs/ARCHITECTURE.md` §9 and §11, `hosting.md` *HTTP pipeline* and *Security posture* (single instance,
`AllowedHosts` behind a proxy: the reverse proxy section links both, they need no change), `web-ui.md` (line 323, true).

## Architecture check

No guarantee of `.squad/project.md` changes: no authentication, no API, layering kept (UI in the host project). The
render mode stays Interactive Server at the `App` root; `App` gets a static child. Image build inputs change (new
`.razor` files, `app.css`): the Dev runs the *Image build check* before the review.

## Security considerations

- [x] No limits: no input is parsed.
- [x] None: no exception reaches a message; the notice text is fixed. The link carries `rel="noreferrer"`, so opening
  it sends no `Referer` with the instance's host name to GitHub.

The documented nginx example forwards `Host`; the section says that `AllowedHosts` then lists the name the browser
uses, linking *Security posture*.

## Decision records

- `docs/decisions/0102-the-connection-notice-is-revealed-by-the-stylesheet-until-an-interactive-render-marks-the-page.md` (Proposed)

## Out of scope / follow-ups

- Proposed issue "A circuit that ends on an unhandled error leaves the page dead without a notice": body — the app has
  no `#blazor-error-ui`; after `JS.Error` `blazor.web.js` shows only that element and skips the reconnect UI, so a
  crashed circuit looks like a working page; add a visible notice with a reload link.
- Forwarded headers (#283), several instances behind a load balancer, another render mode (issue's *Out of scope*).
