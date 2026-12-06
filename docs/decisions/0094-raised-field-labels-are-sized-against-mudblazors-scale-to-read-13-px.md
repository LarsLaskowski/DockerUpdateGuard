# 0094: Raised field labels are sized against MudBlazor's scale to read 13 px

- **Status:** Accepted
- **Date:** 2026-12-06
- **Area:** Web UI
- **Source:** Issue #639
- **Supersedes:** —

## Context

The flat refresh (#452) sets field labels in 13 px at weight 500. A MudBlazor field label that is raised above a
focused or filled field is drawn with `scale(0.75)` by MudBlazor's own stylesheet (9.14.0), and `app.css` reset the
raised label to 16 px, so it showed at 12 px; a page-level rule on the Vulnerabilities filters outranked that reset
and left their always-raised labels at 9.75 px. Only those two filters use MudBlazor's floating label; the
registration form of Observed Images uses plain labels above the fields.

## Options considered

1. **Size the raised label at `calc(13px / 0.75)` in the shared raised-label rule (chosen)** — one declaration, the
   label reads 13 px in every raised state and keeps MudBlazor's position and animation; it depends on MudBlazor's
   scale factor, which the project does not control.
2. **Override MudBlazor's transform with `scale(1)` and 13 px** — independent of the factor, but every variant
   (text, filled, outlined, dense) has its own translate in MudBlazor's stylesheet, which the project would have to
   copy and keep in step.
3. **Keep the reset to 16 px and document the scaled 12 px** — no CSS risk, but leaves the labels below the size the
   flat refresh asks for.
4. **Replace the floating labels by plain labels above the fields, as on the registration form** — no scaling at all,
   but tying a plain label to a select's input is not what MudBlazor's select offers, and it changes the markup and
   accessible names of two controls for a sizing defect.

## Decision

The shared rules for a raised field label set `font-size: calc(13px / 0.75)` and no page-level rule sets a field
label's size, so every field label reads 13 px at weight 500 resting and raised
([Web UI](../areas/web-ui.md#shared-display)).

## Consequences

The divisor is MudBlazor's scale factor: a MudBlazor update that changes `scale(0.75)` changes the visible label size,
and no unit test reads MudBlazor's stylesheet; a visual check after such an update would catch it. A page that needs
a different label size must change the shared rule, not override it.

An outlined field with a floating label would also need MudBlazor's hidden border legend, which is fixed at 12 px with the inherited weight, sized to 13 px at weight 500, or else keep a plain label above the field; otherwise the border line crosses the end of the wider label. No field uses that variant today.

The raised label also gets 2 px of bottom padding, so that MudBlazor's `overflow: hidden` on the label does not clip the descender of a letter such as `y` at the larger font size.