# 0105: The circuit error notice is the framework's error element and yields to the connection notice

- **Status:** Proposed
- **Date:** 2026-12-22
- **Area:** Layout and navigation
- **Source:** Issue #711
- **Supersedes:** —

## Context

When a circuit ends on an unhandled error, `blazor.web.js` stops the connection, skips its reconnect UI and only reveals
an element with the id `blazor-error-ui`, which the application did not have: the page looked complete and no control
reacted. The connection notice
([0102](0102-the-connection-notice-is-revealed-by-the-stylesheet-until-an-interactive-render-marks-the-page.md)) stays
hidden there, because the page had rendered interactively. The script reveals the same element in two other cases: when
the connection start fails after a successful negotiation because neither the WebSocket nor the long-polling request can
connect, one of the cases the connection notice explains, and when an attempt to reconnect fails that way, after which
nothing hides the element again. When a proxy answers the long-polling request with an HTTP error status such as 504,
the script's connection start never ends and it reveals nothing. MudBlazor's stylesheet already styles the id as a
full-width bar in the error color.

## Options considered

1. **The framework's element, static in `App`, hidden by the stylesheet on a page that has the connection
   notice and no mark of an interactive render (chosen)** — no script of our own; the framework reveals the element and
   wires the reload link; at most one of the two notices shows. It depends on the id and the class `reload`, which the
   framework's project templates use too.
2. **The same element without the condition** — on a failed start it would cover the connection notice, whose text names
   the reverse proxy.
3. **Hidden on every page without the mark** — an error page, which has no connection notice
   ([0102](0102-the-connection-notice-is-revealed-by-the-stylesheet-until-an-interactive-render-marks-the-page.md)) but
   starts a circuit, would stay silent when that circuit fails before its first render.
4. **An `ErrorBoundary` around the page body** — catches only errors of rendering and event handling below it, not a render
   batch the browser cannot apply.
5. **A script that watches the circuit** — no test runner for it, and it would repeat what the framework does.
6. **A dismiss button on the notice** — would hide the only sign that the page is dead.

## Decision

`App` renders a static element `#blazor-error-ui` with a fixed text and a reload link, which `blazor.web.js` reveals;
`app.css` gives it the look of the connection notice and keeps it invisible on a page that has the connection
notice while the marker of the first interactive render is missing ([Layout and navigation](../areas/layout-navigation.md)).

## Consequences

On a page that has the connection notice, a circuit that fails before its first interactive render shows that notice
after its delay, whose text names a proxy even when the cause is an error; the stylesheet cannot tell the two apart. An
error page shows the circuit error notice in that case, also when only the connection start failed, but no notice at all
when a proxy answers the long-polling request with an HTTP error status. After a reconnect that failed once in between,
the notice can remain on a page that works again; its text therefore says that controls may no longer react, and
reloading clears it. A new major version of the framework has to be checked for the id and the class, a new MudBlazor
version for its rules on them.