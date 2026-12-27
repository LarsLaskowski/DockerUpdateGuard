# Decision records

Why the code is the way it is. Each file records one decision — its context, the options considered, what
was chosen and the consequences — so that months later the reasoning is still available without the
pull request, the issue thread or the session that produced it.

A record explains the *why*. What holds today — formats, limits, error behavior, guarantees — is written down
once in the [area document](../areas/README.md) of the record's area, and the record links to it.
`docs/ARCHITECTURE.md` describes how the parts fit together. When a decision changes the architecture,
`ARCHITECTURE.md` is updated as well and links the record.

## Rules

- One decision per file: `NNNN-short-title.md` (four digits, next free number), created from
  [`_template.md`](_template.md). In the index row and in a `Superseded by NNNN` status the number may be
  written as a link, `[NNNN](NNNN-short-title.md)`.
- **The record states the decision in one to three sentences and does not restate behavior.** Context,
  *Options considered* and *Consequences* carry the reasoning; the rules of the resulting behavior (values,
  formats, limits, error texts) belong in the area document and are linked from the record.
- The `Area:` field names the record's area as listed in [`docs/areas/README.md`](../areas/README.md), or `—`
  for a record about the process or about no area. Once areas are defined, every record needs the field. For a
  released record it is part of the content: it changes only through a new record. A released record without
  the field gets its area from an `## Area assignment` table (`| Record | Area |`) in a new record; the
  released record itself stays unedited.
- Written by the squad Lead (see [`.claude/agents/squad-lead.md`](../../.claude/agents/squad-lead.md));
  anyone may add one for a change made outside the squad.
- The squad's own process decisions are no records: they stand in [`process.md`](process.md), whose introduction
  says how they change.
- Committed together with the change it explains.
- **Released or not decides how a record changes.** A record is *released* once the commit that added it is
  contained in a release tag (`v*`; check with `git tag --contains <commit>`, the commit is
  `git log --diff-filter=A --format=%H -- <file>`). Until the first release nothing is released.
- A record that is **not yet released** is edited in place, in the pull request that changes the decision
  (status stays `Proposed` or `Accepted`). Its history is Git and the pull request; there is no
  `Superseded by` chain for it. A record that no longer applies is deleted (numbers are never reused, gaps are
  fine) together with its index row and every link to it.
- A **released** record is **append-only**: it is never rewritten. A changed decision gets a new record that
  names the old one under *Supersedes*, and the old record's status becomes `Superseded by NNNN` (the only
  edit allowed). `Superseded by` is therefore only ever set on a released record.
- A **wording-only edit** of a released record (an internal host name or path taken out) needs the Product
  Manager's approval and changes words inside lines only, no line added or removed; every commit that makes it
  carries a `Wording-only edit: <reason>` line in its message, and so does the pull request's description, which
  becomes the squash commit on `main` (without it every later check of the record fails there); `decision-check.py`
  reports it.
- A new record that **amends** a released record without superseding it names the older one under
  *Supersedes* and says there, in one sentence, what it amends. The older record is **not edited** — not even
  with a pointer; a reader of the older record finds the amendment through the index and the new record.
- **One record per decision that has lasting weight — not one per pull request, and not one per topic.** Not for
  routine changes: a record is needed when a choice between real alternatives was made that shapes the
  architecture or behavior, a trade-off or limitation was accepted, or a documented guarantee was touched.
  Before adding a record, look for an unreleased record of the same decision and extend it instead (a changed
  option, a new consequence); another decision on a topic that already has a record gets a record of its own,
  which links the other. A review finding that was deliberately not fixed, a follow-up split, or a dependency
  change gets its own record only if it touches a guarantee or the architecture; otherwise it belongs in the pull
  request description or the follow-up issue, or as a sentence in the record of the decision it concerns.
- **Size.** A record that an extension would take past `RECORD_MAX_WORDS` words or `RECORD_MAX_OPTIONS` options
  (`.squad/tools/squad_settings.py`) holds more than one decision and is split instead: one record per decision,
  each with its own context, options and consequences. An unreleased record keeps its number for one of them, the
  others take the next free numbers with their index rows, and every link to it points at the record of its
  decision; a released record is never split.
- `.squad/tools/decision-check.py` (also run by `config-check.py` and the CI job `decision-records`) checks the
  index, the links between records and that no released record was changed, and warns about an unreleased record past
  the size limits and an area document past `AREA_MAX_WORDS`, naming the split.

## Index

<!-- project:begin index -->
| #    | Title | Status | Date |
| ---- | ----- | ------ | ---- |
| [0001](0001-quality-gates-before-the-pull-request.md) | Quality gates before the pull request | Superseded by 0020 | 2026-10-03 |
| [0002](0002-squash-merge-pull-requests.md) | Squash-merge pull requests | Superseded by 0020 | 2026-10-03 |
| [0003](0003-squad-working-records-off-main.md) | Squad working records stay off main, and product PRs never change the squad | Superseded by 0020 | 2026-10-03 |
| [0004](0004-pagination-follows-only-same-origin-links.md) | Pagination follows only same-origin links | Accepted | 2026-10-24 |
| [0005](0005-urls-are-output-with-user-info-masked.md) | URLs are output with their user info masked | Accepted | 2026-10-24 |
| [0006](0006-insecure-portainer-http-warns-at-first-request.md) | Insecure Portainer HTTP warns at the first request per instance | Accepted | 2026-10-24 |
| [0007](0007-client-certificates-are-validated-as-pkcs12-at-startup.md) | Client certificates are validated as PKCS#12 at startup | Accepted | 2026-10-24 |
| [0008](0008-non-idempotent-requests-retry-only-when-not-processed.md) | Non-idempotent requests are retried only when they cannot have been processed | Accepted | 2026-10-24 |
| [0009](0009-integration-results-carry-fixed-failure-reasons.md) | Integration results and page actions carry fixed failure reasons, never exception messages | Accepted | 2026-10-25 |
| [0010](0010-portainer-environment-is-used-only-when-unambiguous.md) | A Portainer environment is used without EndpointId only when it is unambiguous | Accepted | 2026-10-25 |
| [0011](0011-mounted-ca-certificates-use-a-private-cert-dir.md) | Mounted CA certificates are trusted through a private SSL_CERT_DIR | Accepted | 2026-10-26 |
| [0012](0012-configured-urls-are-rejected-when-an-at-sign-is-not-their-user-info-separator.md) | Configured URLs are rejected when an `@` is not their user-info separator | Accepted | 2026-10-26 |
| [0013](0013-docker-instance-keys-are-named-relative-to-the-instance.md) | Validation messages name Docker instance keys relative to the instance | Accepted | 2026-10-27 |
| [0014](0014-registry-tag-names-and-digests-are-validated-where-they-are-read.md) | Remote tag names, digests, image references and names are validated or bounded where they are read | Accepted | 2026-10-28 |
| [0015](0015-the-trivy-scan-target-follows-an-end-of-options-marker.md) | The Trivy scan target follows an end-of-options marker | Accepted | 2026-10-29 |
| [0016](0016-the-bundled-trivy-skips-its-update-check-and-telemetry.md) | The bundled Trivy skips its update check and telemetry | Accepted | 2026-10-29 |
| [0018](0018-the-docker-hub-user-name-is-validated-as-a-namespace-at-startup.md) | The Docker Hub user name is validated as a Docker Hub namespace at startup | Accepted | 2026-11-05 |
| [0019](0019-remote-json-with-undecodable-strings-is-an-invalid-response.md) | Remote JSON with a string that does not decode is an invalid response | Accepted | 2026-11-05 |
| [0020](0020-the-squads-process-decisions-live-in-process-md.md) | The squad's process decisions live in process.md | Accepted | 2026-11-06 |
| [0021](0021-of-image-configuration-labels-with-colliding-names-the-last-one-wins.md) | Of image configuration labels with colliding names, the last one wins | Accepted | 2026-11-07 |
| [0022](0022-a-logins-retry-after-window-is-remembered-process-wide.md) | A login's Retry-After window is remembered process-wide | Accepted | 2026-11-10 |
| [0023](0023-the-docker-hub-web-api-token-is-cached-process-wide-per-credentials.md) | The Docker Hub web API token is cached process-wide, per credentials | Accepted | 2026-11-12 |
| [0024](0024-registry-listings-stop-failed-after-a-page-cap.md) | Registry listings stop with *failed* at a repeated link or after a page cap | Accepted | 2026-11-13 |
| [0025](0025-a-failing-interval-lookup-keeps-the-jobs-last-known-interval.md) | A failing interval lookup keeps the job's last known interval | Accepted | 2026-11-13 |
| [0026](0026-a-failed-stats-request-drops-only-its-container-from-a-resource-round.md) | A failed stats request drops only its container from a resource round | Accepted | 2026-11-13 |
| [0027](0027-over-long-vulnerability-values-are-cut-to-their-column-length-where-the-refresh-stores-them.md) | Over-long vulnerability values are cut to their column length where the refresh stores them | Accepted | 2026-11-13 |
| [0028](0028-a-failed-save-of-one-image-version-does-not-stop-the-vulnerability-refresh.md) | A failed save of one image version does not stop the vulnerability refresh | Accepted | 2026-11-13 |
| [0029](0029-registry-calls-answer-every-error-but-the-callers-cancellation-as-failed.md) | Registry calls answer every error but the caller's cancellation as *failed* | Accepted | 2026-11-14 |
| [0030](0030-docker-hub-request-parallelism-is-limited-process-wide-and-follows-reloads.md) | Docker Hub request parallelism is limited process-wide and follows reloads | Accepted | 2026-11-14 |
| [0031](0031-docker-scout-assesses-a-digest-only-while-its-tag-still-points-to-it.md) | Docker Scout assesses a digest only while its tag still points to it | Accepted | 2026-11-14 |
| [0032](0032-the-migration-lock-is-awaited-by-polling-against-its-own-deadline.md) | The migration lock is awaited by polling against its own deadline | Accepted | 2026-11-14 |
| [0033](0033-migration-statements-run-under-a-command-timeout-of-their-own.md) | Migration statements run under a command timeout of their own | Accepted | 2026-11-14 |
| [0034](0034-container-actions-are-start-stop-and-restart-of-a-container.md) | Container actions are start, stop and restart of a container | Accepted | 2026-11-14 |
| [0035](0035-action-runs-are-an-audit-history-written-before-portainer-is-contacted.md) | Action runs are an audit history written before Portainer is contacted | Accepted | 2026-11-14 |
| [0036](0036-one-container-action-at-a-time-per-container-guarded-in-the-process.md) | One container action at a time per container, guarded in the process | Accepted | 2026-11-14 |
| [0037](0037-stop-and-restart-requests-wait-up-to-300-seconds-beyond-the-request-timeout.md) | Stop and restart requests wait up to 300 seconds beyond the request timeout | Accepted | 2026-11-14 |
| [0038](0038-runtime-container-scans-and-vulnerability-results-wait-for-a-per-subject-guard-in-the-process.md) | Runtime container scans and vulnerability results wait for a per-subject guard in the process | Accepted | 2026-11-15 |
| [0039](0039-a-registry-request-and-the-read-of-its-response-body-share-one-deadline.md) | A registry request and the read of its response body share one deadline | Accepted | 2026-11-15 |
| [0040](0040-a-scan-item-whose-save-fails-is-saved-again-alone-as-failed.md) | A scan item whose save fails is saved again alone as *failed* | Accepted | 2026-11-15 |
| [0041](0041-an-aborted-vulnerability-refresh-discards-its-unsaved-changes-before-the-runs-final-save.md) | An aborted vulnerability refresh discards its unsaved changes before the run's final save | Accepted | 2026-11-15 |
| [0042](0042-a-runtime-container-keeps-its-derived-runtime-finding-while-its-runtime-check-cannot-be-completed.md) | A runtime container keeps its derived runtime finding while its runtime check cannot be completed | Accepted | 2026-11-15 |
| [0043](0043-runtime-findings-kept-through-a-failed-container-evaluation-move-to-its-new-snapshot.md) | Runtime findings kept through a failed container evaluation move to its new snapshot | Accepted | 2026-11-15 |
| [0044](0044-a-runtime-container-whose-processing-fails-takes-what-it-could-not-determine-from-its-latest-earlier-snapshot.md) | A runtime container whose processing fails takes what it could not determine from its latest earlier snapshot | Accepted | 2026-11-15 |
| [0045](0045-json-parse-failures-of-external-data-carry-a-fixed-message-with-their-position.md) | JSON parse failures of external data carry a fixed message with their position | Accepted | 2026-11-16 |
| [0046](0046-portainer-requests-keep-the-path-of-the-base-url.md) | Portainer requests keep the path of the base URL | Accepted | 2026-11-16 |
| [0047](0047-the-docker-scout-listing-stops-failed-at-a-repeated-link-or-after-the-shared-page-cap.md) | The Docker Scout listing stops *failed* at a repeated link or after the shared page cap | Accepted | 2026-11-16 |
| [0048](0048-manual-registration-identifies-an-observed-image-by-its-image-version.md) | Manual registration identifies an observed image by its image version | Accepted | 2026-11-17 |
| [0049](0049-docker-instance-names-are-trimmed-once-where-the-options-are-built.md) | Docker instance names are trimmed once where the options are built | Accepted | 2026-11-17 |
| [0050](0050-the-compose-files-move-postgresql-to-a-new-volume-carried-over-by-dump-and-restore.md) | The compose files move PostgreSQL to a new volume, carried over by dump and restore | Accepted | 2026-11-18 |
| [0051](0051-the-bundled-trivy-and-the-compose-trivy-servers-move-to-v0-76-2.md) | The bundled Trivy and the compose Trivy servers move to v0.76.2 | Accepted | 2026-11-18 |
| [0052](0052-the-docker-hub-registry-key-only-names-the-account-discovery-host.md) | The Docker Hub registry key only names the host of account discovery | Accepted | 2026-11-21 |
| [0053](0053-tracked-state-moves-to-the-canonical-catalog-entries-at-startup.md) | Tracked state moves to the canonical catalog entries at startup | Accepted | 2026-11-21 |
| [0054](0054-a-base-image-is-shared-from-two-users-among-enabled-observed-images-and-their-containers.md) | A base image is shared from two users among enabled observed images and their containers | Accepted | 2026-11-21 |
| [0055](0055-entity-enum-members-nothing-produces-are-removed-and-their-numbers-are-never-reused.md) | Entity enum members nothing produces are removed, and their numbers are never reused | Accepted | 2026-11-21 |
| [0056](0056-the-image-catalog-takes-only-a-postgresql-unique-violation-for-a-lost-insert-race.md) | The image catalog takes only a PostgreSQL unique violation for a lost insert race | Accepted | 2026-11-22 |
| [0057](0057-currently-known-containers-are-resolved-by-one-query-in-the-data-layer.md) | Currently known containers are resolved by one query in the data layer | Accepted | 2026-11-23 |
| [0058](0058-timestamps-are-shown-in-utc-with-an-explicit-suffix.md) | Timestamps are shown in UTC with an explicit suffix | Accepted | 2026-11-23 |
| [0059](0059-a-detail-page-shows-a-missing-record-or-a-failed-load-inline.md) | A detail page shows a missing record or a failed load inline | Accepted | 2026-11-24 |
| [0060](0060-a-detail-page-acts-only-on-the-state-of-its-current-route.md) | A detail page acts only on the state of its current route | Accepted | 2026-11-25 |
| [0061](0061-calendar-year-prefixed-tags-are-compared-across-years.md) | Calendar year-prefixed tags are compared across years | Accepted | 2026-11-25 |
| [0062](0062-both-registry-clients-choose-a-platform-manifest-by-one-shared-rule.md) | Both registry clients choose a platform manifest by one shared rule | Accepted | 2026-11-26 |
| [0063](0063-other-registries-take-a-tags-publication-time-from-its-image-configuration.md) | Other registries take a tag's publication time from its image configuration | Accepted | 2026-11-26 |
| [0064](0064-the-twenty-most-recent-completed-scan-runs-are-a-retention-minimum.md) | The twenty most recent completed scan runs are a retention minimum | Accepted | 2026-11-27 |
| [0065](0065-allowed-host-names-stay-open-by-default-and-optional-in-the-compose-files.md) | Allowed host names stay open by default and optional in the compose files | Accepted | 2026-11-27 |
| [0066](0066-remote-timestamps-without-an-offset-are-read-as-utc.md) | Remote timestamps without an offset are read as UTC | Accepted | 2026-11-27 |
| [0067](0067-an-image-index-whose-chosen-entry-is-again-an-index-answers-failed.md) | An image index whose chosen entry is again an index answers *failed* | Accepted | 2026-11-28 |
| [0068](0068-an-unreadable-docker-engine-stats-or-host-memory-number-counts-as-missing.md) | An unreadable Docker Engine stats or host memory number counts as missing | Accepted | 2026-11-28 |
| [0069](0069-a-docker-engine-list-item-that-is-not-a-json-object-is-left-out.md) | A Docker Engine list item that is not a JSON object is left out | Accepted | 2026-11-28 |
| [0070](0070-discovery-leaves-out-a-docker-engine-container-without-an-id.md) | Discovery leaves out a Docker Engine container without an ID | Accepted | 2026-11-28 |
| [0071](0071-a-docker-engine-string-list-item-that-is-not-a-json-string-is-left-out.md) | A Docker Engine string list item that is not a JSON string is left out | Accepted | 2026-11-28 |
| [0072](0072-a-registry-string-list-item-that-is-not-a-json-string-is-left-out.md) | A registry string list item that is not a JSON string is left out | Accepted | 2026-11-28 |
| [0073](0073-a-registry-answer-that-is-not-a-json-object-is-an-invalid-response-and-an-entry-that-is-not-one-is-left-out.md) | A registry answer that is not a JSON object is an invalid response, and an entry that is not one is left out | Accepted | 2026-11-28 |
| [0074](0074-a-docker-engine-stats-or-image-inspect-answer-that-is-not-a-json-object-is-an-invalid-response.md) | A Docker Engine stats or image inspect answer that is not a JSON object is an invalid response | Accepted | 2026-11-28 |
| [0075](0075-a-docker-engine-container-list-or-image-history-that-is-not-a-json-array-is-an-invalid-response.md) | A Docker Engine container list or image history that is not a JSON array is an invalid response | Accepted | 2026-11-28 |
| [0076](0076-the-dotnet-release-index-is-parsed-as-a-remote-json-object-and-an-entry-that-is-not-one-is-left-out.md) | The .NET release index is parsed as a remote JSON object, and an entry that is not one is left out | Accepted | 2026-11-28 |
| [0077](0077-the-dark-theme-tokens-apply-to-the-whole-document-while-the-layout-is-dark.md) | The dark theme's tokens apply to the whole document while the layout is dark | Accepted | 2026-11-28 |
| [0078](0078-mudblazor-elevation-shadows-are-switched-off-in-the-theme.md) | MudBlazor elevation shadows are switched off in the theme | Accepted | 2026-11-28 |
| [0079](0079-statuses-map-to-tones-in-one-mapping-beside-the-chip-colors-of-unconverted-pages.md) | Statuses map to tones in one mapping | Accepted | 2026-11-28 |
| [0080](0080-the-dashboard-counts-the-containers-advisories-and-own-images-it-lists.md) | The dashboard counts the containers, advisories and own images it lists | Accepted | 2026-11-29 |
| [0081](0081-the-navigation-row-shows-from-1360-px-and-a-drawer-below.md) | The navigation row shows from 1360 px, and a drawer below | Accepted | 2026-11-29 |
| [0082](0082-the-runtime-container-list-names-the-highest-active-severity-and-keeps-a-failed-checks-status-beside-it.md) | The list pages name the highest active severity and keep a failed check's status beside it | Accepted | 2026-12-01 |
| [0083](0083-resource-histories-are-drawn-as-svg-sparklines-from-one-shared-path-builder.md) | Resource histories are drawn as SVG sparklines from one shared path builder | Accepted | 2026-11-30 |
| [0084](0084-the-vulnerabilities-page-pages-its-advisories-itself-and-draws-its-own-pager.md) | The Vulnerabilities page pages its advisories itself and draws its own pager | Accepted | 2026-12-01 |
| [0085](0085-the-two-image-detail-pages-render-one-shared-view-and-keep-their-own-routes.md) | The two image detail pages render one shared view and keep their own routes | Accepted | 2026-12-02 |
| [0086](0086-the-docker-instance-detail-shows-the-resource-usage-of-its-instance.md) | The Docker Instance detail shows the resource usage of its instance | Accepted | 2026-12-02 |
| [0087](0087-colors-told-apart-differ-in-contrast-and-never-carry-the-meaning-alone.md) | Colors told apart differ in contrast, and never carry the meaning alone | Accepted | 2026-12-04 |
| [0088](0088-list-table-columns-are-sized-for-their-longest-fixed-value-at-a-961-px-window.md) | List table columns are sized for their longest fixed value at a 961 px window | Accepted | 2026-12-05 |
| [0089](0089-the-usage-cells-stand-in-one-row-only-when-the-wide-layout-gives-them-room-for-all-three.md) | The usage cells stand in one row only when the wide layout gives them room for all three | Proposed | 2026-12-05 |
| [0090](0090-the-open-drawer-makes-the-page-content-inert-and-moves-focus-in-and-out-itself.md) | The open drawer makes the header and page content inert and moves focus in and out itself | Accepted | 2026-12-05 |
| [0091](0091-the-pagers-end-buttons-are-marked-unavailable-and-keep-the-focus.md) | The pager's end buttons are marked unavailable and keep the focus | Accepted | 2026-12-06 |
| [0092](0092-tag-candidate-chips-carry-no-tooltip-because-their-reason-is-the-findings-summary.md) | Tag candidate chips carry no tooltip, because their reason is the finding's summary | Accepted | 2026-12-06 |
| [0093](0093-links-styled-by-a-project-class-set-mudblazors-default-color.md) | Links styled by a project class set MudBlazor's default color | Accepted | 2026-12-06 |
| [0094](0094-raised-field-labels-are-sized-against-mudblazors-scale-to-read-13-px.md) | Raised field labels are sized against MudBlazor's scale to read 13 px | Accepted | 2026-12-06 |
| [0095](0095-fonts-are-preloaded-under-the-plain-address-the-stylesheet-loads-them-from.md) | Fonts are preloaded under the plain address the stylesheet loads them from | Accepted | 2026-12-06 |
| [0096](0096-outside-the-token-blocks-colors-radii-and-font-families-are-token-references.md) | Outside the token blocks, colors, radii and font families are token references | Accepted | 2026-12-06 |
| [0097](0097-the-dashboards-advisory-lookup-gets-no-index.md) | The dashboard's advisory lookup gets no index | Accepted | 2026-12-07 |
| [0098](0098-the-low-severity-filter-lists-advisories-without-a-known-severity-as-the-bar-counts-them.md) | The Low severity filter lists advisories without a known severity, as the bar counts them | Accepted | 2026-12-07 |
| [0099](0099-the-vulnerability-findings-table-pages-with-the-vulnerabilities-pages-pager.md) | The vulnerability findings table pages with the Vulnerabilities page's pager | Accepted | 2026-12-09 |
| [0100](0100-a-version-line-tag-without-a-patch-tag-is-compared-with-the-version-line-tags-of-its-family.md) | A version line tag without a patch tag is compared with the version line tags of its family | Accepted | 2026-12-19 |
| [0101](0101-a-version-line-comparison-never-recommends-a-higher-major.md) | A version line comparison never recommends a higher major | Accepted | 2026-12-19 |
| [0102](0102-the-connection-notice-is-revealed-by-the-stylesheet-until-an-interactive-render-marks-the-page.md) | The connection notice is revealed by the stylesheet until an interactive render marks the page | Accepted | 2026-12-21 |
| [0103](0103-an-unknown-portainer-environment-lists-the-available-ones.md) | An unknown configured Portainer environment lists the available ones | Accepted | 2026-12-22 |
| [0104](0104-a-timed-out-image-configuration-lookup-names-its-step-and-its-setting.md) | A timed-out image configuration lookup names its step and its setting | Accepted | 2026-12-22 |
| [0105](0105-the-circuit-error-notice-is-the-frameworks-error-element-and-yields-to-the-connection-notice.md) | The circuit error notice is the framework's error element and yields to the connection notice | Accepted | 2026-12-22 |
| [0106](0106-the-vulnerability-findings-table-sizes-its-fixed-values-in-pixels.md) | The vulnerability findings table sizes its fixed values in pixels | Accepted | 2026-12-23 |
| [0107](0107-the-detail-pages-reference-tables-keep-the-auto-layout-and-break-only-their-references.md) | The detail pages' reference tables keep the auto layout and break only their references | Accepted | 2026-12-23 |
| [0108](0108-the-action-history-names-the-requester-under-the-request-time-to-fit-its-panel.md) | The action history names the requester under the request time to fit its panel | Accepted | 2026-12-23 |
| [0109](0109-an-observed-image-records-why-it-is-not-tracked-beside-its-enabled-flag.md) | An observed image records why it is not tracked beside its enabled flag | Accepted | 2026-12-24 |
| [0110](0110-the-image-lists-hold-the-status-and-its-actions-in-one-column-and-narrow-the-cell-padding-below-1200-px.md) | The image lists hold the status and its actions in one column and narrow the cell padding below 1200 px | Accepted | 2026-12-24 |
| [0111](0111-a-pinned-tag-replaces-the-update-target-and-the-major-upgrade-policy.md) | A pinned tag replaces the update target and the major-upgrade policy | Accepted | 2026-12-24 |
| [0112](0112-a-pin-moves-to-the-direct-replacement-of-its-container-by-name.md) | A pin moves to the direct replacement of its container, by name | Accepted | 2026-12-24 |
| [0113](0113-the-state-of-a-pin-is-derived-from-the-latest-snapshot.md) | The state of a pin is derived from the latest snapshot | Accepted | 2026-12-24 |
| [0114](0114-a-pinned-findings-other-candidates-show-their-reason-only-in-the-available-tag-candidates-panel.md) | A pinned finding's other candidates show their reason only in the Available tag candidates panel | Accepted | 2026-12-24 |
| [0115](0115-docker-engine-operations-negotiate-the-api-version-and-keep-1-41-where-the-engine-supports-it.md) | Docker Engine operations negotiate the API version and keep 1.41 where the Engine supports it | Accepted | 2026-12-24 |
| [0116](0116-each-trivy-scan-gets-its-own-temporary-directory-and-the-java-db-stays-with-the-scan.md) | Each Trivy scan gets its own temporary directory, and the Java DB stays with the scan | Accepted | 2026-12-25 |
| [0117](0117-the-java-db-is-downloaded-in-the-background-into-a-staging-directory-after-a-scan-timed-out-on-it.md) | The Java DB is downloaded in the background into a staging directory after a scan timed out on it | Accepted | 2026-12-25 |
| [0118](0118-private-registry-credentials-reach-trivy-through-a-docker-configuration-of-the-scan.md) | Private registry credentials reach Trivy through a Docker configuration of the scan | Accepted | 2026-12-26 |
| [0119](0119-forwarded-headers-are-believed-only-from-configured-senders-in-a-pass-of-our-own.md) | Forwarded headers are believed only from configured senders, in a pass of our own | Accepted | 2026-12-26 |
| [0120](0120-the-application-signs-users-in-itself-at-any-openid-connect-provider.md) | The application signs users in itself, at any OpenID Connect provider | Accepted | 2026-12-26 |
| [0121](0121-sessions-and-the-keys-that-protect-them-are-kept-in-the-database.md) | Sessions and the keys that protect them are kept in the database | Accepted | 2026-12-26 |
| [0122](0122-a-page-is-bound-to-the-session-it-was-opened-under.md) | A page is bound to the session it was opened under | Accepted | 2026-12-26 |
| [0123](0123-with-a-session-the-navigation-row-shows-from-1600-px.md) | With a session, the navigation row shows from 1600 px | Accepted | 2026-12-26 |
| [0124](0124-the-role-for-container-actions-comes-from-the-id-token-and-is-proven-by-the-session.md) | The role for container actions comes from the ID token and is proven by the session | Accepted | 2026-12-27 |
| [0125](0125-an-action-run-records-the-signed-in-users-name.md) | An action run records the signed-in user's name | Accepted | 2026-12-27 |
| [0126](0126-a-leftover-trivy-scan-directory-is-recognized-by-its-released-lock-and-removed-at-startup.md) | A leftover Trivy scan directory is recognized by its released lock and removed at startup | Proposed | 2026-12-27 |
<!-- project:end index -->
