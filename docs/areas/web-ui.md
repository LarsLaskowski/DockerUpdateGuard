# Web UI

## Scope

The browser interface of DockerUpdateGuard: its pages and routes, what each page shows, which actions a user can
start from it, how open pages pick up changes, the error and not-found pages, and light/dark mode. Users rely on it
to read the state the other areas compute and to start manual scans; it computes no findings of its own.

## Behavior

### General

- The UI is a server-rendered web application. Every page is rendered on the server first and then stays
  interactive over a persistent connection to the server; there is no client-side application logic beyond that
  connection. Data loaded for the first render is reused when the page becomes interactive, not loaded twice.
- There is no sign-in. Everyone who can reach the application can see every page and start every action
  ([Hosting and configuration](hosting.md) owns the security posture).
- The shared layout (the sticky header, the navigation row and drawer, the version line) is specified in
  [Layout and navigation](layout-navigation.md).
- When the first load of the Dashboard, My Images, Observed Images, Runtime Containers, Docker Instances, Base Images,
  Vulnerabilities or Scan History page fails, the page shows an error alert in place of its loading skeleton
  (on Observed Images inside the *Manual images* section, the registration form stays usable) until a later load
  succeeds. A page whose load needs two answers (My Images, Docker Instances, Scan History) shows no data when
  either fails. A reload that fails after a successful load keeps what is shown.
- Timestamps are shown in UTC as `yyyy-MM-dd HH:mm UTC`, the same for every browser and independent of the time zone and
  culture of the server process.
- While a page loads its data it shows placeholder skeletons; a list without data shows an explanatory empty state. A
  detail page (Docker instance, own image, observed image, runtime container) whose record does not exist shows a
  not-found note with a link back to its list instead, and keeps its route. When the page gets another route
  identifier, it clears its detail, its not-found note and its load error at once and shows the loading skeleton until
  the new load ends, also when the first render reused the prerendered record; a record or not-found answer that
  arrives for another route than the current one is dropped, and the outcome (failure or success) of a load started
  before the latest route change is dropped also when the page has since returned to that load's route, so the
  current route's skeleton, detail, not-found note or alert stays; a failed load of an earlier route is still logged. The
  runtime container page also clears its action section and the outcome or error of an action, and drops an
  availability answer that arrives for an earlier route. A re-render with the same route identifier keeps the shown
  record until its reload completes.

### Shared display

- The shared components show a status as a chip in the tone of its text, compared ignoring letter case: green for
  `Succeeded`, `Up to date` and `No findings`; orange for `Partial`, `Requested`, `Update available`, `Paused` and `Restarting`;
  red for `Failed`; blue for `Running` and `Manual review required`; every other text, an unknown, empty or missing
  one included, is neutral. A status chip takes its colors from the theme's chip color pairs; the scan status
  indicator shows a dot in the tone's color beside the status text, which alone carries the meaning.
- The status of a vulnerability assessment, `Findings detected`, takes the tone of its highest severity with at least
  one finding (critical, high, medium or low); without a counted known severity it is low. Any other status ignores
  the severities, so `Failed` stays red. A severity chip uses the tone of its own severity; an unknown one is low.
- The vulnerability cell of the runtime container, My Images and Observed Images lists is described in [List pages](list-pages.md#vulnerability-cell).
- The severity bar shows the active findings as segments in the order critical, high, medium, low, each as wide as
  its count and at least 4 px; findings of an unknown severity count as low. A legend lists the counts, each entry
  starting with a small swatch in the color of its severity, and the bar is announced as `Severity distribution: ...`.
  Without findings nothing is shown.
- Tables use a sentence-case head with hairlines, hairline rows, tabular figures and a subtle hovered row. Every table
  switches to cards at the same width (MudBlazor's small breakpoint): up to 960 px each row is a bordered card with
  the large radius, its labels stand at the card's start edge and the lines of a multi-line cell below the label, and a long value in a card, such as an image reference or a
  package name, breaks anywhere instead of widening the page. A table inside a panel draws no frame of its own, only
  the one hairline above and one below its head. In a flush panel, content other than the table (a filter row, an
  empty state) stands 20 px in from the panel's border at every width, and up to 960 px the cards do too.
- Links to a list or detail page, in tables, breadcrumbs and detail panels, are semibold in the theme's link color
  (`--dug-link`); the `Own image · …` line under a container is a link in the muted text color. Each such link sets
  MudBlazor's `Default` color, so its project class decides the color. The `Back to …` and `Open own image` links take
  the theme's primary color.
- Buttons are not uppercase. Every button, field, select and switch, and every dashboard panel footer link, is at least
  44 px high in its hit area. Field labels read 13 px at weight 500, resting and raised above a focused or filled field.
  Other links, such as the `Back to …` link of a detail page's not-found panel, are sized by
  their text. Error and disabled buttons keep MudBlazor's colors. The per-image rescan button is announced as `Rescan vulnerabilities`.
- On keyboard focus the header links, buttons, the pager's page size select and the dashboard's rows, panel footer
  links and inventory cells draw a 2 px outline in the primary color, 2 px off the element; the dashboard elements
  also keep their background or underline.

### Pages and routes

| Route | Page | Shows |
| --- | --- | --- |
| `/` | Dashboard | What needs attention: a headline sentence with the counts, the containers with an available update, the advisories of running containers, the own images with a base runtime warning, the last 10 scans and a strip of inventory counts; a configuration hint for vulnerability scanning (see [Dashboard](#dashboard)) |
| `/my-images` | My Images | [List pages](list-pages.md#my-images) |
| `/my-images/{id}` | My Image details | [Detail pages](detail-pages.md#image-detail-pages) |
| `/observed-images` | Observed Images | [List pages](list-pages.md#observed-images) |
| `/observed-images/{id}` | Observed Image detail | [Detail pages](detail-pages.md#image-detail-pages) |
| `/runtime-containers` | Runtime Containers | A panel `Container inventory` with the meta text `{n} containers on {m} Docker instances`; seven columns: container (name, tag with the version an alias resolves to, link to the own image), instance, CPU, memory and network usage with a trend of up to the 12 latest samples, update state with the available version, and vulnerabilities (chip, count line, last check, rescan, base image warning); [0082](../decisions/0082-the-runtime-container-list-names-the-highest-active-severity-and-keeps-a-failed-checks-status-beside-it.md) |
| `/runtime-containers/{instanceId}/{containerId}` | Runtime Container detail | One container, laid out as [Detail pages](detail-pages.md) describes; with Portainer enabled for its Docker instance, a *Container actions* panel with the 20 most recent action runs of the container |
| `/docker-instances` | Docker Instances | [List pages](list-pages.md#docker-instances) |
| `/docker-instances/{id}` | Docker Instance detail | [Detail pages](detail-pages.md#docker-instance-detail) |
| `/base-images` | Base Images | [List pages](list-pages.md#base-images) |
| `/vulnerabilities` | Vulnerabilities | Active advisories across all images, one row per advisory, with severity and CVSS score, affected packages, fixed versions, number of affected images and running containers; a row expands to the affected images; a severity bar of all advisories ([List pages](list-pages.md)) |
| `/scan-history` | Scan History | [List pages](list-pages.md#scan-history) |
| `/error` | Error | "Unexpected error" — the request could not be completed; [Detail pages](detail-pages.md#error-and-not-found-pages) |
| `/not-found` | Not found | "Page not found" with a link back to the dashboard; [Detail pages](detail-pages.md#error-and-not-found-pages) |

- Detail routes accept only identifiers in GUID format (the container identifier of the runtime container route is
  free text); any other path renders the not-found page.
- Resource usage histories on detail pages show up to the 48 most recent samples of the last 24 hours.
- Which values the pages show and how they are computed (update state, recommended tag, vulnerability status,
  derived runtime, base image chain, resource values) is owned by the feature areas listed under *Not here*.

### Actions

| Action | Where | Effect |
| --- | --- | --- |
| Register and scan | Observed Images | Registers an image from name (trimmed), image reference and optional description ([Image catalog](image-catalog.md)), scans it immediately as a manual observed-image scan and opens its detail page |
| Check image updates | Runtime Containers | Runs a manual runtime container scan of all enabled Docker instances |
| Refresh vulnerabilities | Scan History, shown only when vulnerability scanning is enabled | Runs a manual vulnerability refresh of all live images; the page also shows when the next scheduled refresh is expected |
| Rescan (per image) | Observed Images, My Images, Runtime Containers, and the Runtime Container, My Image and Observed Image detail pages (text button `Rescan`, without its own last-check line) | Runs a manual vulnerability refresh of that one image version; with it the time of the last check or "Never scanned"; the button is announced as `Rescan vulnerabilities` |
| Select / Clear selection | Runtime Container detail | Stores or removes a manual tag preference for that container ([Update detection](update-detection.md)); it does not change or redeploy the container |
| Disable / Enable / Delete / Restore | Image lists and detail pages | [Image catalog](image-catalog.md#observed-images), [List pages](list-pages.md#status-column) |
| Start / Stop / Restart | Runtime Container detail, *Container actions* section | Starts, stops or restarts that container through Portainer after a confirmation, and records the action as an action run ([Container actions](container-actions.md)) |

- Every action runs while the user waits: its button is disabled and shows progress (not state buttons) until the action has finished,
  and the page then reloads its data. Starting the same action twice from one page is not possible while it runs.
- Manual scans are recorded as scan runs with trigger `Manual` ([Scan engine](scan-engine.md)).
- The per-image rescan is offered even when vulnerability scanning is disabled; it then completes without doing
  anything and records no run.
- Name and image reference are required for a registration; the form reports a missing value, a name longer than
  200 characters or a reference part longer than its stored limit before anything is sent, at the field and in the
  form's validation summary. A registration rejected because the reference is already tracked as an own image shows
  `Registration failed: This image is already tracked as own image '<name>'.` with an `Open own image` link to
  `/my-images/{id}` and starts no scan; no other failure shows that link.
- The expected time of the next scheduled vulnerability refresh is an estimate: the start of the most recent
  vulnerability run of any trigger plus `VulnerabilityRefreshIntervalMinutes`, or "shortly (no run recorded yet)".
- The UI offers no redeploy of stacks or update of services
  ([#474](https://github.com/LarsLaskowski/DockerUpdateGuard/issues/474)) and no way to edit configuration.

### Container actions section

- The runtime container detail page shows a *Container actions* panel, the first of the main column ([Detail pages](detail-pages.md)), when
  [Container actions](container-actions.md#container-availability) says it is shown. The page asks only once it is
  interactive, never while the server renders it first (the check contacts Portainer), and again when the route
  changes to another container; until the answer arrives, and for a Docker instance that is disabled or has Portainer
  disabled, no section appears. If the question itself fails, the section stays hidden and the failure is logged as
  user action `LoadContainerActions`.
- The section holds, in this order:
  1. the panel title `Container actions` with the description `Start, stop or restart this container through Portainer.
     Every action asks for confirmation and is recorded.` as a muted line;
  2. the note `Runtime status as of the last runtime scan (<time>); an action does not update it. Run "Check image
     updates" on Runtime Containers to refresh it.`;
  3. either one alert with the availability message (informational for a container that is not in the latest runtime
     scan or has an action in progress, a warning when Portainer cannot be used), `No actions are available for this
     container.` for a container without offered actions, or the offered buttons: Start (filled), Stop and Restart
     (outlined, in the error color);
  4. after an action, an alert with its outcome message: green for *succeeded*, red otherwise;
  5. the heading `Action history` and the 20 most recent action runs of the container in this Docker instance, newest
     first, with Action (`Start`, `Stop`, `Restart`, `Redeploy stack` or `Update service`), Status (chip:
     *succeeded* green, *failed* red, *running* blue, *requested* orange, *cancelled* neutral), Requested (any
     `by {requester}` below), Completed (`—` while not completed) and Message; with none, `No container actions yet.`.
- A click on an action button opens a confirmation dialog titled `<Action> container?` that says `<Action> container
  '<container name>' on Docker instance '<instance name>' through Portainer environment <id>.`, `<id>` being the
  environment the capability check used. Stop adds `The container stops and stays stopped until it is started again.`
  and Restart `The container is unavailable while it restarts.`; for the application's own container a warning adds
  `This is DockerUpdateGuard's own container: the application <stops|restarts> and this page loses its connection.`
  The buttons are `Cancel` and the action; the confirm button of Stop and Restart is styled as destructive. Cancel and
  closing the dialog send and record nothing; no route, query string or page load starts an action.
- After the confirmation every action button of the container is disabled and the confirmed one shows progress. When
  the action has ended, the page shows the outcome, reloads its data (so the history's newest row is this run, though
  the runtime status stays that of the last runtime scan) and asks for the availability again. Closing the browser
  does not stop the action.
- A confirmation given after the page moved to another container sends and records nothing. While an action of the
  earlier container still runs, the new container's buttons are disabled and none shows progress. The outcome or
  failure of an action, confirmation or tag selection that ends after such a move is not shown (an action's run is in
  its container's history).
- Messages of Portainer or the action are rendered HTML-encoded.

### Refresh without reload

- After a manual scan, registration, rescan or state action finishes, every open dashboard in every browser
  session connected to the same application process reloads its data without a page reload.
- Scheduled background runs do not send this signal: their results become visible when a page is opened or
  navigated to again. No page polls the server.

### Dashboard

The page `/` opens with the headline sentence `{updates}, {runtime warnings} and {vulnerabilities} need attention.`:
only the parts with a count above 0 appear, joined with `, ` and ` and `, and `needs` stands for a single part of count
1. The parts are colored (updates and runtime warnings orange, vulnerabilities red), the rest of the sentence is not;
with no count at all the headline reads `Everything is up to date.`. Below it the sub line
`{n} protected assets on {m} Docker instances · last activity {time}` sums enabled manual and own images and current
containers, and shows the start of the newest recorded scan run in UTC (`no scans yet` without one); a single asset or
instance uses the singular. The vulnerability configuration hint follows.

Each count is the number of the entries it counts, not of findings:

| Panel | Counts | Listed | Order | Footer |
| ----- | ------ | ------ | ----- | ------ |
| Updates available | Current containers with the update state `Update available` | 5 | Container name, instance name, container id | `{n} more in Runtime Containers`, else `Open Runtime Containers` |
| Vulnerabilities | Distinct active advisories that affect at least one current container; the severity bar counts the same advisories | 4 | Severity, CVSS score (none last), affected containers, advisory id | `{n} more in Vulnerabilities`, else `Open Vulnerabilities` |
| Own base runtime warnings | Enabled own images with a base runtime alert | 5 | Name | `{n} more in My Images` when more exist, else none |
| Last 10 scans | The ten newest scan runs | 10 | Newest first | `Open scan history` |

A panel without an entry shows no count and its empty text (`No updates available.`, `No vulnerabilities in running
containers.` without the bar, `No runtime warnings.`). The *Own base runtime warnings* panel is hidden when no Docker Hub
account is configured and no warning exists. An update row shows the container name, the instance name, and the current
tag (with the resolved version of an alias such as `latest (1.25.3)`) followed by `→` and the available tag when one is
known; it opens the container's detail page. A vulnerability row shows the affected packages (the advisory id when it
names none; with packages, a screen reader hears them followed by `, {advisory id}`), the severity chip and `Fixed in
{versions}` or `No fix available`, then `{n} running containers`; the severity, score, packages and fixed versions come from all active
findings of the advisory, as the Vulnerabilities page shows them, and a row opens `/vulnerabilities`. A warning row shows
the image name and the alert summary and opens the image's detail page. Texts from Docker, registries and scanners are
shown as text.

With no update, no runtime warning and no vulnerability the three panels give way to one `Nothing to do` panel with
`No updates available, no own base runtime warnings and no vulnerabilities in running containers.`, followed by *Last 10
scans*, both over the full width. Otherwise the panels stand in three equal columns while each is at least 300 px wide and stack below that in the order Updates available,
Vulnerabilities, Own base runtime warnings, Last 10 scans.

*Last 10 scans* draws one segment per run, colored by status, with the tooltip `{type} · {target} · {status} · {start}`
(the target and its separator left out when the run has none). The strip is a list named by the counts
(`8 succeeded, 1 partial, 1 failed`) with one item per run, newest first; each item holds the tooltip text as visually
hidden text, so the status does not rest on the color. A pending run is drawn as an outline in its own color, a running
run keeps the primary fill with an inner ring of the panel color; below the strip the same counts above 0 stand in the order succeeded, running, pending,
partial, failed joined with ` · `, the failed count emphasized. When one of the runs is `Failed` or `Partial` and has an
error message, a line `{target} · {message}` names the newest such run, the message as stored. Without a run the panel
shows `No scans have been recorded yet.` and no strip. The inventory strip below shows `My Images` (only with a Docker
Hub account), `Observed Images`, `Runtime Containers`, `Docker Instances` and `Base Images` (only above 0), each with its
figure and a link to its page. While the data loads, skeletons in the shape of the headline, three panels and the strip
stand in.

### Vulnerability configuration hint

The dashboard shows at most one hint about vulnerability scanning:

- scanning disabled: how to enable it (`DockerUpdateGuard:Vulnerabilities:Enabled` and a provider);
- Docker Scout not configured: set `DockerUpdateGuard:DockerHub:UserName` and `DockerUpdateGuard:DockerHub:Pat`.

When the hint applies is owned by [Vulnerabilities](vulnerabilities.md). The hint names configuration keys only,
never their values.

### Light and dark mode

- The UI has a light and a dark theme, switched with the toggle in the header.
- The choice is remembered per browser in encrypted browser storage. Without a stored choice the theme follows the
  operating system's color-scheme preference, determined after the first render; the server-rendered first paint
  is always light.
- If the browser storage cannot be read or written, the toggle still works for the session and the choice is not
  remembered.
- Users who ask their system for reduced motion get (practically) no transitions or animations.
- Both themes are flat and come from one set of design values with a light and a dark variant: opaque surfaces
  with a 1 px hairline border, no blur, gradient or drop shadow (including the shadows MudBlazor draws under tables,
  the drawer and filled buttons), and no lift, scaling or shadow when a card, link or button is hovered or pressed.
  Menus, popovers (tooltips excepted) and dialogs are separated from the content by a hairline border; dialogs and snackbars also keep the drop shadow MudBlazor's own stylesheet gives them.
- In the dark theme the dark values apply to the whole document, so menus, popovers and dialogs are dark too; the browser also draws its own controls (a native select's option
  list, scrollbars) in its dark scheme.
- Text and status labels keep a contrast of at least 4.5:1 against their background in both themes; filled
  buttons and MudBlazor status chips of the dark theme draw their label in the dark page color; the shared
  status chips take theirs from the tone's chip color pair.
- Colors that tell values apart differ in contrast, not only in hue: in both themes the neighbors of the severity
  segments (critical, high, medium, low), of the scan statuses (succeeded, partial, failed) and of the two network
  lines differ by at least 1.5:1, and every segment and line reaches 3:1 against the panel surface; the contrast against
  the surface falls from critical over high and medium to low. The running segment is not part of the rule (it keeps the
  primary color, see *Last 10 scans*).
- Text is set in Inter; page titles, entity names, the figures of the dashboard's inventory strip, its panel counts and the product name
  are set in Space Grotesk. Both fonts and the styles are served by the application itself; the browser loads
  nothing from another host for them and requests each font file once per page load, and until a font has loaded the text shows in a fallback font.

### Secrets

- The UI never shows configured secrets: the Docker Hub token, Portainer credentials and token and the database
  connection string are neither displayed nor sent to the browser. Pages show only whether an integration is
  configured, and the Docker Hub user name as the title of the My Images list.
- Docker instance endpoints are shown with the user info of their URL replaced by `***`
  (`https://***@docker.example:2376/`), also for rows stored before the masking existed.

## Limits and errors

- An unhandled error during a request outside the Development environment renders the `/error` page; an unknown
  route or an HTTP error status renders the `/not-found` page. The HTTP-level handling is owned by
  [Hosting and configuration](hosting.md).
- An error in a user action is shown as an error message on the page that started it (for the per-image rescan, next
  to its button); the page stays usable and the action can be started again. The message names the action and a
  fixed reason (`Vulnerability rescan failed: connection failed`), never the error's own text. The reasons are those
  of [Integration failures](integration-failures.md#fixed-failure-reasons); an application-composed message (the rejected image
  reference, name or already tracked own image of [Image catalog](image-catalog.md)) is passed on. The prefix names the user action, not the step that
  failed: a later step of the same action (the scan after a registration, the reload after a save) can fail after the
  earlier step succeeded. When the list reload after a failed registration fails as well, the registration's message stays, the
  list keeps what it showed, and the reload error is logged as a second `RegisterObservedImage` entry. The error is logged as an error with event ID 4000 (`User action <action> failed`) and the
  exception.

  | Action | Prefix | Logged action |
  | --- | --- | --- |
  | Rescan (per image) | `Vulnerability rescan failed` | `VulnerabilityRescan` |
  | Check image updates | `Update check failed` | `UpdateCheck` |
  | Select | `Saving the tag selection failed` | `SaveTagSelection` |
  | Clear selection | `Clearing the tag selection failed` | `ClearTagSelection` |
  | Start / Stop / Restart | `Container action failed` | `ContainerAction` |
  | Register and scan | `Registration failed` | `RegisterObservedImage` |
  | Disable / Enable / Delete / Restore | `<verb> the image failed` | `{action}ObservedImage` |
  | Refresh vulnerabilities | `Vulnerability refresh failed` | `VulnerabilityRefresh` |

  An action that Portainer or a check rejects is not a page error but an outcome: its message is shown in the outcome
  alert and stored in the run ([Container actions](container-actions.md#actions)). `Container action failed` appears
  when the action service itself raises an error, for example an invalid configuration or a run that cannot be
  written, and then no action was sent; or when the page's reload after an action fails, and then the outcome alert
  shows what became of the action.

- A failed first load of a list page or the dashboard shows one error alert `<prefix>: <reason>` with the fixed
  reason in place of the skeleton, no empty-state note and no rows, and is logged like a user action (event ID
  4000). A later failed reload is logged and shows nothing, except after a [state action](list-pages.md#status-column). The layout's load is logged the same
  way and shows no text: `LoadNavigation` (the *Base Images* entry).

  | Page load | Prefix | Logged action |
  | --- | --- | --- |
  | Dashboard | `Loading the dashboard failed` | `LoadDashboard` |
  | My Images | `Loading the images failed` | `LoadMyImages` |
  | Observed Images | `Loading the observed images failed` | `LoadObservedImages` |
  | Runtime Containers | `Loading the containers failed` | `LoadRuntimeContainers` |
  | Docker Instances | `Loading the Docker instances failed` | `LoadDockerInstances` |
  | Base Images | `Loading the shared base images failed` | `LoadSharedBaseImages` |
  | Vulnerabilities | `Loading the vulnerabilities failed` | `LoadVulnerabilities` |
  | Scan History | `Loading the scan history failed` | `LoadScanHistory` |

- A failed load of a detail page shows one error alert `<prefix>: <reason>` with the fixed reason, no detail data and
  no not-found note, and is logged like a user action (event ID 4000). The reload after a runtime container action
  keeps the action's prefix; a reload without a record shows the not-found note.

  | Page load | Prefix | Logged action |
  | --- | --- | --- |
  | Docker instance detail | `Loading the Docker instance failed` | `LoadDockerInstanceDetail` |
  | Own image detail | `Loading the image failed` | `LoadMyImageDetail` |
  | Observed image detail | `Loading the observed image failed` | `LoadObservedImageDetail` |
  | Runtime container detail | `Loading the container failed` | `LoadRuntimeContainerDetail` |

- Error messages of scan runs are shown as stored ([Scan engine](scan-engine.md)) in the dashboard, the scan history,
  the latest-scan columns and the image detail pages (runtime container detail: the
  container's own update assessment messages). Alert texts break anywhere.
- If the connection to the server is lost, the page stops being interactive until the browser reconnects or the page
  is reloaded.
- Lists are not paged except the Vulnerabilities page ([List pages](list-pages.md)) and the vulnerability findings tables of the detail
  pages (25 rows per page, page sizes 25, 50 and 100, a pager above 25 findings); all other lists show every item or the fixed number stated
  above.

## Related decisions

- [0005](../decisions/0005-urls-are-output-with-user-info-masked.md) — URLs are output with their user info masked.
- [0009](../decisions/0009-integration-results-carry-fixed-failure-reasons.md) — Failure messages carry fixed reasons,
  also on the pages.
- [0058](../decisions/0058-timestamps-are-shown-in-utc-with-an-explicit-suffix.md) — Timestamps are shown in UTC with an
  explicit suffix.
- [0059](../decisions/0059-a-detail-page-shows-a-missing-record-or-a-failed-load-inline.md) — A detail page shows a
  missing record or a failed load inline.
- [0060](../decisions/0060-a-detail-page-acts-only-on-the-state-of-its-current-route.md) — A detail page
  acts only on the state of its current route.
- [0077](../decisions/0077-the-dark-theme-tokens-apply-to-the-whole-document-while-the-layout-is-dark.md) — The dark
  theme's tokens apply to the whole document while the layout is dark.
- [0078](../decisions/0078-mudblazor-elevation-shadows-are-switched-off-in-the-theme.md) — MudBlazor elevation
  shadows are switched off in the theme.
- [0093](../decisions/0093-links-styled-by-a-project-class-set-mudblazors-default-color.md) — Links styled by a
  project class set MudBlazor's default color.
- [0094](../decisions/0094-raised-field-labels-are-sized-against-mudblazors-scale-to-read-13-px.md) — Raised field
  labels are sized against MudBlazor's scale to read 13 px.
- [0095](../decisions/0095-fonts-are-preloaded-under-the-plain-address-the-stylesheet-loads-them-from.md) — Fonts are
  preloaded under the plain address the stylesheet loads them from.
- [0079](../decisions/0079-statuses-map-to-tones-in-one-mapping-beside-the-chip-colors-of-unconverted-pages.md) — Statuses
  map to tones in one mapping.
- [0080](../decisions/0080-the-dashboard-counts-the-containers-advisories-and-own-images-it-lists.md) — The dashboard
  counts the containers, advisories and own images it lists.
- [0083](../decisions/0083-resource-histories-are-drawn-as-svg-sparklines-from-one-shared-path-builder.md) — Resource
  histories share one path builder.
- [0087](../decisions/0087-colors-told-apart-differ-in-contrast-and-never-carry-the-meaning-alone.md) — Colors told
  apart differ in contrast, and never carry the meaning alone.
- [0097](../decisions/0097-the-dashboards-advisory-lookup-gets-no-index.md) — The dashboard's advisory lookup gets no
  index.

## Not here

- Shared layout, navigation and version line: [Layout and navigation](layout-navigation.md).
- Page layouts: [List pages](list-pages.md), [Detail pages](detail-pages.md).
- How update states, recommended tags, tag candidates and manual tag preferences are evaluated in
  [Update detection](update-detection.md).
- Image registration rules and reference formats in [Image catalog](image-catalog.md).
- Base image chains, shared base images and derived runtime hints in [Base images](base-images.md).
- Vulnerability status, severities, fix status and the configuration hint rules in
  [Vulnerabilities](vulnerabilities.md).
- Container discovery and resource values in [Docker instances](docker-instances.md).
- Scan runs, schedules and retention in [Scan engine](scan-engine.md).
- Container actions through Portainer in [Container actions](container-actions.md).
- Error and status-code middleware, HTTPS and the missing authentication in
  [Hosting and configuration](hosting.md).
