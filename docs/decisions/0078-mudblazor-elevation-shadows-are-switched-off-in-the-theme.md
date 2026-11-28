# 0078: MudBlazor elevation shadows are switched off in the theme

- **Status:** Accepted
- **Date:** 2026-11-28
- **Area:** Web UI
- **Source:** Issue #451
- **Supersedes:** —

## Context

The flat refresh (#450) draws no shadows: panels are separated by hairlines. Besides the shadows of `app.css`,
MudBlazor draws its own: every surface with an elevation above zero (each table, the dashboard's hero panel, the
drawer) takes it from the theme's elevation levels, and filled buttons carry shadows written into MudBlazor's
stylesheet. Menus and popovers use the same elevation levels to stand out from the content below; dialogs and snackbars carry shadows written into MudBlazor's stylesheet. The pages
themselves are rebuilt only in later sub-issues, so this one may not change their markup.

## Options considered

1. **Every elevation level of the theme is `none`, filled buttons lose their shadow in `app.css`, and menus,
   popovers and dialogs get a hairline border (chosen)** — one place for all present and future surfaces, checkable
   in the theme; floating layers are separated the flat way.
2. **Override the shadow of each affected surface in `app.css`** — keeps the shadows of floating layers, but is a list
   every new component of the later sub-issues must extend.
3. **Set `Elevation="0"` on each surface in the markup** — about twenty edits in pages this sub-issue must not
   change, and filled buttons keep their shadow.

## Decision

The MudBlazor theme sets all of its elevation levels to `none`; `app.css` removes the shadow of filled buttons in
every state and borders menus, popovers and dialogs with the border token
([Web UI](../areas/web-ui.md#light-and-dark-mode)).

## Consequences

No component can show a shadow through its elevation any more; one that needs to stand out gets a border. A MudBlazor
update that adds literal shadows to another component needs a rule in `app.css`.
