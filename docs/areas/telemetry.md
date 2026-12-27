# Telemetry

## Scope

What the application emits about itself as logs, traces and metrics, how each signal is switched on and exported,
which application-specific spans and instruments exist and when they change, and what may never appear in them.
Operators rely on it to monitor the application in an OpenTelemetry backend; dashboards and alerts rely on the
names and attributes stated here.

## Behavior

### Signals and switches

- There are three signals: logs, traces and metrics. Each is switched independently by `Telemetry:EnableLogging`,
  `Telemetry:EnableTracing` and `Telemetry:EnableMetrics`; all three default to `true`.
- When all three are `false`, no OpenTelemetry pipeline is set up at all and the other `Telemetry` keys are not
  validated.
- The platform's console logging is independent of these switches and always active. `Logging:LogLevel` filters apply
  to console output and to exported logs alike (shipped defaults: `Information`, and `Warning` for
  `Microsoft.AspNetCore`).
- The `Telemetry` section is read once at startup; changing it requires a restart.

### Export

- All enabled signals are exported over OTLP to one endpoint, `Telemetry:OtlpEndpoint`. It must be an absolute `http`
  or `https` URI. No transport protocol is configured by the application, so the OTLP exporter's default (gRPC, for
  example `http://collector:4317`) applies. An `@` in it must end a non-empty user info (as in
  [Hosting](hosting.md), *Validation*): `http://user:secret@collector:4317` is accepted,
  `http://admin#secret@collector:4317` is not.
- Without `Telemetry:OtlpEndpoint`, enabled signals are collected in-process but nothing is exported. There is no
  fallback exporter (no console or Prometheus exporter).
- An unreachable or failing collector affects only the export; scanning, the UI and the database are unaffected.

### Resource

Every exported signal carries the same resource:

| Attribute | Value |
| --- | --- |
| `service.name` | `Telemetry:ServiceName` (default `DockerUpdateGuard`); must not be blank while any signal is enabled. |
| `service.version` | The environment variable `DockerUpdateGuard__DisplayVersion` (the container image sets it); otherwise the application's informational version, file version or assembly version, in that order; otherwise `unknown`. |
| `deployment.environment.name` | `Telemetry:Instance`, only when it is set. The shipped `appsettings.json` sets `Production`; there is no built-in default. |

### Traces

- Traces contain a span for every incoming HTTP request and every outgoing HTTP call, plus the application's own
  spans from the source `DockerUpdateGuard`.
- When forwarded headers are enabled ([Hosting](hosting.md#reverse-proxy)), `client.address` of the span of an incoming
  request is the address a trusted proxy forwarded. `network.peer.address` stays the proxy's, and `url.scheme` and
  `server.address` stay as the proxy sent them, because they are recorded before the headers are processed.
- Application spans emitted today:

  | Span name | Kind | Wraps | Attributes |
  | --- | --- | --- | --- |
  | `dockerhub.request` | client | A Docker Hub repository lookup or tag lookup | `docker.image.reference` (the full image reference) |
  | `dockerengine.request` | client | Container discovery on one Docker instance | `docker.instance.name` (the configured instance name) |
  | `portainer.action` | internal | One container action executed from the runtime container page, from the checks to the final status | `docker.instance.name`, `action.type` (`StartContainer`, `StopContainer` or `RestartContainer`), `container.name` (the container's name), `result.status` (the run's status: `Succeeded`, `Failed`, `Cancelled` or `Running`) |

  The `portainer.action` span of a confirmation that finds no snapshot carries no `docker.instance.name`,
  `action.type` or `container.name`; no span carries a credential or a message
  ([Container actions](container-actions.md#action-runs)).

- The span names `scan.run`, `cve.request`, `portainer.request` and `persistence.operation` are reserved for the
  application's source but not emitted (see *Known gaps*).

### Logs

- Exported log records include the category, the formatted message, active scopes and the structured message
  parameters as individual attributes.
- Application log events have fixed event IDs and message templates; the startup and database events are
  `1000`–`1009`, the inventory refresh is `1010` and the sign-in's are `1011`–`1015`. Message parameters are named in PascalCase
  (`{DockerInstanceName}`, `{ImageReference}`, `{StatusCode}`).

### Metrics

- Metrics contain the application's own instruments from the meter `DockerUpdateGuard`, plus the platform's
  instruments for incoming HTTP requests, outgoing HTTP calls and the .NET runtime.
- Scan instruments, recorded once per finished scan run after its final status is known (scan runs are defined in
  [Scan engine](scan-engine.md)):

  | Name | Type | Unit | Recorded |
  | --- | --- | --- | --- |
  | `dockerupdateguard.scans.total` | Counter | — | `+1` for every finished scan run |
  | `dockerupdateguard.scans.failed` | Counter | — | `+1` for every scan run that finished with status `Failed` |
  | `dockerupdateguard.scans.duration` | Histogram | `s` | The run's duration in seconds |

  All three carry `scan.type` (`ObservedImage`, `RuntimeContainer` or `Vulnerability`) and `result.status` (the
  final status, for example `Succeeded`, `Partial` or `Failed`). `scans.failed` counts only runs that produced no
  usable result; a run that ends `Partial` is not a failed run and is counted in `scans.total` only.
- Inventory gauges:

  | Name | Value |
  | --- | --- |
  | `dockerupdateguard.observed_images` | Number of observed images, enabled or not |
  | `dockerupdateguard.runtime_containers` | Number of currently known runtime containers, the set the dashboard and the Runtime Containers page show ([Docker instances](docker-instances.md#container-snapshots)); stopped containers that still exist count, removed ones do not |
  | `dockerupdateguard.base_images.deduplicated` | Number of distinct image versions used as a base image by at least one image |
  | `dockerupdateguard.findings.update.active` | Number of active update findings |
  | `dockerupdateguard.findings.cve.active` | Number of active vulnerability findings |
  | `dockerupdateguard.findings.needs_review.active` | Number of active update findings that are tag recommendations |

- Gauges report the values of their last refresh; observing them never queries the database. They are refreshed:
  - once during startup, before requests are served (see [Hosting](hosting.md));
  - after every finished observed-image scan, runtime-container scan and vulnerability refresh;
  - after every cleanup pass.
- Between refreshes a gauge can lag behind the database, for example after a manual registration that triggers no
  scan.

### Credentials and external data

- Credential values never appear in log messages, log attributes or span attributes: not the Docker Hub PAT, the
  Portainer password or API token, the bearer tokens obtained from Docker Hub, registries, Docker Scout or Portainer,
  the private registry credentials of Trivy scans, nor the database connection string. Request headers and request
  bodies are not recorded. The Trivy process gets credentials in other ways: registry credentials in the scan's Docker
  configuration file, user info of `TrivyBaseUrl` in `TRIVY_SERVER`
  ([Vulnerabilities](vulnerabilities.md#trivy)).
- Database statements are logged without parameter values.
- The sign-in's client secret never appears in a log or span at any level, and authorization codes, tokens and cookie
  values never do in a span, nor in a log at the shipped levels. Setting `Microsoft.AspNetCore` to `Information` or
  lower makes the platform log codes and cookies ([Sign-in](sign-in.md#limits-and-errors)).
- With forwarded headers enabled, the client's address is on the spans of incoming requests. At the log level `Debug`
  for `Microsoft.AspNetCore.HttpOverrides` the platform also logs the address of a sender whose headers were ignored,
  and the text of a forwarded address it cannot parse.
- What logs and spans may carry about external systems: configured instance names, image references (and container IDs and
  names, local image IDs, repository names and the Docker Hub account name taken from remote answers, with their control characters
  replaced, [Integration failures](integration-failures.md#remote-text-fields)), configured base
  URLs with any user info replaced by `***`, the Docker Hub account name, HTTP methods and status codes, the scheme,
  host and port of a rejected next-page link (cut to 300 characters), the bounded excerpt of a remote error response (like the rejected origin, Docker Scout's unknown severity value and Trivy's error messages, with its control characters replaced; [Integration failures](integration-failures.md#excerpts-of-remote-text)), counts, durations, error messages from external tools (Trivy's, of a scan and of the
  Java DB download, only for a `TrivyBaseUrl` without `@`, and not those of a scan that got registry credentials,
  [Vulnerabilities](vulnerabilities.md#trivy)) and, on the error entries of failed
  integration calls, scan steps and user actions, the exception with its message, which can name a registry, Docker or
  database host. The warning of a failed interval lookup of a background job carries the exception too: its message
  can name the database host or hold the configuration validation failures (key names, configured instance names, a
  client certificate path, a registry host that occurs twice). The warnings about a Trivy scan's temporary directory that
  could not be removed, by the scan or at startup, and about a failed startup search for such directories (3439) carry
  the exception too: their messages can name a path in the temporary directory. So do the warnings of a failed Java DB download (3435)
  and of its staging directory that could not be removed (3436): their messages can name a path in Trivy's cache
  directory, when the process cannot be started the configured executable and the working directory, and after an
  invalid configuration reload the configuration validation failures (as above). Retry log lines carry the request URL
  without its user info and query string.
- A JSON parse failure of a remote answer, a token payload, the .NET release index or Trivy's report is logged with a
  fixed message, never the parser's: `Remote JSON is not valid at line <l>, byte <b> (counted from 0)`, with the
  parser's line and byte position in invariant digits, or `Remote JSON is not valid` when the position is unknown. The
  exception has no path and no inner exception, so it carries no remote text; the refusal of a string that does not decode ([Integration failures](integration-failures.md#fixed-failure-reasons)) keeps its own fixed message and its decoding error, which carries no remote text either; the refusal of a registry answer, of a Docker Engine stats or image inspect answer, or of the .NET release index, whose root is not a JSON object carries the fixed message `The remote response is not a JSON object` and no inner exception; the refusal of a Docker Engine container list or image history whose root is not a JSON array carries `The remote response is not a JSON array` and no inner exception. Every parse of external JSON goes through
  `Infrastructure\ExternalJson`. A `Content-Type` charset that cannot be used is refused with the fixed message `The
  character set of the remote response is not valid` and no inner exception. Decision:
  [0045](../decisions/0045-json-parse-failures-of-external-data-carry-a-fixed-message-with-their-position.md).
- HTTP client spans (`url.full`) and the HTTP client log lines carry scheme, host, port and path only, with query
  values as `*`, unless the platform's URI redaction is switched off
  (`DOTNET_SYSTEM_NET_HTTP_DISABLEURIREDACTION`). Decision: [0005](../decisions/0005-urls-are-output-with-user-info-masked.md).

## Limits and errors

- `Telemetry:OtlpEndpoint` with an `@` outside its user info: startup fails with
  `'Telemetry:OtlpEndpoint' has an '@' that does not end its user info; percent-encode '@', '#', '?' and '/' in a user name or password`.
- `Telemetry:OtlpEndpoint` set but not an absolute `http`/`https` URI: startup fails with
  `'Telemetry:OtlpEndpoint' must be an absolute http or https URI`.
- `Telemetry:ServiceName` blank while any signal is enabled: startup fails with
  `'Telemetry:ServiceName' must be configured when telemetry is enabled`.
- Both checks run while services are registered, before the host is built; a failure aborts the process before the
  database is contacted.
- Export failures are handled inside the exporter and are never surfaced to users or scans.

### Known gaps

- Scans, vulnerability provider calls, Portainer requests and persistence have no application span; the reserved span
  names `scan.run`, `cve.request`, `portainer.request` and `persistence.operation` are never emitted. Tracked in [#83](https://github.com/LarsLaskowski/DockerUpdateGuard/issues/83).

## Related decisions

- [0005](../decisions/0005-urls-are-output-with-user-info-masked.md) — URLs are output with their user info masked.
- [0045](../decisions/0045-json-parse-failures-of-external-data-carry-a-fixed-message-with-their-position.md) — JSON parse failures of external data carry a fixed message with their position.
- [0057](../decisions/0057-currently-known-containers-are-resolved-by-one-query-in-the-data-layer.md) — Currently known containers are resolved by one query in the data layer.

## Not here

- Deploying the collector and the Grafana/LGTM stack: `INSTALL.md` and `docs/docker-compose.full.yml`.
- What a scan run is and when scans run: [Scan engine](scan-engine.md).
- What counts as a finding, a tag recommendation or a base image: [Update detection](update-detection.md),
  [Vulnerabilities](vulnerabilities.md), [Base images](base-images.md).
- Secrets in the UI: [Web UI](web-ui.md); secrets in configuration: [Hosting](hosting.md).
- Runtime warnings for `SkipCertificateValidation` and `AllowInsecureHttp`: [Docker instances](docker-instances.md)
  and [Container actions](container-actions.md).
