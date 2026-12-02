# 0085: The two image detail pages render one shared view and keep their own routes

- **Status:** Accepted
- **Date:** 2026-12-02
- **Area:** Detail pages
- **Source:** Issue #459
- **Supersedes:** —

## Context

`/my-images/{id}` and `/observed-images/{id}` both show one observed image from the same view model. After the flat
refresh (#450) their layout is the same: header, *Details* column, main column of panels. They differ in tab title,
breadcrumb, not-found text, load-failure prefix and logged action, persisted state key, the source chip, and the
conditions of three panels. Today each page carries its own full copy of the markup, and the two copies had already
drifted (a different panel order, a source chip on one page only).

## Options considered

1. **One shared view component for the loaded page, two thin route pages (chosen)** — each page keeps its route,
   tab title, load state, persisted state and not-found and failure states; the view gets the detail and which page
   it serves, and decides the breadcrumb, source chip and panel conditions in one place.
2. **One page component with both `@page` routes** — one file, but tab title, persisted state key, load messages and
   logged actions would branch on the matched route, and the existing per-page persistent-state and load tests would
   merge.
3. **Two pages sharing per-panel components only (the issue's proposal)** — the routes stay as they are, but the header
   and the panel conditions stay in two copies, the drift the refresh removes, and the quality gate's duplication
   condition on new code reports the repeated markup.

## Decision

Both image detail pages render their loaded state through one shared view component in `Components/Common`, told
which page it serves; the routes, tab titles, persisted state, and the loading, not-found and failure states stay in
the two pages. What the view shows on each page is stated in [Detail pages](../areas/detail-pages.md).

## Consequences

- A change to the image detail layout is made once and reaches both pages.
- The view knows the differences of the two pages (breadcrumb, source chip, panel conditions, empty texts); a third
  image page would add a case there.
- The update findings, base image chain and scan history tables become shared components that the Runtime Container
  detail page uses too.
