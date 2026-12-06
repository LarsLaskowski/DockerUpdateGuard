# 0077: The dark theme's tokens apply to the whole document while the layout is dark

- **Status:** Accepted
- **Date:** 2026-11-28
- **Area:** Web UI
- **Source:** Issue #451
- **Supersedes:** —

## Context

The dark theme sets the class `dug-dark` on the layout element, and `app.css` overrides the `--dug-*` tokens under
that class. MudBlazor renders menus, popovers and dialogs in providers that sit beside the layout, not inside it
(`Components/Layout/MainLayout.razor`), and the page body is outside it too, so their tokens resolve to the light
values while the rest of the page is dark. Once the flat refresh colors these surfaces from the tokens, a muted text in
the top bar's compact menu would read 2.9:1 on the dark surface. The class must stay on the layout: the layout tests
and the toggle rely on it ([Web UI](../areas/web-ui.md#light-and-dark-mode)).

## Options considered

1. **The dark token block also matches the document root while it contains the dark layout (chosen)** — one selector
   in `app.css`, no markup or script; the body and every provider inherit the dark values. It needs `:has()`
   (all current browsers); wrapped in the forgiving `:is()`, an older browser keeps at least the dark layout.
2. **Carry the class to an element that wraps the providers and the layout** — works for the providers, but changes
   the layout's markup and where the class sits, and leaves the body light.
3. **Set the class on `<html>` through JavaScript interop** — reaches everything, but adds a script no unit test
   covers, a second source of the theme state and a flash before the call runs.

## Decision

The dark token block's selector is `:is(.dug-dark, :root:has(.dug-dark))`, so the dark values apply to the whole
document while the layout carries `dug-dark`; the class stays on the layout. Theme switching itself is unchanged
([Web UI](../areas/web-ui.md#light-and-dark-mode)).

## Consequences

Later sub-issues of #450 may color any surface, also one MudBlazor renders outside the layout, from the tokens. A
browser without `:has()` shows the dark layout with light menus and dialogs. The browser's own color scheme follows
the same block through a token (#637), so native controls such as a select's option list are dark too while the block
still holds custom properties only. Moving the theme state off the layout
element would make this selector obsolete.
