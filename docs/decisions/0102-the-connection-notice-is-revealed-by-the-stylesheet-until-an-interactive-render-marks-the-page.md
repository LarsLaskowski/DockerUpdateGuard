# 0102: The connection notice is revealed by the stylesheet until an interactive render marks the page

- **Status:** Accepted
- **Date:** 2026-12-21
- **Area:** Layout and navigation
- **Source:** Issue #704
- **Supersedes:** —

## Context

Every page is prerendered and then becomes interactive over the Blazor Server circuit at `/_blazor`. Behind a reverse
proxy that does not forward the WebSocket upgrade, or that ends long polling after its read timeout, the circuit never
delivers a render: the page looks complete and no control reacts. `blazor.web.js` shows only an element
`#blazor-error-ui` when the connection start fails, which the application does not have, and runs its reconnect UI
only for a connection that had started. Measured behind nginx: a circuit that runs over long polling keeps working
controls, also when 504s drop and reconnect it, and Blazor's reconnect dialog appears; with the WebSocket upgrade and
the long-polling requests failing, no render arrives, no control reacts and nothing is shown. A live long-polling
connection returns a poll about every 30 seconds, so a poll held until a 60-second proxy timeout, as reported, means
the connection never went live. A notice therefore has to work without the circuit, without relying on Blazor event
handlers, and must not show during prerendering or a short reconnect. The error pages render in the same interactive
tree and start a circuit too, but an error page carries one message whose reason is known, and after an exception the
circuit may fail on the same route, where a notice would blame the proxy wrongly.

## Options considered

1. **The stylesheet reveals a static notice after a delay unless an interactive render added a marker (chosen)** — no
   script; the notice is static markup of `App`, the marker a component that renders only after its first interactive
   render; both are unit-tested, the timing and hiding are rules of `app.css`. The delay is fixed in CSS, and whether a
   screen reader announces an alert revealed by CSS is not tested.
2. **A script file with a timer that checks for the marker, or a JavaScript initializer** — text inserted by a script is
   announced more reliably, but the file has no test runner, needs a coverage exclusion in the CI workflow, and the
   JavaScript rules of the code analysis report on it only after the pull request.
3. **`Blazor.start` with a custom reconnection handler** — the handler is not called when the start fails, the case
   reported, and it replaces the built-in reconnect UI.
4. **An element `#blazor-error-ui`** — shown on a failed start but also on any circuit error, so its text cannot name
   the proxy; not shown when long polling starts and then fails.
5. **A server-side connection state** — the server cannot change a page whose circuit never connected.

## Decision

`App` renders a static connection notice that `app.css` keeps invisible for 10 seconds and then reveals, and hides
for good once `MainLayout`'s marker component, which renders only after its first interactive render, is in the
document; the notice is left out of requests re-executed for the error pages
([Layout and navigation](../areas/layout-navigation.md#connection-notice)).

## Consequences

The notice covers a circuit that never delivered a render; a circuit lost later keeps Blazor's reconnect UI, and one
that ends on an unhandled error shows the circuit error notice
([0105](0105-the-circuit-error-notice-is-the-frameworks-error-element-shown-only-after-an-interactive-render.md)). A connection that takes longer than 10
seconds to start shows the notice until its first render arrives. The reveal needs `:has()`, as the dark theme already
does ([0077](0077-the-dark-theme-tokens-apply-to-the-whole-document-while-the-layout-is-dark.md)); a browser without
it would show the notice after 10 seconds also on a working page. A change of the delay or the text changes the area
document and the tests that pin them.
