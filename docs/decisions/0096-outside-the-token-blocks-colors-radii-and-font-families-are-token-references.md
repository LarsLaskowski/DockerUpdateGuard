# 0096: Outside the token blocks, colors, radii and font families are token references

- **Status:** Accepted
- **Date:** 2026-12-06
- **Area:** Web UI
- **Source:** Issue #640
- **Supersedes:** —

## Context

`docs/ARCHITECTURE.md` (§9) said that every rule of `app.css` outside the two token blocks uses tokens only, but a
test enforced it for colors alone: the stylesheet held a literal `4px` radius beside an equal `--dug-radius-sm`, `3px`
and `2px` radii, and the monospace font stack twice. Sizes and spacing (`font-size: 28px`, gaps, paddings) are literal
throughout and have no token scale.

## Options considered

1. **Make radii and font families token references, test the three kinds and state exactly them (chosen)** — closes
   the gap the stylesheet actually had with two new tokens (`--dug-radius-xs`, `--dug-font-mono`); sizes and spacing
   stay literal and are said to be.
2. **Reword the statement to colors only** — no stylesheet change, but leaves a literal next to an equal token and a
   duplicated font stack that can drift apart.
3. **Introduce tokens for font sizes and spacing too** — the whole statement would hold, but it needs a size and
   spacing scale the design does not define, and touches most rules of the stylesheet.

## Decision

Outside the `:root` and dark token blocks and the `@font-face` rules, every color (other than a keyword such as
`transparent`, `currentColor` or `inherit`), every border radius (other than `0` and `50%`) and every font family
(other than `inherit`) in `app.css` is a `var(--dug-*)` reference; sizes and spacing are literal values ([`ARCHITECTURE.md`](../ARCHITECTURE.md), §9).

## Consequences

A new radius or font stack needs a token first; the `6px` meter keeps its look with `--dug-radius-sm`, because a
browser scales radii larger than half the box down to fit it. Tests read the stylesheet's rules for the three kinds,
so a literal of one of them fails the tests; a literal size does not.