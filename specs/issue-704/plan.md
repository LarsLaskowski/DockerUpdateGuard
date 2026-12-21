# Plan: Notice when the interactive connection never starts, and reverse proxy requirements

Source: Issue #704
Tier: standard — a behavior change (a new notice on every page, CSS and two components) with documentation; it creates, changes or removes no security control.
Security areas touched: Host names the UI answers (documentation only: the reverse proxy examples forward `Host`, which `AllowedHosts` compares)

## Problem / root cause

Every page is prerendered and then waits for the Blazor Server circuit at `/_blazor` (fact 1). A reverse proxy that does not
forward the WebSocket upgrade, or that ends long polling after its read timeout, keeps the circuit from delivering its
first render, so the page looks complete and no control reacts. Nothing tells the user why: when the start of the
connection fails, `blazor.web.js` (11.0.1) only shows an element `#blazor-error-ui`, which the application does not
have, and its reconnect UI is called only from the `onclose` handler of a connection that had started (Verified
facts 2–3). The documentation states no proxy requirement (fact 6).

Measured (facts 15–17): a circuit over long polling, even one dropped by 504s, keeps working controls; dead controls
with nothing visible occur when no render arrives. A live connection never leaves a poll idle 60 s, so the reporter's
504 after about 60 s with dead controls is that case.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The whole UI is interactive at the root; the error pages render in the same tree (`MainLayout` as default layout) and so start a circuit too | `Components/App.razor`, `Components/Routes.razor`, `Pages/Error.razor`, `Pages/NotFound.razor`; `Program.cs` lines 32 and 37 re-execute `/error` and `/not-found` | confirmed |
| 2 | A failed connection start shows only `#blazor-error-ui` (function `So`), and the reconnection handler runs only from `onclose` | `~/.nuget/packages/microsoft.aspnetcore.app.internal.assets/11.0.1/staticwebassets/_framework/blazor.web.js`: `try{await n.start(),this.handleConnectionUp()}catch(e){…So()…}`; `n.onclose(e=>{…this._options.reconnectionHandler.onConnectionDown(…)})` | confirmed |
| 3 | The application has no `#blazor-error-ui`, no `components-reconnect-modal`, no script of its own | grep of `src/DockerUpdateGuard`; `wwwroot` listing | confirmed |
| 4 | The issue's claim of a content security policy and security headers in `hosting.md` | grep for `Content-Security-Policy`, `X-Frame`, `nonce` in the repository: no hit; `hosting.md` names none | refuted |
| 5 | `OnAfterRender` never runs in prerendering or static rendering, only in an interactive renderer after a render batch | ASP.NET Core component lifecycle (Blazor docs, *OnAfterRender{Async}*)| confirmed |
| 6 | No document states the WebSocket, timeout or buffering requirement of a reverse proxy | grep `-i "proxy\|websocket"` of the documents | confirmed |
| 7 | bUnit throws `MissingRendererInfoException` when a component reads `RendererInfo` unset; `MainLayoutRenderTests` and `MainLayoutPersistentStateTests` set none, so the marker uses `OnAfterRender`, not `RendererInfo` | `bunit.dll` 2.15.2 strings; `BlazorTestContextFactory.Create` sets none | confirmed |
| 8 | The stylesheet's reduced-motion rule shortens `animation-duration` and `transition-duration` only, not `animation-delay` | `wwwroot/app.css`, `@media (prefers-reduced-motion: reduce)` | confirmed |
| 9 | `:has()` is already used and accepted for the theme | `app.css` dark token block; [decision 0077](../../docs/decisions/0077-the-dark-theme-tokens-apply-to-the-whole-document-while-the-layout-is-dark.md) | confirmed |
| 10 | `--dug-text` and `--dug-link` on `--dug-surface` are in the contrast table of both themes | `AppStylesheetTests._textTokens`, `_groundTokens`, `GetContrastPairs` | confirmed |
| 11 | `UseExceptionHandler` sets `IExceptionHandlerFeature`, `UseStatusCodePagesWithReExecute` sets `IStatusCodeReExecuteFeature` on the re-executed request | ASP.NET Core docs, *Handle errors* | confirmed |
| 12 | On the reference host, recreating the Synology DSM reverse proxy rule with the custom headers `Upgrade: $http_upgrade` and `Connection: $connection_upgrade` fixed every symptom | Product Manager's report (log, intake row) | confirmed |
| 13 | nginx: WebSocket needs `proxy_http_version 1.1` and both headers; `proxy_read_timeout` defaults to 60 s; Caddy and Traefik forward WebSocket upgrades without configuration; proxy managers have a WebSocket switch; DSM offers a WebSocket preset for the two headers and defines `$connection_upgrade` itself | nginx, Caddy, Traefik, proxy managers: vendor repositories (Dev, step 6); the DSM preset and variable: no page reachable, left out of the documentation, the DSM note rests on fact 12 (approved in step 9) | confirmed except DSM preset and variable |
| 14 | Chrome announces a `role="alert"` element when it turns from `visibility: hidden` to visible | to verify: not measured in this run; AC4 rests on the role and the visible text only | unverified |
| 15 | Behind nginx with its defaults and no `Upgrade`/`Connection` forwarding, the WebSocket handshake gets 200, the client falls back to long polling and the circuit works: the dark-mode toggle reacts at 5, 30, 65, 95 and 125 s, polls return about every 30 s, no 504 in 140 s | scratch run of the branch head: Release publish, PostgreSQL 16 in `/tmp`, nginx 1.24, headless Chrome over its debugging protocol; direct control run: WebSocket, toggle reacts | confirmed |
| 16 | With `proxy_read_timeout 10s`, below the poll cycle, each poll ends 504 and the console repeats the issue's sequence (WebSocket failed, fallback to long polling, `Status code '504'`); Blazor reconnects each time, the toggle keeps reacting, the reconnect dialog appears around each reconnect | same run | confirmed |
| 17 | With the WebSocket handshake and every long-polling `GET /_blazor` answered 504 (negotiate passes), no control reacts over 35 s and nothing appears: no reconnect dialog, no error element — the reported defect | same run, nginx `location = /_blazor { if ($request_method = GET) { return 504; } … }` | confirmed |
| 18 | SignalR's long-polling poll timeout is 90 s by default | ASP.NET Core docs, `LongPollingOptions.PollTimeout` | confirmed |

Related defect (fact 2's file): after `JS.Error` the reconnect UI is skipped, so a crashed circuit shows nothing
either — a follow-up (*Out of scope*).

## Acceptance criteria

- AC1: `docs/areas/hosting.md` states the reverse proxy requirement (forward `/_blazor` as WebSocket over HTTP/1.1
  with `Upgrade` and `Connection`; a read timeout above 90 s, SignalR's long-polling poll timeout (example 300 s),
  and no response buffering for `/_blazor`; one application instance), says that the proxy adds no login and that the
  trusted perimeter of *Security posture* and TLS, HSTS and the HTTPS redirect (*Known gaps*) stay the deployment's,
  gives a complete nginx example (a TLS server block, `map $http_upgrade $connection_upgrade`) and notes for Caddy,
  Traefik, the WebSocket switch of proxy managers and the Synology DSM custom headers, and has a *Troubleshooting*
  entry (symptom, cause, check, fix, the 90 s figure); `README.md`, `INSTALL.md` and `DOCKER.md` link to it. No host
  name, address or port of the reference host appears.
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
  executable script: every `<script>` that `App` renders has a `src`, except the framework's import map
  (`<ImportMap />`, `type="importmap"`), and the change adds no script file.

Issue criterion 6 is done: #699, #700 and #701 were closed on the reporter's confirmation.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | check: the Reviewer, step 8, reads the four documents against AC1; third-party statements as fact 13 | — |
| AC2 | `ConnectionReadyMarkerTests.ConnectionReadyMarkerStaticRenderRendersNothing`, `ConnectionReadyMarkerTests.ConnectionReadyMarkerInteractiveRenderRendersHiddenMarker`, `MainLayoutRenderTests.MainLayoutInteractiveRenderContainsConnectionReadyMarker`, `AppTests.AppRendersConnectionNoticeOutsideInteractiveRoutes`, `AppStylesheetConnectionNoticeTests.AppStylesheetConnectionNoticeRevealsAfterTenSecondDelay`, `AppStylesheetConnectionNoticeTests.AppStylesheetConnectionNoticeHiddenWhileReadyMarkerPresent` | `ConnectionReadyMarkerTests.cs`, `MainLayoutRenderTests.cs`, `AppTests.cs`, `AppStylesheetConnectionNoticeTests.cs` |
| AC3 | `ConnectionReadyMarkerTests.ConnectionReadyMarkerRenderAfterFirstKeepsMarker`, `ConnectionNoticeTests.ConnectionNoticeExceptionReExecutionRendersNothing`, `ConnectionNoticeTests.ConnectionNoticeStatusCodeReExecutionRendersNothing`, `AppStylesheetConnectionNoticeTests.AppStylesheetConnectionNoticeRevealsAfterTenSecondDelay` | `ConnectionReadyMarkerTests.cs`, `ConnectionNoticeTests.cs`, `AppStylesheetConnectionNoticeTests.cs` |
| AC4 | `ConnectionNoticeTests.ConnectionNoticeOrdinaryRequestRendersAlertWithTextAndLink`, `AppStylesheetConnectionNoticeTests.AppStylesheetConnectionNoticeUsesTextLinkAndSurfaceTokens`, `AppStylesheetConnectionNoticeTests.AppStylesheetConnectionNoticeFitsNarrowViewport` | `ConnectionNoticeTests.cs`, `AppStylesheetConnectionNoticeTests.cs` |
| AC5 | `ConnectionNoticeTests.ConnectionNoticeMarkupHasNoInlineHandlerOrStyle`, `AppTests.AppLoadsEveryScriptFromFile` | `ConnectionNoticeTests.cs`, `AppTests.cs` |

Browser check of AC2–AC5, in addition: manual: the Reviewer, in its round, on a local Release run of the stamped head
(a PostgreSQL cluster in `/tmp`, nginx in front, headless Chrome at 320 px and 1280 px; facts 15–17 name the setup):
(a) WebSocket blocked and long polling failing — nginx answers the handshake and every `GET /_blazor` with 504 (fact
17): the notice is invisible at 5 s and visible at 15 s; (b) nginx without `Upgrade`/`Connection` forwarding (fact
15): controls react, no notice at 15 s; (c) directly: no notice at 15 s; (d) `curl` of an unknown path holds no
`connection-notice` markup, `curl /` holds it; (e) the rendered `/` holds no `<script>` without `src` other than
`type="importmap"` (AC5). The Tester checks (e) once on the rendered output in its coverage pass. `ConnectionNoticeTests` uses a `DefaultHttpContext` with the feature set; stylesheet tests use `StylesheetReader`.

## Approach

**Notice.** New static component `Components/Layout/ConnectionNotice.razor(.cs)`, rendered by `App.razor` as
`<ConnectionNotice />` directly before `<Routes @rendermode="InteractiveServer" />`, without a render mode, so it
exists without a circuit. It renders the markup of AC4 unless the cascaded
`HttpContext` carries `IExceptionHandlerFeature` or `IStatusCodeReExecuteFeature` (fact 11; a missing `HttpContext`
renders the notice). The error pages do start a circuit (fact 1); the notice is left out there to keep an error
page to its one message, whose reason is already known, and because after an exception the circuit may fail on the
same route and the notice would then blame the proxy wrongly. Link URL and texts are private constants of the
component.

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

Layout: one bar fixed at the bottom, centered, at most 640 px wide; the paragraph with the link at its end; no
heading, no close button.

A circuit that started and is lost later keeps Blazor's reconnect UI (facts 2, 16); the notice covers the circuit
that never delivered a render (fact 17).

Early draft PR: no

## Options considered

1. **Stylesheet reveal plus an interactive marker (chosen)** — no script, works without a circuit, unit-testable.
2. **A script file with a timer or a JS initializer** — lost: no test runner, a coverage exclusion in `ci.yml`, a
   record; only a more reliable announcement (fact 14) for it.
3. **`Blazor.start` with a custom reconnection handler** (the issue's suggestion) — lost: never called when the start
   fails (fact 2), and it replaces the built-in reconnect UI.
4. **An element `#blazor-error-ui`** — lost: also shown on any circuit error, so its text cannot name the proxy.
5. **Server-side connection state** (the issue's other suggestion) — lost: a server cannot change a page whose circuit
   never connected.

Details in record 0102.

## Signatures (for the Dev's skeleton)

- `public partial class ConnectionNotice : ComponentBase` (namespace `DockerUpdateGuard.Components.Layout`)
- `[CascadingParameter] public HttpContext? HttpContext { get; set; }` on `ConnectionNotice`
- `public partial class ConnectionReadyMarker : ComponentBase` (same namespace)
- `protected override void OnAfterRender(bool firstRender)` on `ConnectionReadyMarker`

The skeleton's `.razor` files render nothing; the one-line additions to `App.razor` and `MainLayout.razor` belong to
the implementation.

## Test files

`src/Tests/DockerUpdateGuard.Tests/ConnectionNoticeTests.cs` (new), `ConnectionReadyMarkerTests.cs` (new),
`AppStylesheetConnectionNoticeTests.cs` (new), `AppTests.cs` and `MainLayoutRenderTests.cs` (one test each added).

Existing test code that calls a changed signature: none; no layout test counts the children of `.app-shell`.

Files of the change no unit test can cover: none.

## Areas

- `docs/areas/hosting.md (+450 words)`: *Scope* names the reverse proxy requirements; new `### Reverse proxy` under
  *Behavior* (anchor `#reverse-proxy`, the link target of AC4) with the requirement, the nginx example and the notes;
  `### Troubleshooting` under *Limits and errors* ("Pages render, but no control reacts").
- `docs/areas/layout-navigation.md (+130 words)`: *Scope*; new `### Connection notice` (showing, hiding, text, link,
  the error pages and why, a lost circuit left to the reconnect UI); *Limits and errors*; *Related decisions* 0102.

- `docs/areas/web-ui.md (+0 words)`: unchanged, still true.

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
reference host. The Synology DSM setting is named as a generic example (Product Manager's permission). The nginx
example is a `server` block listening for TLS (`listen 443 ssl;` with placeholder certificate paths), defines
`map $http_upgrade $connection_upgrade { default upgrade; '' close; }` in `http`, and sets `proxy_http_version 1.1`,
`Host`, `Upgrade`, `Connection`, and for `location /_blazor` `proxy_read_timeout 300s; proxy_buffering off;`. Beside
it stands the sentence: "The proxy adds no login of its own: the application still needs the trusted perimeter of
*Security posture*, and TLS, HSTS and the redirect to HTTPS are the proxy's (see *Known gaps*)." The DSM note names the two
headers only (fact 12); the preset and the variable stay out (fact 13, deviation approved in step 9).

Sweep: `ARCHITECTURE.md` §11, `hosting.md` *HTTP pipeline* and *Security posture*, `web-ui.md` line 323 need no change.

## Architecture check

No guarantee of `.squad/project.md` changes; the render mode stays at the `App` root, which gets a static child. New
`.razor` files and `app.css` are image build inputs: the Dev runs the *Image build check* before the review.

## Security considerations

- [x] No limits: no input is parsed.
- [x] None: the notice text is fixed; `rel="noreferrer"` keeps the instance's host name out of a `Referer` to GitHub.

The nginx example forwards `Host`; the section says `AllowedHosts` lists the browser's name (*Security posture*).

## Decision records

- `docs/decisions/0102-the-connection-notice-is-revealed-by-the-stylesheet-until-an-interactive-render-marks-the-page.md` (Proposed)

## Challenge

1. **major — the long-polling root cause is unverified, the browser check takes another code path.** Accepted, and
   measured (facts 15–17). Long polling did connect on the reference host, as the objection says, but a connected
   circuit keeps its controls (fact 15) and one dropped by 504s too (fact 16); only a circuit that delivers no render
   leaves the controls dead with nothing visible (fact 17). A live long-polling connection returns a poll about every
   30 s (fact 15), so a poll idle for 60 s, the reporter's 504, means no live connection: the never-rendered case. The
   mechanism stays. Browser check (a) is now the issue's own mode, WebSocket blocked and long polling failing, behind
   nginx; (b) adds the objection's mode (no `Upgrade` forwarding, default 60 s), where the page works and no notice is
   right. Residual: the sandbox did not reproduce why the reference host's polls stalled; whatever stalls them, the
   notice depends only on whether a render arrived.
2. **minor — the read timeout as a number.** Accepted: above 90 s (fact 18), example 300 s, in AC1, the reverse
   proxy section and the Troubleshooting entry.
3. **minor — a complete nginx example.** Accepted: the `map` block is part of the example (*Documentation updates*);
   the DSM note says DSM defines the variable (fact 13, to be confirmed).
4. **minor — the error pages do use the circuit.** Accepted: fact 1 and *Approach* now give the real reason (one
   message per error page; after an exception the circuit may fail on the same route and the notice would blame the
   proxy); record 0102 and `layout-navigation.md` state it.

## Security review

1. **The reverse proxy section must not read as a recipe for publishing the app without a login (fix now).** Taken:
   the nginx example is a TLS server block and the section carries Security's sentence verbatim (*Documentation
   updates*); AC1 requires both.
2. **AC5 is untrue of the rendered page: `<ImportMap />` emits an inline `<script type="importmap">` (fix now).**
   Taken with Security's wording; the import map is data, not executable script. The Tester checks the rendered output
   once (browser check (e)).

## Out of scope / follow-ups

- Proposed issue "A circuit that ends on an unhandled error leaves the page dead without a notice": body — the app has
  no `#blazor-error-ui`; after `JS.Error` `blazor.web.js` shows only that element and skips the reconnect UI, so a
  crashed circuit looks like a working page; add a visible notice with a reload link.
- The issue's own *Out of scope* (forwarded headers #283, several instances, another render mode).
