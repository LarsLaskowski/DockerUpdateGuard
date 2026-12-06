# 0095: Fonts are preloaded under the plain address the stylesheet loads them from

- **Status:** Proposed
- **Date:** 2026-12-06
- **Area:** Web UI
- **Source:** Issue #640
- **Supersedes:** —

## Context

`App.razor` preloaded both self-hosted fonts through `@Assets[…]`, which resolves to the fingerprinted endpoint
(`fonts/InterVariable.<hash>.woff2`), while the `@font-face` rules of `app.css` load the plain address
(`url("fonts/InterVariable.woff2")`): the build does not rewrite `url()` inside the stylesheet. A preload is used only
for a request of the same address, so the browser fetched each font twice on a cold load and warned that the preloaded
copy was not used. `<base href="/">` and the stylesheet at the root of `wwwroot` make a relative `fonts/…` address
resolve to the same URL from the document and from the stylesheet.

## Options considered

1. **Preload the plain address the `@font-face` rule names (chosen)** — one attribute per font, the stylesheet stays
   the single home of the font declarations; the font responses carry the plain endpoint's revalidating cache header
   instead of the fingerprinted endpoint's immutable one.
2. **Move the `@font-face` rules into an inline `<style>` of `App.razor` with `@Assets[…]` addresses** — immutable
   caching, but the font declarations leave the stylesheet for the markup, and every later font change touches both.
3. **Load the fonts through a separate fingerprinted stylesheet** — the stylesheet's own address gets a hash, the
   `url()` inside it does not, so the mismatch stays.
4. **Drop the preloads** — each font is fetched once, but only once the stylesheet is parsed, so the fallback font
   shows longer on every cold load.

## Decision

Each font `App.razor` preloads is named by the same relative address its `@font-face` rule loads, without `@Assets`,
so the browser requests every font file once per cold load ([Web UI](../areas/web-ui.md#light-and-dark-mode)).

## Consequences

The font files are revalidated after an hour instead of being cached as immutable; the answer is a small `304` while
the file is unchanged. A test compares every preload address with the `@font-face` addresses, so a font added to one
place only fails the build's tests. Hosting the application under a path base would need both addresses to change,
since `<base href="/">` is what makes them equal.