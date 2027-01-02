# Architecture

<!-- project:begin architecture -->
This document describes the architecture of DockerUpdateGuard as currently
implemented: how the parts fit together and why. It is a technical reference
for contributors and AI coding agents working in this repository. What each
part guarantees — formats, defaults, limits, error behavior — is written once
in the [area documents](areas/README.md) and linked from here instead of
repeated. It also complements [README.md](../README.md) (product scope,
configuration reference), the [docs/](.) folder (contribution, testing,
deployment tiers), and [AGENTS.md](../AGENTS.md) /
[.github/copilot-instructions.md](../.github/copilot-instructions.md) and
[.github/instructions/csharp.instructions.md](../.github/instructions/csharp.instructions.md)
(coding conventions).

## 1. Purpose and shape of the system

DockerUpdateGuard is a single-process ASP.NET Core web application that:

1. discovers Docker Engine instances and the containers running on them
   ([Docker instances](areas/docker-instances.md)),
2. correlates what is running with registry tag/digest data to detect
   available or needed updates ([Registries](areas/registries.md),
   [Image catalog](areas/image-catalog.md),
   [Update detection](areas/update-detection.md)),
3. resolves base-image relationships and reuse across observed images
   ([Base images](areas/base-images.md)),
4. enriches images with vulnerability data from Trivy or Docker Scout
   ([Vulnerabilities](areas/vulnerabilities.md)),
5. records the results of all of the above as history in PostgreSQL
   ([Scan engine](areas/scan-engine.md)), and
6. serves a Blazor Server UI over that data ([Web UI](areas/web-ui.md)).

There is no separate API tier, message queue, or worker process — scanning,
persistence, and UI all run inside one ASP.NET Core host, coordinated
in-process via `IHostedService` background jobs and a shared PostgreSQL
database. This keeps deployment to a single container plus PostgreSQL (see
§13), at the cost of the background scan engine and the UI sharing the same
process and connection pool.

## 2. Solution layout

```
DockerUpdateGuard.slnx
├── src\DockerUpdateGuard              # ASP.NET Core host (Microsoft.NET.Sdk.Web) — composition root
├── src\DockerUpdateGuard.Data         # EF Core / PostgreSQL persistence layer
├── src\DockerUpdateGuard.Telemetry    # OpenTelemetry hosting/export layer
└── src\Tests
    ├── DockerUpdateGuard.Tests        # Host/UI/domain tests (MSTest, NSubstitute, bUnit, EF InMemory)
    └── DockerUpdateGuard.Data.Tests   # Data-layer tests (MSTest, EF Core against real SQLite)
```

```mermaid
flowchart LR
    Host["DockerUpdateGuard<br>(host, UI, domain logic,<br>integration clients)"]
    Data["DockerUpdateGuard.Data<br>(EF Core / PostgreSQL)"]
    Telemetry["DockerUpdateGuard.Telemetry<br>(OpenTelemetry)"]
    Tests["DockerUpdateGuard.Tests"]
    DataTests["DockerUpdateGuard.Data.Tests"]

    Host --> Data
    Host --> Telemetry
    Tests --> Host
    DataTests --> Data
```

`DockerUpdateGuard.Data` and `DockerUpdateGuard.Telemetry` do not reference
the host project or each other. Web startup, DI wiring, background jobs,
integration clients, domain/scan logic, and the Blazor UI all live in the
host project — there is intentionally no separate "Application"/"Domain"
assembly; the boundary that matters in this codebase is persistence vs.
observability vs. everything else. Persistence stays in `.Data`;
observability stays in `.Telemetry`; the host project owns composition.

Solution-wide conventions (`.slnx` format, `net11.0`, nullable/implicit
usings, `SharedAssemblyInfo.cs`, the template's analyzer rule baseline, centralized
`GlobalSuppressions.cs`, `Reihitsu.Analyzer` + `SonarAnalyzer.CSharp`) are
documented in [AGENTS.md](../AGENTS.md) and not repeated here.

## 3. Host composition and startup sequence

`src\DockerUpdateGuard\Program.cs` is intentionally thin. It delegates DI
registration to `ServiceCollectionExtensions.AddDockerUpdateGuardHost`, the
composition root, which in order:

1. Binds, normalizes (trims Docker instance names, `DockerHub:Registry` and the registry of each Trivy credential) and validates `DockerUpdateGuardOptions`
   (`.ValidateOnStart()`).
2. Resolves the PostgreSQL connection string
   (`DockerUpdateGuardConnectionStringResolver`) and registers the EF Core
   context via `DockerUpdateGuard.Data`'s `AddDockerUpdateGuardData`.
3. Registers OpenTelemetry via `DockerUpdateGuard.Telemetry`'s
   `AddDockerUpdateGuardTelemetry`.
4. Registers the typed/named `HttpClient`s (Docker Hub, generic OCI
   registry, .NET/nginx release metadata, Portainer, Docker Scout) with
   `TransientHttpRetryHandler` as their outbound message handler; the Docker Hub and OCI registry clients also
   send through `RequestDeadlineHandler`, outside the retry handler.
5. Registers the integration clients, domain/orchestration services, the
   UI facade (`IApplicationViewService`), all 7 scheduled background jobs
   and the on-request download of Trivy's Java DB (`AddHostedService`) — see
   §6 to §8.
6. With `DockerUpdateGuard:ForwardedHeaders:Enabled`, switches off the platform's registered forwarded-headers options,
   so that the platform's own switch adds no second pass (§11).
7. With `DockerUpdateGuard:Authentication:Enabled`, `AddDockerUpdateGuardSignIn` registers data protection with its keys
   in the database, the cookie and OpenID Connect schemes, the session store, a fallback policy that requires a user and
   the per-page session ([Sign-in](areas/sign-in.md),
   [decision 0120](decisions/0120-the-application-signs-users-in-itself-at-any-openid-connect-provider.md)). Each
   sign-in also checks the ID token for the role for container actions
   ([decision 0124](decisions/0124-the-role-for-container-actions-comes-from-the-id-token-and-is-proven-by-the-session.md)).

`Program.cs` then calls `AddDockerUpdateGuardWebInterface`, which adds MudBlazor and Razor Components
with **Interactive Server** rendering — Blazor Server only, no WebAssembly or
Auto render mode anywhere in the app.

The request pipeline is `UseDockerUpdateGuardWebInterface`. Its first part is
`ApplicationPipelineExtensions.UseDockerUpdateGuardRequestPipeline`: forwarded headers when enabled, then, outside
`Development`, the exception handler, HSTS and the HTTPS redirect. It reads the validated options, so invalid
configuration fails there, before the startup steps below. Status pages follow, then with sign-in enabled
authentication and authorization, anti-forgery, static assets (open), Razor Components and, with sign-in,
`POST /sign-out`.

After `WebApplication.Build()` and before `RunAsync()`, the host calls
`ApplicationInitializationExtensions.InitializeDockerUpdateGuardAsync`,
which blocks startup on six steps:

1. `TrivyScanDirectoryCleanup.RemoveLeftovers` — removes the temporary
   directories earlier Trivy scans left behind, before the database is
   contacted (local file work;
   [decision 0126](decisions/0126-a-leftover-trivy-scan-directory-is-recognized-by-its-released-lock-and-removed-at-startup.md)).
2. `DatabaseMigrator.MigrateAsync` — waits for the database, then applies
   EF Core migrations under a PostgreSQL session-scoped advisory lock, so
   concurrently starting instances never migrate at the same time. The lock
   is polled until `MigrationLockTimeoutSeconds`
   ([decision 0032](decisions/0032-the-migration-lock-is-awaited-by-polling-against-its-own-deadline.md)).
   Each migration statement runs under `MigrationCommandTimeoutSeconds`
   ([decision 0033](decisions/0033-migration-statements-run-under-a-command-timeout-of-their-own.md)).
3. `IInstanceDiscoveryService.SynchronizeConfiguredInstancesAsync` —
   reconciles the configured Docker instances against the database
   (local, DB-only work).
4. `ContainerActionRunReconciler.ReconcileInterruptedRunsAsync` — turns the
   container action runs the previous process left *requested* or *running*
   into *failed* "Interrupted" runs (local, DB-only work; §9,
   [decision 0035](decisions/0035-action-runs-are-an-audit-history-written-before-portainer-is-contacted.md)).
5. `ImageCatalogCanonicalizer.CanonicalizeTrackedStateAsync` — moves the
   current version of observed images and the container tag selections that
   still name a non-canonical Docker Hub spelling to the canonical catalog
   entries (local, DB-only work;
   [decision 0053](decisions/0053-tracked-state-moves-to-the-canonical-catalog-entries-at-startup.md)).
6. `ApplicationTelemetry.RefreshInventoryMetricsAsync` — seeds the
   inventory gauges (§10).

Network-bound work (Docker Hub account discovery, scans) is deliberately
not part of this blocking sequence: it runs as the first iteration of the
background jobs once the host accepts traffic (§8), so a slow or
unreachable remote system does not delay startup.

The exact startup order, retry and timeout values, the middleware pipeline
and error pages, and how configuration reload behaves are specified in
[Hosting and configuration](areas/hosting.md). There is no health-check or rate-limiting middleware, and authentication
and authorization are registered only with sign-in enabled (§11).

## 4. Configuration model

Configuration is bound from the `DockerUpdateGuard` and `Telemetry` sections
via standard ASP.NET Core configuration (files, environment variables,
command line). The key-by-key reference lives in
[README.md](../README.md#configuration-reference); which keys are validated,
which apply on reload and which need a restart is specified in
[Hosting and configuration](areas/hosting.md), and the meaning of each
feature's keys in that feature's area.

Architecturally relevant points:

- One `IValidateOptions<T>` validator covers the whole `DockerUpdateGuard`
  section and one the `Telemetry` section, both wired with
  `.ValidateOnStart()`, so misconfiguration is a startup failure, not a
  runtime surprise.
- One `IPostConfigureOptions<T>` step trims each Docker instance name,
  `DockerHub:Registry` and the registry of each Trivy credential before validation and on every reload, so every consumer
  sees one spelling
  ([decision 0049](decisions/0049-docker-instance-names-are-trimmed-once-where-the-options-are-built.md),
  [decision 0052](decisions/0052-the-docker-hub-registry-key-only-names-the-account-discovery-host.md)).
- The `DockerUpdateGuard` validator also loads each configured client
  certificate of an enabled Docker instance through `ClientCertificateLoader`,
  the same loader `DockerInstanceClient` uses, so a certificate accepted at
  startup is loaded by the same rules at runtime; it is the validator's only
  file read
  ([record 0007](decisions/0007-client-certificates-are-validated-as-pkcs12-at-startup.md)).
- The background jobs and `TransientHttpRetryHandler` read
  `IOptionsMonitor<DockerUpdateGuardOptions>` on every use, so schedule and
  retry settings follow a configuration reload. Settings consumed while the
  container is composed (`HttpClient` base addresses and timeouts, the
  database, telemetry) are fixed until restart, and so is
  `DockerUpdateGuard:ForwardedHeaders` and `DockerUpdateGuard:Authentication`, which are read once through
  `IOptions`. `Authentication` (`SignInOptions`) is the sign-in ([Sign-in](areas/sign-in.md)).
- `DockerUpdateGuardConnectionStringResolver` is used identically by the DI
  registration and the validator, so the two can never disagree about which
  connection string is active.

## 5. Data layer (`DockerUpdateGuard.Data`)

EF Core over PostgreSQL (`Npgsql.EntityFrameworkCore.PostgreSQL`).
`DockerUpdateGuardDbContext` exposes 17 `DbSet<T>`; entity configuration
uses one `IEntityTypeConfiguration<T>` per entity under `Configurations\`,
auto-discovered via `ApplyConfigurationsFromAssembly`.

### 5.1 Entity model

| Entity | Role | Area |
| --- | --- | --- |
| `RegistryRepository` | `(Registry, Repository)` pair; parent of all `ImageVersion` rows for that repository. | [Image catalog](areas/image-catalog.md) |
| `ImageVersion` | Deduplicated `(repository, tag, digest)` node — the central catalog entity; carries a vulnerability-assessment rollup. | [Image catalog](areas/image-catalog.md) |
| `ImageRelationship` | Edge from a child `ImageVersion` to its base `ImageVersion`, with type and `Depth` — the base-image dependency graph. | [Base images](areas/base-images.md) |
| `ObservedImage` | A manually or discovery-registered "track this image" target; points at a `CurrentImageVersion` and records its state with the reason it is not tracked ([0109](decisions/0109-an-observed-image-records-why-it-is-not-tracked-beside-its-enabled-flag.md)). | [Image catalog](areas/image-catalog.md) |
| `DockerInstance` | A configured Docker Engine endpoint; optionally has one `PortainerEndpoint`. | [Docker instances](areas/docker-instances.md) |
| `PortainerEndpoint` | Portainer connection details for a `DockerInstance`. | [Container actions](areas/container-actions.md) |
| `ContainerSnapshot` | A discovered container at a point in time, with its `UpdateAssessmentStatus`. | [Docker instances](areas/docker-instances.md) |
| `ScanRun` | A persisted scan execution (type/status/trigger), optionally scoped to an `ObservedImage` or `DockerInstance`. | [Scan engine](areas/scan-engine.md) |
| `UpdateFinding` | A detected update (subject `ImageVersion` → optional recommended `ImageVersion`), linked to an `ObservedImage` and/or `ContainerSnapshot`. | [Update detection](areas/update-detection.md) |
| `TagCandidate` | One ranked candidate tag belonging to an `UpdateFinding`. | [Update detection](areas/update-detection.md) |
| `VulnerabilityFinding` | A CVE/advisory against an `ImageVersion` (severity, fix status, CVSS). | [Vulnerabilities](areas/vulnerabilities.md) |
| `ContainerActionRun` | The audit record of an action executed through Portainer: start, stop or restart of a container (a stack redeploy and a service update are stored types only). | [Container actions](areas/container-actions.md) |
| `RuntimeContainerTagSelection` | The tag and digest a user pinned for a runtime container; a runtime scan evaluates the container against it. | [Update detection](areas/update-detection.md) |
| `DockerInstanceResourceSample` / `RuntimeContainerResourceSample` | Instance-level and per-container CPU/memory/network time series. | [Docker instances](areas/docker-instances.md) |
| `SignInSession` | A stored sign-in session: random key, encrypted ticket and expiry ([decision 0121](decisions/0121-sessions-and-the-keys-that-protect-them-are-kept-in-the-database.md)). | [Sign-in](areas/sign-in.md) |
| `DataProtectionKey` | The platform's data protection keys, written only with sign-in enabled. | [Sign-in](areas/sign-in.md) |

Every enum used by these entities lives alongside them in the `Entities`
namespace. Entity enums are stored as their integer number, and the number of a
removed member is never reused ([0055](decisions/0055-entity-enum-members-nothing-produces-are-removed-and-their-numbers-are-never-reused.md)).

### 5.2 Repositories vs. Queries

The `Repositories\` and `Queries\` folders are deliberately split by
read/write intent, not by entity:

- **`Repositories\` — `IImageCatalogRepository`.** The single write-side
  entry point for the `RegistryRepository`/`ImageVersion` catalog. Its
  get-or-create methods enforce catalog uniqueness, including a race-retry
  path for concurrent get-or-create calls, so scanners never create
  duplicate catalog rows ([Image catalog](areas/image-catalog.md)). This is
  the only repository in the project — no entity outside the catalog
  needed one.
- **`Queries\` — `ILiveImageInventoryQueryService`,
  `ISharedBaseImageQueryService`, `CurrentContainerSnapshotQuery`.** Read-only, multi-entity, page-shaped
  projections that return plain DTOs instead of tracked entities and don't
  naturally belong to any single entity's repository.
  `ILiveImageInventoryQueryService` is the shared definition of "still
  relevant" that cleanup uses to decide what history to keep
  ([Scan engine](areas/scan-engine.md)). `CurrentContainerSnapshotQuery` is the shared definition of the currently
  known containers, read over the caller's context by the view service, the live-image inventory and the inventory
  gauge ([0057](decisions/0057-currently-known-containers-are-resolved-by-one-query-in-the-data-layer.md)).

### 5.3 Migrations

Current migrations, in order: `InitialCreate` → `Update1` → … → `Update8`
(latest). New migrations follow the `Update{N}` naming convention described
in [AGENTS.md](../AGENTS.md#project-configuration); `Design\
DockerUpdateGuardDbContextFactory` provides the design-time `DbContext` for
`dotnet ef` tooling.

## 6. Integration clients

Each external system has one hand-written client behind a narrow interface
— there is no dependency on `Docker.DotNet`, a Portainer SDK, or a Trivy
client library. Clients return plain DTOs wrapped in
`ExternalOperationResult<T>` (`Infrastructure\ExternalOperationResult{T}.cs`)
for expected failure modes, created through the factories of the static `ExternalOperationResult`
(`Infrastructure\ExternalOperationResult.cs`); a non-success result is passed on as a result of
another payload type with `PropagateFailure`, and orchestrators branch on that status instead
of on exceptions. The outcomes are specified
in [Integration failures](areas/integration-failures.md).

| Client | Talks to | Area |
| --- | --- | --- |
| `DockerInstanceClient` (`Docker\`) | Docker Engine HTTP API over `http(s)://`, `tcp://`, `unix://` and `npipe://`, one hand-built `HttpClient` pooled per connection config; an operation negotiates the Engine API version when its first request under 1.41 is refused with `400`. | [Docker instances](areas/docker-instances.md) |
| `DockerHubClient` (`DockerHub\`) | Docker Hub REST API **and** the OCI Distribution v2 API (`registry-1.docker.io`); implements both `IDockerHubClient` and the generic `IRegistryMetadataClient`, because Docker Hub is both a metadata API and an OCI registry. | [Registries](areas/registries.md) |
| `OciRegistryClient` (`Images\`) | Any other OCI Distribution v2 registry. | [Registries](areas/registries.md) |
| `PortainerClient` (`Portainer\`) | Portainer REST API (API key or JWT login): the capability check with the verified environment, the container lookup by ID and the start, stop and restart of a container, all answered as `ExternalOperationResult`; each request runs under its own deadline on the injected `TimeProvider`, a stop or restart under 300 seconds plus the request timeout ([0037](decisions/0037-stop-and-restart-requests-wait-up-to-300-seconds-beyond-the-request-timeout.md)). The one exception: the environment list requested after an unknown configured environment shares the deadline of the environment check ([0103](decisions/0103-an-unknown-portainer-environment-lists-the-available-ones.md)). | [Container actions](areas/container-actions.md) |
| `TrivyVulnerabilityProvider` (`Vulnerabilities\`) | Trivy CLI (external process via `IProcessRunner`), client mode against a Trivy server; after a scan timed out on Trivy's Java DB, `TrivyJavaDbDownloadBackgroundService` downloads it through the same CLI. | [Vulnerabilities](areas/vulnerabilities.md) |
| `DockerScoutVulnerabilityProvider` (`Vulnerabilities\`) | Docker Scout / Docker Hub HTTP API through the named client `DockerScout`; checks the digest of an image reference against the tag through `IRegistryMetadataService` in a scope of its own ([0031](decisions/0031-docker-scout-assesses-a-digest-only-while-its-tag-still-points-to-it.md)). | [Vulnerabilities](areas/vulnerabilities.md) |
| `DefaultVulnerabilityProvider` (`Vulnerabilities\`) | — (no-op fallback selected by `IVulnerabilityProviderResolver` when scanning is disabled). | [Vulnerabilities](areas/vulnerabilities.md) |

`RegistryMetadataService` is the dispatcher in front of
`IRegistryMetadataClient`: it holds every registered client and picks the
first whose `CanHandle(registry)` matches, falling back to
`NullRegistryMetadataClient` (an `Unsupported` sentinel) — adding a new
registry type means adding one more `IRegistryMetadataClient`
implementation, not touching the dispatcher.

`TransientHttpRetryHandler` (`Infrastructure\`) is attached to the
typed/named `HttpClient`s registered in the composition root (§3). The
Docker Engine client creates its `HttpClient`s without
it. The retry policy is specified in
[Integration failures](areas/integration-failures.md#retry-of-transient-http-failures).
In the Docker Hub and OCI registry clients, `RequestDeadlineHandler` (`Infrastructure\`) sits outside `TransientHttpRetryHandler` and bounds a
request together with the read of its response body by `RequestTimeoutSeconds`
([0039](decisions/0039-a-registry-request-and-the-read-of-its-response-body-share-one-deadline.md),
[Registries](areas/registries.md#request-timeout)).
The singleton `LoginRetryAfterRegistry` (`Infrastructure\`) remembers, per login URL and user name, the window a 429's
`Retry-After` named, so the Docker Hub client, the Docker Scout provider and the Portainer client send no login inside
it ([Integration failures](areas/integration-failures.md#logins-inside-a-retry-after-window),
[0022](decisions/0022-a-logins-retry-after-window-is-remembered-process-wide.md)).
The singleton `DockerHubAccessTokenCache` (`DockerHub\`) holds the Docker Hub web API token for all scopes
([Registries](areas/registries.md#authentication),
[0023](decisions/0023-the-docker-hub-web-api-token-is-cached-process-wide-per-credentials.md)).
The singleton `DockerHubRequestLimiter` (`DockerHub\`) bounds the Docker Hub requests in flight for the whole process, the Docker Scout provider's Docker Hub login
included
([Registries](areas/registries.md#docker-hub-request-budget-and-parallelism),
[0030](decisions/0030-docker-hub-request-parallelism-is-limited-process-wide-and-follows-reloads.md)).

## 7. Domain / orchestration layer and the scan engine

`src\DockerUpdateGuard\Images` is the largest folder in the project and is
where integration-client DTOs turn into persisted findings. Clients never
touch `DockerUpdateGuardDbContext` directly; orchestrators do:

```mermaid
flowchart TD
    subgraph Clients["Integration clients (§6)"]
        DHC[DockerHubClient / OciRegistryClient]
        DIC[DockerInstanceClient]
        VP[IVulnerabilityProvider]
    end

    subgraph Domain["Orchestration (Images\)"]
        RMS[RegistryMetadataService]
        UDS["UpdateDetectionService<br>(pure evaluation)"]
        VTH["VersionTagResolutionHelper<br>(semver / tag comparison)"]
        ISO[ImageScanOrchestrator]
        RCSO[RuntimeContainerScanOrchestrator]
        VES[VulnerabilityEnrichmentService]
        BIR["IBaseImageResolver<br>(registry labels)"]
    end

    subgraph Persistence["DockerUpdateGuard.Data"]
        ICR[IImageCatalogRepository]
        DB[(PostgreSQL)]
    end

    DHC --> RMS --> ISO
    DIC --> RCSO
    VP --> VES
    ISO --> UDS --> VTH
    ISO --> BIR
    ISO --> ICR
    RCSO --> UDS
    RCSO --> ICR
    VES --> ICR
    ICR --> DB
```

- **`IUpdateDetectionService` (`UpdateDetectionService`)** is a pure
  evaluator (no network or database I/O) over an image reference and its
  tags, and **`VersionTagResolutionHelper`** is the tag-comparison engine
  behind it, so update logic — including the deliberately conservative
  major-upgrade gating — can be unit-tested without mocking HTTP or the
  database. The rules themselves are in
  [Update detection](areas/update-detection.md). For a pinned container the runtime scan looks the pinned tag up in the
  registry and passes the answer to the evaluator as plain data.
- **`IBaseImageResolver`** (registered as `RegistryBaseImageResolver`)
  resolves base images from registry image labels; **`IDerivedBaseRuntimeDetector`**
  infers a .NET/nginx runtime from environment variables (and, for runtime
  containers, image history), which `IDotNetReleaseMetadataService`/
  `INginxReleaseMetadataService` compare against upstream release feeds.
  This covers images without a useful base-image label, at the cost of only
  recognizing the two runtimes it has explicit rules for
  ([Base images](areas/base-images.md)).
- **`IObservedImageManagementService` (`ObservedImageManagementService`)**
  holds the state changes a user makes to an observed image (disable, enable,
  delete, restore) and starts the manual scan after enabling or restoring
  ([Image catalog](areas/image-catalog.md#observed-images)). The UI resolves it
  from a scope of its own per action.
- **Scan guards.** `ImageScanOrchestrator`,
  `RuntimeContainerScanOrchestrator` and `VulnerabilityEnrichmentService`
  guard their subjects (observed image, Docker instance, image version, plus
  the stale-finding deactivation of a full refresh) with static
  `KeyedScanLock` registries — per-key `SemaphoreSlim`s retained only while
  held or awaited, not a database lock: a same-process concurrency guard,
  not a multi-instance one (§11, [Scan engine](areas/scan-engine.md),
  [decision 0038](decisions/0038-runtime-container-scans-and-vulnerability-results-wait-for-a-per-subject-guard-in-the-process.md)).
- Orchestrators write directly to `DbContext` sets (`UpdateFindings`,
  `ImageRelationships`, `ScanRuns`) for their own aggregates, and go
  through `IImageCatalogRepository` only for the shared, dedup-sensitive
  `RegistryRepository`/`ImageVersion` catalog.

## 8. Background job engine

All seven scheduled jobs derive from `ScheduledBackgroundService`
(`Images\ScheduledBackgroundService.cs`), a template-method
`BackgroundService`: subclasses supply `GetIntervalAsync(CancellationToken)` and
`ExecuteCoreAsync`, optionally `ExecuteStartupAsync` (runs once before the
loop) and override `ShouldExecuteImmediately()` (default `true`). The base
class takes an initial interval and a `TimeProvider` (used for the wait),
re-evaluates `GetIntervalAsync(CancellationToken)` every iteration, passing
it the stopping token (so config-reload changes apply live), creates a DI scope per run, and catches and logs exceptions from
`ExecuteCoreAsync`, so a failing run does not end the job. A failing
`GetIntervalAsync(CancellationToken)` (an invalid reloaded configuration, a database error) is
caught and logged as a warning too and the job keeps its last known interval,
so neither the job nor the host stops
([decision 0025](decisions/0025-a-failing-interval-lookup-keeps-the-jobs-last-known-interval.md)).

| Job | Does |
| --- | --- |
| `DockerInstanceDiscoveryBackgroundService` | Reconciles configured Docker instances against the DB. |
| `DockerHubAccountImageDiscoveryBackgroundService` | Discovers repositories/images under the configured Docker Hub account. |
| `OwnImageBaseRefreshBackgroundService` | Scans all enabled observed images (`ImageScanOrchestrator.ScanAllAsync`) on a dynamic interval. |
| `RuntimeContainerRefreshBackgroundService` | Scans running containers (`RuntimeContainerScanOrchestrator.ScanAllAsync`). |
| `ResourceStatisticsRefreshBackgroundService` | Samples Docker instance/container CPU/memory/network usage. |
| `VulnerabilityRefreshBackgroundService` | Refreshes CVE findings via the resolved `IVulnerabilityProvider`. |
| `ScanCleanupBackgroundService` | Repairs stale `Running` scan rows on startup, then purges history past retention and expired sign-in sessions. |

Beside them runs `TrivyJavaDbDownloadBackgroundService` (`Vulnerabilities\`), a
plain `BackgroundService` without an interval: it downloads Trivy's Java DB
when the Trivy provider requests it through `ITrivyJavaDbDownload`, one
download at a time, and writes no scan run
([Vulnerabilities](areas/vulnerabilities.md#trivy)).

Intervals and their configuration keys, the dynamic own-image interval that
stretches with the number of observed images to stay within the Docker Hub
request budget, overlap rules, scan-run statuses, crash recovery and
retention are specified in [Scan engine](areas/scan-engine.md). Docker Hub
traffic is shaped by that schedule, by a per-client concurrency limit and
by the transport retry (§6); none of them counts requests. Their exact
behavior is in [Registries](areas/registries.md).

## 9. UI layer

Blazor Server (**Interactive Server** render mode, applied at the `App`
root — no WebAssembly, no Auto mode) with **MudBlazor** as the component
library, plus a hand-rolled CSS token layer (`wwwroot\app.css`) on top of it.
Pages, routes and what each page shows or triggers are specified in
[Web UI](areas/web-ui.md); the shared frame in
[Layout and navigation](areas/layout-navigation.md); the list and detail page layouts in
[List pages](areas/list-pages.md) and [Detail pages](areas/detail-pages.md).

- **Design tokens** (`wwwroot\app.css`) are the `--dug-*` custom properties
  for colors, radii, font stacks (text, display and monospace), the transition and the browser's color scheme. The light values sit in
  `:root`; the dark values sit in one block with the selector
  `:is(.dug-dark, :root:has(.dug-dark))`, which applies while the layout
  carries `dug-dark` and reaches the whole document, so menus, popovers and
  dialogs that MudBlazor renders beside the layout take the dark values too
  ([decision 0077](decisions/0077-the-dark-theme-tokens-apply-to-the-whole-document-while-the-layout-is-dark.md)).
  Outside the two token blocks, colors, radii other than `0` and `50%` and
  font families other than `inherit` are token references, with no blur,
  gradient or drop shadow; font sizes and spacing are literal
  ([decision 0096](decisions/0096-outside-the-token-blocks-colors-radii-and-font-families-are-token-references.md)).
- **Fonts** are self-hosted from `wwwroot\fonts` and declared with
  `@font-face` and `font-display: swap`: Inter for text and Space Grotesk
  (variable latin subset, with its SIL Open Font License text) for page
  titles, entity names and figures. `App.razor` preloads both files under
  the address the stylesheet loads them from, so each is requested once
  ([decision 0095](decisions/0095-fonts-are-preloaded-under-the-plain-address-the-stylesheet-loads-them-from.md)); the
  page loads no font or style from another host.
- **MudBlazor theme** is the private `_theme` of `MainLayout`; it repeats
  the token values, and a test compares each palette color, font stack and
  the radius with its token: a 6 px default radius, the Inter stack as default font with
  Space Grotesk for headings `h1`–`h4`, 14 px text with a line height of
  1.45, both palettes with the token colors, the page ground color as
  contrast text of the dark status colors, and all 26 elevation shadows set
  to `none`
  ([decision 0078](decisions/0078-mudblazor-elevation-shadows-are-switched-off-in-the-theme.md)).
  A `MudLink` with a project class sets MudBlazor's `Default` color so the class decides its color
  ([decision 0093](decisions/0093-links-styled-by-a-project-class-set-mudblazors-default-color.md)).

- **Layout** (`Components\Layout`): `MainLayout` owns the sticky header, the
  temporary drawer and the navigation state (the optional entries and the
  display version, evaluated once per page load and persisted for the
  interactive render); `NavMenu` renders that state as the header row and as
  the drawer list. CSS shows the row from 1360 px and a drawer below it, and
  the layout closes an open drawer when the window reaches 1360 px
  ([decision 0081](decisions/0081-the-navigation-row-shows-from-1360-px-and-a-drawer-below.md)). It also moves
  focus into the drawer when it opens and back to the menu button on Escape, and makes the header and the page content
  inert while the drawer is open
  ([decision 0090](decisions/0090-the-open-drawer-makes-the-page-content-inert-and-moves-focus-in-and-out-itself.md)).
  `App` renders the static `ConnectionNotice` outside the interactive routes, and `ConnectionReadyMarker`, the last
  child of `MainLayout`'s shell, hides it after the first interactive render
  ([decision 0102](decisions/0102-the-connection-notice-is-revealed-by-the-stylesheet-until-an-interactive-render-marks-the-page.md)).
  `App` also renders the static `CircuitErrorNotice`, the element `#blazor-error-ui` that `blazor.web.js` reveals when
  the circuit ends on an unhandled error; `app.css` keeps it invisible beside the connection notice until that marker
  exists
  ([decision 0105](decisions/0105-the-circuit-error-notice-is-the-frameworks-error-element-and-yields-to-the-connection-notice.md)).
  With a signed-in user `MainLayout` adds `UserMenu` and widens the row's breakpoint to 1600 px
  ([decision 0123](decisions/0123-with-a-session-the-navigation-row-shows-from-1600-px.md)); `SessionGuard` ends a page
  whose session has ended ([decision 0122](decisions/0122-a-page-is-bound-to-the-session-it-was-opened-under.md)).
  Without a session the layout shows only the brand link and the page, without a render mode.
- **Pages** (`Components\Pages`) have one `@page` route each.
- **`IApplicationViewService` (`UI\ApplicationViewService`)** is the single
  facade every page depends on. It maps `DockerUpdateGuard.Data` entities
  into `*ViewData` DTOs (`UI\`) — pages never query
  `DockerUpdateGuardDbContext` or the repositories/query services
  directly. This keeps EF Core change-tracking and entity shapes out of
  the component tree, at the cost of `ApplicationViewService` being a
  fairly wide surface (one method per page/section).
- **`Components\Common`** holds cross-page building blocks: loading
  skeletons (the detail page skeleton among them), the vulnerability
  widgets shared between the image and container detail pages,
  the vulnerability list cell shared by the My Images, Observed Images and
  Runtime Containers lists and its status chips, which the Base Images list
  and the image detail pages show too,
  `ImageDetailView`, which renders the loaded state of both image pages
  (`MyImageDetail` and `ObservedImageDetail` stay thin pages with their own
  route, loading, persisted state and failure handling,
  [decision 0085](decisions/0085-the-two-image-detail-pages-render-one-shared-view-and-keep-their-own-routes.md)),
  the resource usage cells (current CPU, memory and network values with their
  history charts) shared by the Runtime Container detail, the Docker Instance
  detail and the Docker Instances list, the update findings, base image chain and scan history tables (the latter
  on My Image detail only, through `ImageDetailView`) and the
  container cell shared by the detail pages and lists,
  `ObservedImageStateControl`, the state buttons of an observed image with
  their confirmation and feedback, used by both image lists and
  `ImageDetailView`
  ([decision 0109](decisions/0109-an-observed-image-records-why-it-is-not-tracked-beside-its-enabled-flag.md)),
  `MessagePanel` of the
  error and not-found pages, the
  `ContainerActionConfirmation` dialog, the resource history chart (SVG paths
  from one path builder shared with the Runtime Containers list,
  [decision 0083](decisions/0083-resource-histories-are-drawn-as-svg-sparklines-from-one-shared-path-builder.md)),
  the table pager shared by the Vulnerabilities page and the vulnerability findings table
  ([decision 0099](decisions/0099-the-vulnerability-findings-table-pages-with-the-vulnerabilities-pages-pager.md)),
  the severity bar, page header and section panel, and the status chip and
  scan status indicator, which take their tone from `UI\StatusToneFormatter`
  ([decision 0079](decisions/0079-statuses-map-to-tones-in-one-mapping-beside-the-chip-colors-of-unconverted-pages.md)),
  which is the only status mapping since the last page conversion.
- **`IContainerActionService` (`Portainer\ContainerActionService`)** backs
  the *Container actions* section of `RuntimeContainerDetail`. It is a
  singleton that opens its own `IServiceScopeFactory` scope for every
  database step, never the circuit's `DbContext` or the page's lifetime, so an
  action outlives the browser connection that started it; it holds the
  process-wide set of containers with an action in progress
  ([decision 0036](decisions/0036-one-container-action-at-a-time-per-container-guarded-in-the-process.md)),
  writes the action run before Portainer is contacted and finalizes it
  afterwards ([Container actions](areas/container-actions.md#action-runs)).
  The page passes it the signed-in user; the singleton `ContainerActionAccess` decides from the settings read at
  startup whether that user may act and which requester the run records
  ([Container actions](areas/container-actions.md#who-may-run-actions)).
  The page asks it for the availability on the interactive render only and
  opens the confirmation dialog through MudBlazor's `IDialogService`.
- **`DashboardRefreshState`** is a small singleton pub/sub class that
  manual-scan actions in the UI use to signal open Dashboards to refresh
  without a full page reload.

## 10. Telemetry

`DockerUpdateGuard.Telemetry.AddDockerUpdateGuardTelemetry` wires
OpenTelemetry logging, tracing, and metrics, exported over a single OTLP
exporter. A custom `ActivitySource` and `Meter` live in the telemetry
project (`DockerUpdateGuardTelemetry`, `TelemetryActivityNames`);
`ApplicationTelemetry` in the host project owns the application-specific
instruments. Logging is structured, via `ILogger<T>` and source-generated
`[LoggerMessage]` partial classes. The clients under `Docker/`,
`DockerHub/`, `Portainer/` and `Vulnerabilities/` and the retry handler
in `Infrastructure/` each have their own `*Logging.cs`; the host, `Images/`
and the components share `HostLoggingExtensions.cs`,
`Images/ImageHostLoggingExtensions.cs` and
`Components/ComponentLoggingExtensions.cs`. The CA1848 analyzer rule
rejects ad-hoc `_logger.LogInformation(...)` calls. Switches, export conditions,
the emitted span and instrument names, and when the inventory gauges
refresh are specified in [Telemetry](areas/telemetry.md). The container
action service emits one internal `portainer.action` span per action and
its own log events (`ContainerActionServiceLogging.cs`).

## 11. Security posture and operating assumptions

These are observed characteristics of the current implementation; the
details are in [Hosting and configuration](areas/hosting.md) and the areas
it links:

- **No authentication or authorization unless sign-in is enabled.** The sign-in is the recommended protection of the
  UI ([steps with Keycloak](../INSTALL.md#sign-in-with-keycloak-example)). Disabled, the default, the application is
  meant to be deployed behind network-level access control (private network,
  VPN, or a reverse proxy that terminates auth) — a deployment
  responsibility, not something the app enforces. Enabled, every page and the UI connection need a session at an
  OpenID Connect provider, and container actions need a configured role ([Sign-in](areas/sign-in.md),
  [decision 0120](decisions/0120-the-application-signs-users-in-itself-at-any-openid-connect-provider.md)). See
  [SECURITY.md](../SECURITY.md) for the vulnerability-reporting process.
- **Host names are accepted unrestricted unless the deployment sets
  `AllowedHosts`**, its protection against DNS rebinding; the compose files
  pass it through from `.env` and leave it unset without a value
  ([Hosting and configuration](areas/hosting.md#security-posture),
  [decision 0065](decisions/0065-allowed-host-names-stay-open-by-default-and-optional-in-the-compose-files.md)).
- **Enabling Portainer on a Docker instance lets UI users start, stop and
  restart that instance's containers**: without sign-in anyone who reaches the UI, with it users with the configured
  role. Every action asks for confirmation, is checked again on the
  server (with sign-in the role first, then instance enabled, Portainer enabled, the container in the latest
  runtime scan, no other action in progress, the container addressed by its
  snapshot's ID) and is recorded as a run with its requester (`UI` without sign-in, else the user's name); the
  perimeter or the role above is what restricts who can do it
  ([Container actions](areas/container-actions.md),
  [Hosting and configuration](areas/hosting.md#security-posture)).
- **Forwarded headers are believed only from configured senders and loopback**, and only when
  `DockerUpdateGuard:ForwardedHeaders` is enabled; the pass is the application's own, with options of its own
  ([Hosting and configuration](areas/hosting.md#reverse-proxy),
  [decision 0119](decisions/0119-forwarded-headers-are-believed-only-from-configured-senders-in-a-pass-of-our-own.md)).
- **No health-check or rate-limiting endpoints** are registered.
- **Single-instance assumption for the scan engine.** The advisory lock
  (§3) serializes *migrations* across concurrently starting instances, but
  the background jobs and the in-memory scan guards
  (§7) are not distributed — running more than one instance against the
  same database duplicates scan work rather than coordinating it; catalog
  writes stay correct via `IImageCatalogRepository`'s race-retry. The
  container action service's in-process guard (§9) and the startup
  reconciliation of interrupted action runs (§3) rest on the same
  assumption: a second instance would neither see the first one's actions in
  progress nor spare its open runs from being reconciled.
- **Container runs as a non-root user** (UID 64000, GID 0) so a
  group-owned, root:root Docker socket bind-mount stays readable without
  running the process as root; see
  [src/DockerUpdateGuard/Dockerfile](../src/DockerUpdateGuard/Dockerfile).
  Mounting the host's Docker socket is nonetheless root-equivalent on the
  host and inherent to the feature. CA certificates mounted at `/app/certs`
  are trusted through a private directory under `/tmp` appended to
  `SSL_CERT_DIR`, so the import needs neither root nor write access to the
  system trust store; see
  [0011](decisions/0011-mounted-ca-certificates-use-a-private-cert-dir.md) and
  [Hosting and configuration](areas/hosting.md).
- **Secrets in configuration.** Docker Hub PAT, Portainer credentials/API
  token, private registry passwords and the database password are plain configuration values. Trivy gets the
  credentials of a private registry in a Docker configuration file of the single scan, named by `DOCKER_CONFIG`
  ([record 0118](decisions/0118-private-registry-credentials-reach-trivy-through-a-docker-configuration-of-the-scan.md)).
  `SkipCertificateValidation` (Docker instances) and `AllowInsecureHttp`
  (Portainer) exist for trusted/self-signed/local setups; how each is
  validated and reported is in [Docker instances](areas/docker-instances.md)
  and [Container actions](areas/container-actions.md). URLs with user info
  are logged, stored and shown with it masked as `***`, and Trivy's error output is withheld when `TrivyBaseUrl`
  contains an `@` or the scan got registry credentials, and the Trivy server address reaches the Trivy process in its environment (`TRIVY_SERVER`), not
  on its command line
  ([Telemetry](areas/telemetry.md), [record 0005](decisions/0005-urls-are-output-with-user-info-masked.md)).
  A configured URL whose `@` is not the separator of a non-empty user info fails validation, so credentials cannot
  be sent to a different host than the one written after the `@`
  ([record 0012](decisions/0012-configured-urls-are-rejected-when-an-at-sign-is-not-their-user-info-separator.md)).
- **Failure messages carry fixed reasons.** Integration clients and the scan orchestrators never put an exception's
  message into a result or a scan run, and the pages never show one for a failed user action or page load
  ([Web UI](areas/web-ui.md#limits-and-errors)); they report a fixed reason and log the exception
  ([Integration failures](areas/integration-failures.md#fixed-failure-reasons),
  [record 0009](decisions/0009-integration-results-carry-fixed-failure-reasons.md)). Remote text a message
  carries (body excerpts, reason phrase, rejected origin, Trivy's last error line, Docker Scout's unknown severity) passes one helper,
  `Infrastructure\ResponseBodyExcerpt`, which bounds it and replaces its control characters; the text fields the
  clients read from remote answers get the same replacement, without a cut, where they are read
  ([record 0009](decisions/0009-integration-results-carry-fixed-failure-reasons.md)). External JSON is parsed through
  `Infrastructure\ExternalJson` (beneath `RemoteJsonDocument`), whose parse failures carry a fixed message with the
  position only ([record 0045](decisions/0045-json-parse-failures-of-external-data-carry-a-fixed-message-with-their-position.md)).
  Names and image references read from remote sides are held to their grammars and stored lengths where they are read,
  or cut where they are display names; the registry request builders refuse `.` and `..` path segments of any
  reference or digest, and the OCI request builder a registry that is not a host with an optional port
  ([record 0014](decisions/0014-registry-tag-names-and-digests-are-validated-where-they-are-read.md)).
  The configured Docker Hub user name, the path segment of the account listing, must be a Docker Hub user name to pass
  validation ([record 0018](decisions/0018-the-docker-hub-user-name-is-validated-as-a-namespace-at-startup.md)).
- **Pagination stays on its origin.** `DockerHubClient`, `OciRegistryClient`
  and `DockerScoutVulnerabilityProvider` follow a next-page link only on the
  origin of the listing (`Infrastructure\PaginationLinkGuard`), so a remote
  side cannot send the Docker Hub bearer token, or any request, to another
  host; any other link ends the call *failed*. The three clients' listings also
  end *failed* at a link that repeats a page already read or after
  `PaginationLinkGuard.MaxListingPages` pages
  ([0024](decisions/0024-registry-listings-stop-failed-after-a-page-cap.md),
  [0047](decisions/0047-the-docker-scout-listing-stops-failed-at-a-repeated-link-or-after-the-shared-page-cap.md)).
  The rule is in
  [Registries](areas/registries.md#pagination-links), the reasoning in
  [0004](decisions/0004-pagination-follows-only-same-origin-links.md).

## 12. Testing architecture

Test framework, project structure, and conventions (MSTest, NSubstitute,
bUnit + MudBlazor via `BlazorTestContextFactory`, EF Core InMemory vs.
SQLite, naming, `[DataRow]`-over-branching, mandatory assertion messages)
are fully specified in [docs/UNIT_TESTS.md](UNIT_TESTS.md) and
[docs/CONTRIBUTING.md](CONTRIBUTING.md); the two test projects mirror
the two production projects that matter for this split:

- `DockerUpdateGuard.Tests` — host/UI/domain layer, EF Core **InMemory**.
- `DockerUpdateGuard.Data.Tests` — data layer, EF Core against a real
  **SQLite** database (`Data.SqliteTestDatabase`), so migrations and
  queries are exercised against a real relational provider rather than a
  test double — closer to an integration test for that layer.

## 13. Build, CI, and deployment

- **Formatting/build/test**: `reihitsu-format`, `dotnet build`, `dotnet
  test` as listed in [`.squad/stack.md`](../.squad/stack.md).
- **CI** (`.github/workflows/ci.yml`): on every push to `main` and every
  pull request — restore, format check, build, test with coverage, and
  (when `SONAR_TOKEN` is available, i.e. not on forked/Dependabot PRs)
  SonarQube Cloud analysis; a separate `decision-records` job runs
  `.squad/tools/decision-check.py` on the full history and tags, so a
  released decision record can change nothing but its status.
  `.github/workflows/codeql.yml` runs CodeQL
  separately, for C# and for the GitHub Actions workflows.
- **Release** (`.github/workflows/release.yml`): triggered by pushing a
  `v*.*.*` tag — builds, tests, then builds and pushes the multi-stage
  Docker image (tagged with the version and `latest`) to Docker Hub
  (`networlddev/dockerupdateguard`) and writes auto-generated notes into
  the GitHub Release, creating it when only the tag was pushed. It reads the runtime base image from the
  Dockerfile's `BASE_RUNTIME` default, pulls it for its bare digest (`sha256:…`,
  with the repository prefix of the `RepoDigests` entry stripped) and passes both as build arguments, so the
  `org.opencontainers.image.base.name` and `org.opencontainers.image.base.digest` labels name the same image.
- **Container image**
  (`src/DockerUpdateGuard/Dockerfile`): multi-stage — SDK build stage,
  a `trivy` CLI stage copied in from the official Trivy image (so the
  Trivy provider works out of the box against a separately-run Trivy
  *server*), and an Alpine ASP.NET runtime stage running as the non-root
  user described in §11; see [Hosting and configuration](areas/hosting.md).
- **Deployment tiers** (`docs/docker-compose.{minimal,trivy,full}.yml`,
  walked through in [INSTALL.md](../INSTALL.md)): minimal
  (app + PostgreSQL), + Trivy server, or + a full Grafana OTel-LGTM stack
  (collector + Grafana + Loki + Tempo + Prometheus/Mimir) for the OTLP
  telemetry described in §10. All three tiers use the same published
  image; nothing about the application changes between tiers beyond
  configuration. Beside the three tiers, `docs/docker-compose.keycloak.yml` is
  an example of the sign-in, not for production: the minimal tier plus a
  Keycloak server ([INSTALL.md](../INSTALL.md#sign-in-with-keycloak-example)).

## 14. Key design decisions

Summarized here for quick reference; details are in the sections above.

| Decision | Rationale evidenced in the code |
| --- | --- |
| Blazor Server (Interactive Server), not WebAssembly | Keeps all data access server-side against `DockerUpdateGuardDbContext`; no separate public API surface is needed since there is no WASM client to serve one to. |
| Hand-written HTTP clients instead of `Docker.DotNet`/a Portainer SDK/a Trivy client library | Each client only needs a small slice of its target API — see §6 for what each one covers. |
| Trivy runs as an external CLI process (`IProcessRunner`), not an HTTP client to a Trivy server API | The image is scanned locally by the CLI in client mode; the configured Trivy server holds the vulnerability database and the per-layer results and matches the packages ([Vulnerabilities](areas/vulnerabilities.md#trivy)). |
| Update detection (`IUpdateDetectionService`) and tag comparison (`VersionTagResolutionHelper`) are pure, I/O-free | Lets the update-recommendation logic — including the deliberately conservative major-upgrade gating — be unit-tested exhaustively without mocking HTTP or the database. |
| One shared `IImageCatalogRepository` for the `RegistryRepository`/`ImageVersion` catalog, but no repository for any other entity | Only the catalog has a get-or-create-with-dedup concern that benefits from a single enforced entry point (§5.2); other entities are written directly by the orchestrator that owns them. |
| PostgreSQL advisory lock around migrations, but no distributed lock around scanning | Migrations are unsafe to run concurrently and are cheap to serialize once at startup; duplicate concurrent scans are wasteful but not unsafe (§11), so they were not made distributed. |
| Sign-in in the app is optional and off by default, with one role, for container actions | Disabled, the app assumes a trusted network perimeter (reverse proxy, VPN, private network); enabled, it signs users in itself at any OpenID Connect provider (§11, [decision 0120](decisions/0120-the-application-signs-users-in-itself-at-any-openid-connect-provider.md)). |
<!-- project:end architecture -->

## Development process

This repository is developed with Claude Code: `AGENTS.md` holds the rules every AI coding agent reads, the
skills live under `.claude/skills/` and the squad roles under `.claude/agents/`. Every pull request is reviewed
before it is opened by the read-only reviewer in `.claude/agents/squad-reviewer.md`. The squad skills
(`squad-issue`, `squad-spec`) wrap that review in the bounded pipeline of [`.squad/routing.md`](../.squad/routing.md):
a Lead plans, picks the tier that decides how much of the pipeline runs and owns every decision, tests come
first, the gates run before the review, and every loop limit ends in a Lead decision — only one the Lead cannot
make reaches the human. The stack's commands live in [`.squad/stack.md`](../.squad/stack.md), the project's
guarantees and attack surface in [`.squad/project.md`](../.squad/project.md).

The reasoning behind individual choices is recorded as decision records in [`docs/decisions/`](decisions/README.md),
not here; this document describes how the system works and links a record where a guarantee or flow results
from one.
