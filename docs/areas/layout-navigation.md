# Layout and navigation

## Scope

The frame every page shares: the sticky header, the brand link, the navigation row and the drawer with their keyboard
focus and accessible names, and the version line. Users rely on it to move between pages with a pointer or the
keyboard and with a screen reader; it shows no page content of its own.

## Behavior

### Layout

- All pages share one layout: a sticky header (the shield mark and product name as a link to the Dashboard, the
  navigation and the dark-mode toggle) above the page content, which is at most 1280 px wide plus 32 px side padding
  (16 px below 960 px, 12 px below 600 px). The page header's breadcrumb, title and description break a long word
  anywhere rather than widen the page. From a window width of 1360 px the navigation is a row in the header; below
  it the row gives way to a menu button that opens a drawer over the content, closed whenever a page loads, closed again
  by an entry, Escape, a click outside or a window widened to 1360 px
  ([decision 0081](../decisions/0081-the-navigation-row-shows-from-1360-px-and-a-drawer-below.md)).
- The brand link's accessible name is "DockerUpdateGuard" at every window width; the shield mark beside the visible
  text is hidden from assistive technology and adds nothing to the name.
- The header shows the 26 px shield and the product name at 16 px, the navigation links 4 px apart and the dark-mode
  toggle as a 44 px square button with a hairline frame; below 400 px the product name is hidden and the shield stays.
- Anything that scrolls into view, such as an element that takes the keyboard focus, is placed clear of the sticky
  header: the page keeps a scroll padding at the top equal to the header's height of 61 px.

### Navigation

- The navigation lists Dashboard, My Images, Observed Images, Runtime Containers, Docker Instances, Base Images,
  Vulnerabilities and Scan History, the same in the row and in the drawer; the entry of the open page (a list page, a
  page below it, or either with a query string) is marked as the current page. *My Images* is listed only when both
  `DockerUpdateGuard:DockerHub:UserName` and `DockerUpdateGuard:DockerHub:Pat` are set; *Base Images* only when at least
  one shared base image exists. Both conditions are evaluated once per page load. The pages stay reachable by their
  routes either way. When the check for shared base images fails, *Base Images* is hidden.

### Drawer and keyboard

- The menu button states whether the drawer is open (`aria-expanded` `true` or `false`) and names the drawer it
  controls.
- Opening the drawer with the menu button moves the keyboard focus to the drawer's first entry, Dashboard, once the
  drawer is visible. Escape closes the open drawer and moves the focus to the menu button, once the header is usable
  again. Closing it any other way (an entry, a click outside, a window widened to 1360 px) moves no focus.
- While the drawer is open, the header and the page content are not reachable: Tab and Shift+Tab stay within the
  drawer's entries and neither the header's controls, which the drawer and its overlay cover, nor the page content take
  the focus. Escape, an entry or a click outside the drawer closes it and makes both reachable again; the menu button
  cannot close it from the keyboard
  ([decision 0090](../decisions/0090-the-open-drawer-makes-the-page-content-inert-and-moves-focus-in-and-out-itself.md)).
- A window width report of 1360 px or more while the drawer is closed changes nothing on the page.

### Version line

- The version line `DockerUpdateGuard <version>` ends every page and the drawer: `DockerUpdateGuard:DisplayVersion`
  when set, otherwise the version of the running build, otherwise "unknown".

## Limits and errors

The layout shows no error of its own and rejects no input. A navigation condition that cannot be evaluated hides its
entry (*Base Images*) as stated under *Navigation*.

## Related decisions

- [0081](../decisions/0081-the-navigation-row-shows-from-1360-px-and-a-drawer-below.md) — The navigation row shows from
  1360 px, and a drawer below.
- [0090](../decisions/0090-the-open-drawer-makes-the-page-content-inert-and-moves-focus-in-and-out-itself.md) — The open
  drawer makes the header and page content inert and moves focus in and out itself.

## Not here

- Dark and light mode, shared display and the pages' routes, actions and errors in [Web UI](web-ui.md).
- The layout and contents of the list pages in [List pages](list-pages.md) and of the detail pages in
  [Detail pages](detail-pages.md).
