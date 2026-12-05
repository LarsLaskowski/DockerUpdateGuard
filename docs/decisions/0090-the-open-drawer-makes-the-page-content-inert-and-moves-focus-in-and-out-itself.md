# 0090: The open drawer makes the page content inert and moves focus in and out itself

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
focus handling of its own; the library has a separate focus trap component.

## Options considered

1. **The layout sets `inert` on the page content while the drawer is open, focuses the first drawer entry after the
   render that opens it and the menu button on Escape (chosen)** — plain framework focus calls a component test can
   observe; no keystroke beyond the existing Escape handler goes to the server; the header (menu button, brand, theme
   toggle) stays reachable, so the menu button can close the drawer again.
2. **MudBlazor's focus trap around the drawer content** — traps Tab inside the drawer and restores the saved focus
   on disposal, but needs the content rendered only while open (the drawer empties during its closing transition),
   sends every key pressed inside it to the server, restores focus on every close (also to the hidden menu button
   after a widening to 1360 px), and does so through the library's own script, which a test cannot tell from a focus
   request.
3. **An own script module that traps focus** — full control, but the first application script beside the framework
   and MudBlazor, with no test runner for it.
4. **`inert` on the header's other controls as well** — a stricter modal, but the menu button that opened the drawer
   would no longer be reachable from the keyboard to close it.

## Decision

While the drawer is open the page content is inert; opening it with the menu button focuses the drawer's first entry,
and Escape closes it and focuses the menu button. The behavior is stated in
[Layout and navigation](../areas/layout-navigation.md).

## Consequences

Only Escape moves focus back: a click on the overlay, an entry (which navigates) or a window widened to 1360 px close
the drawer without a focus request. A new focusable element in the drawer before the navigation would have to take
over the opening focus.