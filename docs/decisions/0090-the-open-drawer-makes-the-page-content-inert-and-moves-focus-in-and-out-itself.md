# 0090: The open drawer makes the header and page content inert and moves focus in and out itself

- **Status:** Proposed
- **Date:** 2026-12-05
- **Area:** Layout and navigation
- **Source:** Issue #635
- **Supersedes:** —

## Context

Below 1360 px the navigation is a temporary drawer over the content
([decision 0081](0081-the-navigation-row-shows-from-1360-px-and-a-drawer-below.md)). Its first version left focus
alone: Escape closed the drawer while focus stayed on a link that became hidden, opening it left focus on the menu
button, and Tab ran on from the drawer into the page under the overlay (WCAG 2.4.3). MudBlazor 9.14's drawer offers no
focus handling of its own; the library has a separate focus trap component. The open drawer starts at the top of the
window above the sticky header and its overlay covers the whole window (MudBlazor's drawer z-index sits above its app
bar's, the header's below both), so the header's controls are hidden while it is open.

## Options considered

1. **The layout sets `inert` on the header and the page content while the drawer is open, focuses the first drawer
   entry after the render that opens it and the menu button after the render that Escape closes it with (chosen)** —
   plain framework focus calls a component test can observe; no keystroke beyond the existing Escape handler goes to
   the server; Tab reaches only what is visible. The menu button cannot close the drawer from the keyboard; Escape, an
   entry and a click outside do.
2. **MudBlazor's focus trap around the drawer content** — traps Tab inside the drawer and restores the saved focus
   on disposal, but needs the content rendered only while open (the drawer empties during its closing transition),
   sends every key pressed inside it to the server, restores focus on every close (also to the hidden menu button
   after a widening to 1360 px), and does so through the library's own script, which a test cannot tell from a focus
   request.
3. **An own script module that traps focus** — full control, but the first application script beside the framework
   and MudBlazor, with no test runner for it.
4. **`inert` on the page content only** — keeps the menu button reachable for closing, but Tab then reaches the
   menu button, brand and theme toggle under the drawer and overlay, where they cannot be seen (WCAG 2.4.11).
5. **A close button inside the drawer** — a visible way to close for keyboard and pointer, but a new control and a
   design change the issue does not ask for; Escape and the entries close the drawer already.
6. **A drawer clipped below the header, with the header raised above the overlay** — the header stays usable, but
   changes the drawer's look of decision 0081 and the stacking of MudBlazor's layers.

## Decision

While the drawer is open the header and the page content are inert; opening it with the menu button focuses the drawer's first entry,
and Escape closes it and focuses the menu button. The behavior is stated in
[Layout and navigation](../areas/layout-navigation.md).

## Consequences

The keyboard closes the open drawer with Escape or an entry only. Only Escape moves focus back: a click on the overlay, an entry (which navigates) or a window widened to 1360 px close
the drawer without a focus request. A new focusable element in the drawer before the navigation would have to take
over the opening focus.