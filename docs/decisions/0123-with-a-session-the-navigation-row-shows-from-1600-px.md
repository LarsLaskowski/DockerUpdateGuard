# 0123: With a session, the navigation row shows from 1600 px

- **Status:** Accepted
- **Date:** 2026-12-26
- **Area:** Layout and navigation
- **Source:** Issue #751
- **Supersedes:** 0081 (amends only its breakpoint, and only while a user is signed in; its decision stands)

## Context

A signed-in user's name and "Sign out" stand in the navigation row and in the drawer. The row's eight entries leave about
30 px at 1360 px, and the header's content is at most 1280 px wide, so not even an icon fits beside them at any width.

## Options considered

1. **Row and a wider header from 1600 px while signed in, drawer below** — nothing is squeezed; windows between 1360 and
   1599 px show the menu button once sign-in is enabled.
2. **Smaller gaps and link padding from 1360 px** — wins about 100 px, too little for a name and a button.
3. **A second header line for the user** — covers more content at every width.
4. **A user icon with a menu** — does not fit at 1360 px either, and hides the name.

## Decision

While a user is signed in, the header's content may be 1520 px wide and the row shows from 1600 px; without a session
0081 applies unchanged. The name is cut at 140 px. The values are in
[Layout and navigation](../areas/layout-navigation.md).

## Consequences

The layout has two breakpoints, in the stylesheet and in the code that closes an open drawer; a ninth entry needs both
measured again.
