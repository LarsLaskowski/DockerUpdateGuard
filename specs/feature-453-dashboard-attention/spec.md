# Spec: Dashboard that lists what needs attention

Source: Issue #453 (part of #450)
Status: Approved by Lead

## Problem

The dashboard (`/`) answers "how many" but not "which": a hero panel, eight metric cards, *Update pressure* and
*Coverage snapshot* repeat the same counters, and a user who reads "7 update findings" has to open another page to
learn which containers are meant. The table of the ten most recent scans takes the most room although it matters
only when a run failed. Users need to see at a glance which containers, advisories and own images need attention,
and whether a recent scan failed.

## Scenarios

The visual values (fonts, sizes, colors, tokens, gaps, paddings, panel widths) are those of the issue's *Scope*
(sections 1–5) and the mockups linked there; the spec does not repeat them. "Running containers" are the current
containers of [Docker instances](../../docs/areas/docker-instances.md) — the set the Runtime Containers page lists.

- S1: Given running containers with the update state `Update available`, advisories affecting running containers
  and own images with a base runtime alert, when the user opens `/`, then the page shows top to bottom: the headline
  `7 updates, 2 runtime warnings and 31 vulnerabilities need attention.` (only the three parts colored), the sub
  line `43 protected assets on 2 Docker instances · last activity 2026-11-14 09:42 UTC`, the vulnerability
  configuration hint if one applies, the panels *Updates available*, *Vulnerabilities*, *Own base runtime warnings*
  and *Last 10 scans*, and the inventory strip. The hero panel, the metric cards, *Update pressure*, *Coverage
  snapshot* and the *Recent scans* table are gone.
- S2: The headline leaves out every count that is 0, keeps the order updates, runtime warnings, vulnerabilities,
  joins two parts with `and`, three with a comma and `and`, and uses the singular for a count of 1 (`1 update`,
  `1 runtime warning`, `1 vulnerability`); a single part of count 1 takes `needs attention.`, every other
  headline `need attention.`. Without any part it reads `Everything is up to date.` in the success color.
- S3: *Updates available* shows the count and up to 5 running containers with the update state `Update available`,
  ordered by container name, then instance name (letter case ignored). A row shows the container name, the instance
  name, and `{current tag} → {available tag}`, the current tag followed by `({resolved version})` when the tag is an
  alias, as on the Runtime Containers page. A click on the row opens `/runtime-containers/{instanceId}/{containerId}`.
  The footer reads `{n} more in Runtime Containers` when more than 5 qualify, otherwise `Open Runtime Containers`;
  both open `/runtime-containers`.
- S4: *Vulnerabilities* shows the count, the severity bar with its legend over the counted advisories, and up to 4
  advisories that affect at least one running container, ordered by severity (Critical, High, Medium, Low, then
  an unknown severity), CVSS score descending (no score last), number of affected running containers descending,
  advisory identifier (letter case ignored). A row shows the affected packages joined with `, ` (the advisory
  identifier when it names none), the severity as a chip, and `Fixed in {versions joined with ", "}` or
  `No fix available`, ` · `, `{n} running containers` (`1 running container`). A screen reader announces the
  advisory identifier with the row. A click opens `/vulnerabilities`. The footer reads `{n} more in Vulnerabilities`
  when more than 4 qualify, otherwise `Open Vulnerabilities`.
- S5: *Own base runtime warnings* shows the count and up to 5 own images (registration source *Discovery*) with a
  base runtime alert, ordered by name (letter case ignored); a row shows the image name and its alert summary as My
  Images shows it, and opens `/my-images/{id}`. The footer reads `{n} more in My Images` (to `/my-images`) when more
  than 5 qualify; otherwise there is no footer.
- S6: *Last 10 scans* shows one segment per recorded run of the ten most recent, newest on the left, colored by
  status (Succeeded, Partial, Failed, Running, Pending as the issue's *Scope* names), each with a tooltip
  `{type} · {target} · {status} · {start}` (start as `yyyy-MM-dd HH:mm UTC`, the target left out with its separator
  when the run has none); below it one line with the counts per status above 0 in the order
  succeeded, running, pending, partial, failed, joined with ` · ` (`8 succeeded · 1 partial · 1 failed`, the failed
  count emphasized in the danger color). The strip is announced as an image whose name lists the same counts joined
  with `, `. When one of the ten runs is `Failed` or `Partial` and has an error message, one more line names the
  newest such run: `{target} · {error message}`, the message as stored. The footer `Open scan history` opens
  `/scan-history`.
- S7: The inventory strip shows one cell per counter — `My Images` (only when a Docker Hub account is configured),
  `Observed Images`, `Runtime Containers`, `Docker Instances`, `Base Images` (only when its count, the number of
  shared base images, is above 0) — each with its figure and a link to `/my-images`, `/observed-images`,
  `/runtime-containers`, `/docker-instances` and `/base-images`.
- S8: Given no update, no runtime warning and no vulnerability count, when the user opens `/`, then the headline
  reads `Everything is up to date.`, and one panel titled `Nothing to do` with the text `No updates available, no
  own base runtime warnings and no vulnerabilities in running containers.` replaces the three list panels; it and
  *Last 10 scans* each take the full width, one above the other, as in the all-clear mockup; the inventory strip
  stays.
- S9: Given a manual scan, registration or rescan finishes, when the refresh signal arrives, then the open dashboard
  reloads its data without a page reload; the first interactive render reuses the prerendered data.
- S10: While the data loads, the page shows skeletons in the shape of the new layout: headline, three panels and the
  strip.
- S11: On a screen narrower than three panel columns the panels stack in the order Updates available,
  Vulnerabilities, Own base runtime warnings, Last 10 scans; the inventory strip wraps its cells.

## Errors and edge cases

- E1: No recorded scan run: the sub line ends with `last activity no scans yet`; *Last 10 scans* shows `No scans
  have been recorded yet.` and neither strip nor count line, the footer link stays.
- E2: Exactly one Docker instance or one protected asset: `1 Docker instance`, `1 protected asset`.
- E3: A list panel without an entry shows no count and its empty text: `No updates available.`, `No
  vulnerabilities in running containers.` (and no severity bar), `No runtime warnings.`.
- E4: No Docker Hub account configured (user name or token missing) and no runtime warning: the *Own base runtime
  warnings* panel is not shown. With such warnings (own images kept from an earlier configuration) it is shown.
- E5: A container with `Update available` but no available tag: its second line shows the current tag only, without
  arrow.
- E6: An advisory counts once. Its severity, score, packages and fixed versions come from all its active findings,
  also those of image versions no container runs, as the Vulnerabilities page computes them (highest severity,
  highest score); only its container count and whether it is listed depend on running containers. An unknown
  severity counts as low in the bar.
- E7: The newest failed or partial run has no target (a vulnerability refresh): its line shows the error message
  alone. A failed or partial run without an error message is skipped for that line; with none left, the line is
  absent.
- E8: Fewer than ten runs: the strip shows only those runs. A run with a status other than the five is drawn in the
  pending color and appears in neither count line nor label.
- E9: The first load fails: the error alert `Loading the dashboard failed: <reason>` replaces the skeletons, as
  today; a failed reload keeps what is shown.
- E10: Names, packages, tags and error messages come from Docker, registries and scanners: they are shown as text,
  never interpreted as markup; long texts wrap inside their panel.
- E11: Update findings of observed images no container runs, and vulnerabilities of image versions no container
  runs, appear on no dashboard panel and in no headline count (Observed Images, My Images and Vulnerabilities still
  show them).
- E12: Nothing was evaluated (vulnerability scanning disabled, or every container's update check `Failed`, `No tag
  data`, `Manual review required` or another state than `Update available`): those containers and images count
  for nothing, so the all-clear headline and panel appear, together with the *Scanning disabled* hint when it
  applies.

## Non-functional requirements

- N1: The dashboard loads in one service call through `IApplicationViewService`; the lists share the evaluation of
  the Runtime Containers, Vulnerabilities and My Images pages instead of copying it, and the dashboard reads no
  resource usage samples or histories and no per-image vulnerability details beyond what the lists need (no list
  of affected images).
- N2: The view data carries only the shown entries (at most 5, 4 and 5) plus each list's total count and the ten
  most recent runs, so the persisted prerender state stays small.
- N3: Contrast, control height, reduced motion and self-hosted fonts follow the rules of #450 in both themes.
- N4: No route, action, configuration or stored data changes; which containers are running, which images own, and
  how update state, severity and base runtime alerts are evaluated stays with the feature areas.

## Acceptance criteria

- AC1: The headline follows the composition rules for every combination of zero and non-zero counts, including the
  singular forms, `needs`/`need` and `Everything is up to date.`; only the parts are colored (S1, S2, S8).
- AC2: The sub line shows protected assets (manual observed images + own images + running containers, the top
  bar's figure), the Docker instance count and the start time of the most recent run as
  `yyyy-MM-dd HH:mm UTC`, or `no scans yet`, with the singular forms (S1, E1, E2).
- AC3: *Updates available* lists at most 5 running containers with the state `Update available` in the stated
  order, with names, current tag (and resolved version of an alias), available tag and the detail link; footer text
  and target follow S3 (S3, E3, E5).
- AC4: *Vulnerabilities* shows the severity bar and at most 4 advisories affecting running containers in the
  stated order, with packages or identifier, severity chip, fix text, container count, an accessible name holding
  the identifier, the link and the footer of S4 (S4, E3, E6).
- AC5: *Own base runtime warnings* lists at most 5 own images with their alert summary and image link and the
  footer of S5; it is hidden without a Docker Hub account and without warnings (S5, E3, E4).
- AC6: *Last 10 scans* shows the strip (order, colors, tooltip texts, accessible name), the count line, the line of the
  newest failed or partial run with its stored message, and the scan history link; without runs its empty text
  (S6, E1, E7, E8).
- AC7: The inventory strip shows its cells with the visibility rules and links of S7 (S7).
- AC8: With all three counts 0 the `Nothing to do` panel replaces the three list panels; scans and inventory stay,
  and a configuration hint that applies is shown with them (S8, E12).
- AC9: The service fills the counts as the number of running containers with `Update available`, the number of
  distinct active advisories affecting at least one running container (the severity bar on the same basis), and the
  number of own images with a base runtime alert; the headline and panel counts are these figures, and each "more"
  figure is the count minus the shown entries (S1–S5, E6, E11, N2).
- AC10: The dashboard shows the new skeletons while loading, the existing error alert on a failed first load and
  the existing vulnerability configuration hints under their existing conditions; it reloads on the refresh signal,
  reuses the persisted prerender state, and builds neither resource histories nor affected-image lists; texts from Docker, registries and scanners are rendered as text (S9, S10, E9, E10, N1, N4).
- AC11: `docs/areas/web-ui.md` describes the new dashboard (Area documents).

## Out of scope

- The app shell and the top bar's two values (#454); the navigation in the mockups.
- A link from a vulnerability row to a filtered Vulnerabilities page; new actions on the dashboard.
- Update findings of non-running observed images on the dashboard (E11).
- S11 and N3 beyond what bUnit can assert on markup: verified on the screenshots of the pull request.

## Open questions

- What the counts count. Answered: what the lists list (AC9), as the issue proposes, so that the headline, the panel
  count and the "more" figure agree with one figure each. Today's finding counts (all active update findings,
  active vulnerability findings of running containers, active derived-runtime findings of own images) leave the
  dashboard.
- Hide *Own base runtime warnings* without a Docker Hub account and without a warning? Answered: yes, as proposed
  (E4); the account condition is the one My Images uses (user name and token set).
- Update findings of observed images no container runs appear nowhere on the dashboard. Answered: accepted, as
  proposed (E11). Because of it the all-clear text says `No updates available` instead of the issue's `No update
  findings`, which would be untrue while such findings exist.
- Last activity format. Answered: the issue's `14.11.2026 09:42` ("server format, as today") is not today's
  behavior; timestamps are UTC `yyyy-MM-dd HH:mm UTC` ([decision 0058](../../docs/decisions/0058-timestamps-are-shown-in-utc-with-an-explicit-suffix.md)), as the top bar shows them.
- Configuration hints. Answered: the issue names three alerts; the code has two (scanning disabled, Docker Hub
  credentials missing for Docker Scout, [Vulnerabilities](../../docs/areas/vulnerabilities.md)); both stay.
- *Base Images* cell condition. Answered: the issue's "at least one base image is resolved" is not today's rule;
  the cell keeps today's condition and figure (shared base images above 0) under the series' label `Base Images`.
- Position of the `Nothing to do` panel. Answered: the issue says "in the third column's place", the all-clear
  mockup shows it and the scan panel full width; the spec follows the mockup (S8).
- #278. Answered: closed; the *Recent scans* description it concerned is removed with the table, and
  `docs/areas/web-ui.md` holds no gap note for it.

## Area documents

- `docs/areas/web-ui.md`: the dashboard row of *Pages and routes* rewritten (headline counts, the three lists, the
  last ten scans, the inventory counters); a new *Dashboard* subsection with the headline rules, the list contents,
  limits, orders, footers and empty texts, the all-clear state, the scan strip and the inventory visibility rules;
  the *General* sentence on scan status chips without the dashboard; the font sentence naming the inventory figures
  instead of the metric cards. The document has about 4,200 words: the plan measures the addition against
  `AREA_MAX_WORDS` and moves the dashboard into its own area document if it would pass it.

## Challenge

Spec challenge by the Devil's Advocate (four minor objections; the confirmed deviations of the Lead are not
repeated here).

1. Packages, fixed versions and severity of an advisory may come from findings of image versions no container runs.
   Accepted: E6 states that they come from all active findings of the advisory, as the Vulnerabilities page
   computes them (the row links there and must not disagree with it); only listing and container count depend on
   running containers. The plan's service tests include such a finding.
2. N1 dropped the issue's "no per-image vulnerability details beyond what the lists need". Accepted: N1 names it
   (no affected-image list); AC10 checks that neither resource histories nor affected-image lists are built, and
   the plan reuses the per-container and per-advisory evaluation, not the page loaders.
3. The all-clear state when nothing was evaluated. Accepted: new E12, covered by AC8; the plan has a render test of
   the all-clear state with the *Scanning disabled* hint and service tests with containers in other update states.
4. The tooltip's start-time format. Accepted: S6 names the tooltip text and the UTC format (decision 0058); AC6
   covers the tooltip texts.
