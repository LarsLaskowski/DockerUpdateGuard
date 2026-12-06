# 0093: Links styled by a project class set MudBlazor's default color

- **Status:** Proposed
- **Date:** 2026-12-06
- **Area:** Web UI
- **Source:** Issue #638
- **Supersedes:** —

## Context

The list and detail links carry the project classes `table-link` (link color) and `table-secondary` (muted text
color) from `app.css`. A MudBlazor link always renders a color class `mud-{color}-text`, `primary` when the markup
sets no color, and MudBlazor's stylesheet declares `mud-primary-text` and `mud-inherit-text` with `!important`, so
either beats the project class: in the light theme the links showed the theme's primary color instead of the link
color, and the own-image line under a container was blue instead of muted in both themes. MudBlazor 9.14.0 renders
`mud-default-text` for the color `Default` and its stylesheet has no rule for that class.

## Options considered

1. **Set the color `Default` on every link that carries a project class, kept by a test over the component markup
   (chosen)** — the project class alone decides the color, no `!important` in `app.css`; every new link must set
   the attribute, which the test enforces.
2. **Set the color `Inherit`, as the issue proposed** — renders `mud-inherit-text`, `color: inherit !important`,
   which also beats the project class: the link would take the surrounding text color.
3. **A rule `.mud-link.table-link` (and one for `table-secondary`) with `!important` in `app.css`** — no markup
   change, but it fights MudBlazor's `!important`, and the result depends on the selectors' specificity and order
   against a stylesheet the project does not control.
4. **Set the theme's primary color to the link color** — changes filled buttons and every other primary element,
   and does not make the own-image line muted.

## Decision

Every `MudLink` that carries a `Class` sets `Color="Color.Default"`, so the color comes from the project class; a
test over the `.razor` files of `Components` fails for a classed `MudLink` without it
([Web UI](../areas/web-ui.md#shared-display)).

## Consequences

A link without a project class keeps MudBlazor's primary color. A layout-only class on a `MudLink` also needs the
attribute; the link then takes the surrounding text color unless its class sets one. A MudBlazor update that adds a
rule for `mud-default-text` would bring the conflict back; the render tests that check the class list do not catch
that, a visual check would.