# 0081: The navigation row shows from 1360 px, and a drawer below

- **Status:** Accepted
- **Date:** 2026-11-29
- **Area:** Layout and navigation
- **Source:** Issue #454
- **Supersedes:** —

## Context

The flat refresh (#450) replaces the navigation drawer by a row of links in a 60 px header. The issue asked for the
row from 1280 px on, with 10 px link padding and the mockup's 28 px gaps, inside a header whose content is at most
1280 px wide plus 32 px side padding. Measured on the mockup in Chrome with the shipped Inter, the eight entries do not
fit one row at a 1280 px viewport (the header grows to two rows, 121 px), and fit at 1360 px with about 30 px to spare.
1360 px is no MudBlazor breakpoint (`Lg` is 1280, `Xl` 1920), so MudBlazor's responsive drawer cannot switch there.

## Options considered

1. **Row from 1360 px, drawer below, every value of the issue kept (chosen, by the Product Manager)** — the look of
   the mockup is kept; between 1280 and 1359 px a desktop window shows the menu button instead of the row.
2. **Row from 1280 px with 8 px link padding and 16 px header gaps** — fits, but with about 7 px to spare under a
   classic 15 px scrollbar, so a longer label or another font metric wraps the header again.
3. **Row from 1280 px with the issue's values, allowed to wrap** — the header doubles its height on common laptop
   widths and the sticky header covers twice as much content.
4. **MudBlazor's responsive drawer at `Lg` (1280 px)** — no own breakpoint code, but switches at the width where the
   row does not fit (option 3).

## Decision

The layout shows the navigation row from a 1360 px viewport width on and the menu button with a temporary drawer
below it; the switch is one pair of media queries in `app.css`, and the layout closes an open drawer when the window
reaches 1360 px. The values are in [Layout and navigation](../areas/layout-navigation.md).

## Consequences

The breakpoint is the project's own: a ninth entry or a longer label needs a new measurement and possibly a new
width. The drawer state needs a viewport subscription (MudBlazor's `IBrowserViewportService`) instead of the drawer's
own breakpoint.