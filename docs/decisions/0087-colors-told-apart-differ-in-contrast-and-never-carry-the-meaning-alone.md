# 0087: Colors told apart differ in contrast, and never carry the meaning alone

- **Status:** Accepted
- **Date:** 2026-12-04
- **Area:** Web UI
- **Source:** Issue #631
- **Supersedes:** —

## Context

The flat refresh (#450) asks that colors which must be told apart also differ in lightness. The severity, scan and
network chart tokens of #451 did not: several pairs differed only in hue (1.00:1 to 1.36:1 in WCAG contrast), several
segments reached less than the 3:1 that WCAG 1.4.11 asks of graphics against their surface, and in the severity bar,
the dashboard scan strip and the network chart the color was the only cue. Rules that bound the choice: no rule may
draw a gradient (so no striped pattern), the accent `--dug-primary` that draws a running scan is shared with links and
buttons, and in the dark theme the most severe segment is the lightest so that it stands out, as in the light theme the
darkest does.

## Options considered

1. **Neighbors at least 1.5:1 apart, every segment and line at least 3:1 against the surface** — the threshold #631
   names; four severities fit in both themes, at the price of a darker light medium and a pale dark critical.
2. **Neighbors at least 1.4:1 apart** — keeps the colors closer to #451, but the difference is harder to see for a
   reader who does not tell the hues apart.
3. **Neighbors at least 3:1 apart** — not reachable: four severities 3:1 apart span 27:1 in the light theme while the
   lightest must still reach 3:1 against white.
4. **The same lightness direction in both themes (critical darkest)** — the dark theme's low segment would become the
   most prominent; ordering by contrast against the surface keeps critical the most prominent in both.
5. **Second cue on the scan strip: a striped pattern, a glyph inside each problem segment, or a list with each run's
   text** — stripes need a gradient; a glyph needs its own contrast against every fill in a 24 px segment; the list
   gives every run its text to assistive technology and keeps the visible strip unchanged in shape.
6. **Running scans separated by lightness too** — changing the accent would change links and buttons; with the
   accent fixed, a light palette that places succeeded above and partial and failed below running exists, but with
   partial sharing medium's value it darkens critical to near black and moves every other light value, while an
   inner ring around the running segment tells it apart by shape at no cost to the palette.

## Decision

Colors that must be told apart differ by at least 1.5:1 in WCAG contrast (the threshold and palette the Product
Manager approved), every segment and chart line reaches 3:1
against the panel surface, and severities are ordered by their contrast against the surface, critical the highest, in
both themes. No such color carries its meaning alone: the severity legend shows a swatch per entry, the sent network
line is dashed and the history chart names both lines, and the scan strip is a list whose runs carry their text, a
pending run drawn as an outline and a running run with an inner ring of the surface color. The values and rules stand in [Web UI](../areas/web-ui.md#light-and-dark-mode) and
[Detail pages](../areas/detail-pages.md#resource-history-charts).

## Consequences

- The severity, scan and network tokens move away from the values of #451; the chip colors stay, so the light
  critical chip and the critical segment no longer share one value.
- A running scan is told apart from the result colors by hue and by its ring, not by lightness: in the light theme it
  shares the partial color's lightness.
- Stylesheet tests compute the contrast of the listed pairs from both token blocks, so a later palette change that
  brings two of them closer fails the build.
