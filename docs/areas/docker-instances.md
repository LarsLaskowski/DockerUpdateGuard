# Docker instances

## Scope

How DockerUpdateGuard connects to the Docker Engines it watches: the configured instances and their transports, the
read-only Engine calls it makes, the discovery of containers and their runtime status, the container snapshots that
record what ran where, and the CPU, memory and network samples collected per container and per instance. Operators
rely on it to configure engine access safely; the scan engine, update detection, base-image resolution and the UI rely
on the snapshots and samples it produces.

## Behavior

### Configured instances

- Docker instances exist only through configuration: each entry of `DockerUpdateGuard:DockerInstances` is one
  instance. There is no way to add an instance from the UI.
- Per instance the keys are `Name` (required), `BaseUrl` (required), `Enabled` (default `true`), `UseTls` (default
  `false`), `SkipCertificateValidation` (default `false`), `CertificatePath` (optional), `RequestTimeoutSeconds`
  (default `15`) and the optional `Portainer` section (see [Container actions](container-actions.md)).
- The shipped `appsettings.json` configures one enabled instance at index `0`: `Local Docker` on
  `unix:///var/run/docker.sock`. Keys `DockerUpdateGuard__DockerInstances__0__…` override it; in a container it is
  reachable only when the host socket is mounted into it.
- An instance is identified by its trimmed `Name`, compared case-insensitively. Renaming an instance in configuration
  is the removal of the old instance and the creation of a new one.
- The configured `Name` is trimmed of leading and trailing whitespace (inner spaces and case are kept) when the
  configuration is read, on startup and on every reload, before validation. The synchronization, runtime container
  scans, resource collection, container actions, the Engine and Portainer clients, and their messages and log entries
  all use the trimmed name; a whitespace-only name becomes empty and fails validation as a missing name.
- The configured instances are synchronized into the database at startup, on every
  `DockerUpdateGuard:Scanning:DiscoveryIntervalMinutes` tick, and at the start of every runtime container scan and
  every resource-statistics collection (schedules: [Scan engine](scan-engine.md)). A synchronization:
  - creates a record for each new name, with registration source *configuration file*;
  - updates endpoint URI (trimmed `BaseUrl`, its user info masked as `***`), connection kind, enabled flag and `SkipCertificateValidation` of each
    existing one;
  - **deletes** every stored instance whose name is no longer configured, immediately and without waiting for
    retention, together with its scan runs, container snapshots, resource samples, Portainer endpoint and action
    runs. A removed instance is not kept as disabled. Update findings that pointed at a deleted snapshot lose that
    link but are kept.
- A disabled instance (`Enabled: false`) keeps its stored history but is not contacted: no discovery, no inspection,
  no resource sampling. Every Engine call for it answers *not configured*.
- The stored connection kind is derived from `BaseUrl`: `http` → Http, `https` → Https, `tcp` → Https when `UseTls`
  is `true`, otherwise Http, `unix` → UnixSocket, `npipe` → NamedPipe. Any other value is stored as *not set* and an
  enabled instance with it is logged as a warning.

### Transports

- `http://` and `https://` URLs are used as the Engine base address as given.
- `tcp://host:port` is turned into `https://host:port` when `UseTls` is `true`, otherwise `http://host:port`.
  `UseTls` has no effect on any other scheme.
- `unix:///path/to/socket` connects to that Unix domain socket (for example `unix:///var/run/docker.sock`).
- `npipe://server/pipe/name` connects to a Windows named pipe; an empty host or `.` means the local machine, a leading
  `pipe/` segment is optional. A named-pipe URL without a pipe name fails every call for that instance.
- Engine connections never use an HTTP proxy. Connections are pooled per instance and per connection-relevant
  setting (name, `BaseUrl`, TLS, certificate validation, certificate path); pooled TCP connections are renewed after
  at most 5 minutes.
- A connection whose creation failed (for example because the client certificate could not be loaded) is not kept in
  the pool; the next operation for that instance tries to create it again. A working pooled connection keeps the
  certificate it loaded: a file renewed under the same path is read only when that pool entry is rebuilt.
- Each Engine operation (discovery with its image inspects, resource sampling with its stats calls, image inspect,
  image history, host memory) starts with the Docker Engine API version path prefix `v1.41`. Only when its first request
  is answered `400` does it request `/version`, without a version prefix, and read the Engine's `ApiVersion` (newest)
  and `MinAPIVersion` (oldest). Versions have the form `major.minor` and compare by number; a missing or unreadable
  `MinAPIVersion` counts as no minimum.
- The supported range is 1.24 to 1.57. The version is 1.41 raised to the Engine's minimum, then lowered to the Engine's
  newest version. When it differs from 1.41, the refused request is sent once more under it and so is every later
  request of the operation. The next operation starts with 1.41 again.
- The `400` stays the operation's answer when that version is 1.41, or when `/version` answers non-success, a body that
  is no valid JSON object or no readable `ApiVersion`.
- Apart from this one repetition, Engine requests are not retried; a failed request fails that operation (the shared
  retry of outbound HTTP described in [Integration failures](integration-failures.md#retry-of-transient-http-failures)
  does not apply to Engine connections).

### TLS options

- `SkipCertificateValidation: true` accepts any server certificate on `https` and TLS `tcp` connections. It is opt-in
  only. Whenever it is active, a warning saying that the connection is unauthenticated and open to man-in-the-middle
  attacks is logged once per instance name per process lifetime, when the first connection for that instance is
  created.
- `CertificatePath` names the client certificate presented on `https` and TLS `tcp` connections. It must be a
  password-less PKCS#12 bundle (no password or the empty password) with the extension `.pfx` or `.p12` (any case)
  whose certificate has a private key. A PEM, DER or any other file is not accepted; the path is used exactly as
  configured. A blank `CertificatePath` means no client certificate.
- At runtime the certificate is loaded only for `https` and TLS `tcp` connections, when the connection is created; on
  `http`, non-TLS `tcp`, `unix` and `npipe` connections it is never loaded.
- Startup validation checks `CertificatePath` for every enabled instance that sets it, whatever its transport, so a
  certificate set on an instance that never presents it (for example a forgotten `UseTls: true`) still has to be
  usable. Disabled instances are not checked. A configuration reload checks it again (see
  [Hosting](hosting.md), *Validation*).
- The file is read whole, without a size limit: a path to a device or a named pipe would make startup or a reload hang
  or run out of memory. The path is operator configuration and trusted like `BaseUrl`.
- `SkipCertificateValidation` has no effect on `unix` and `npipe` connections either.

### Timeouts

- `RequestTimeoutSeconds` (1–300, default 15) bounds each single Engine request (container list, each image inspect,
  each image history, each stats call, host info) separately; it is not a budget for a whole scan.
- A first request refused with `400`, the `/version` request and the repetition ([Transports](#transports)) share one
  such time limit.
- A request that exceeds it ends as *failed* with a message naming the instance and the timeout; a stats call that
  exceeds it only leaves its container out of the round (see [Resource statistics](#resource-statistics)), and an
  image inspect of discovery that exceeds it only leaves the digest of that image's containers empty. Cancellation of the
  calling job (for example at shutdown) is not reported as a failure; it stops the operation.

### Container discovery

- Discovery lists **all** containers of an instance, including stopped ones. A container without an ID, with an empty or
  blank ID, or with an ID longer than 200 characters, and an item of the list that is not a JSON object, is left out.
  A container list whose root is not a JSON array fails discovery with `invalid response`, and no image is inspected.
- Per container it records: the container ID; the name (the first listed name that is a string, without its leading `/`, or the
  container ID when it has none); the image reference as the Engine reports it; the local image ID; the compose
  project (`com.docker.compose.project` label), the stack name (`com.docker.stack.namespace`) and the swarm service
  name (`com.docker.swarm.service.name`). These values arrive with control characters replaced by spaces
  ([Integration failures](integration-failures.md#remote-text-fields)). The name and the three labels are cut to 200 characters with a
  trailing `…`; a missing label stays empty.
- The runtime status is one of Running, Paused, Restarting, Exited, Dead; any other Engine state (for example
  `created`) is *not set*. A container counts as running only in state `running`.
- The image digest of each container is taken from the repository digests of its local image (one image inspect per
  distinct local image): the digest whose registry and repository match the container's image reference; if none
  matches, the only digest when there is exactly one; otherwise none. When the image reference cannot be parsed, the
  first repository digest is used. Digests are stored lower-case. A failed inspect (a non-success answer, an image that
  is not found, a timeout, a transport error, or a body that is not valid JSON, does not decode or is not a JSON
  object) leaves the digest empty only for the containers of that image and does not fail discovery; the
  other images are still inspected. Each failed inspect is logged once per discovery as warning 3112 with the
  instance name, the image ID and the reason: the inspect's own failure message for an answer or a timeout,
  otherwise `connection failed`, `invalid response` or `unexpected error`, with the error. Cancellation of the
  calling job still stops discovery.
- Discovery emits one `dockerengine.request` trace activity per instance (see [Telemetry](telemetry.md)).

### Image inspection and history

- Other areas can read the inspect data of a local image (ID, repo tags, repo digests, environment variables, root
  file-system layers, creation time, operating system, architecture) and its history (creation time, created-by
  command, comment, tags per layer) from an instance, addressed by image ID or reference. The text values arrive with
  control characters replaced by spaces ([Integration failures](integration-failures.md#remote-text-fields)). The
  creation time of a history entry is the Engine's Unix time in seconds, read as UTC; `0`, a negative, an out-of-range
  or an unreadable value is unknown. A history entry that is not a JSON object is left out and the other entries are
  still read. A history whose root is not a JSON array answers *failed* with `invalid response`.
  An item of the repo tags, repo digests, environment variables, root file-system layers or of a history entry's tags that is
  not a JSON string (a number, `true`/`false`, `null`, an object, an array) is left out and the other items are still
  read ([0071](../decisions/0071-a-docker-engine-string-list-item-that-is-not-a-json-string-is-left-out.md)).
- An image the Engine does not know answers *not found*; any other non-success answer *failed*. How the data is used
  belongs to [Base images](base-images.md) and [Update detection](update-detection.md).

### Container snapshots

- Each runtime container scan of an enabled instance records one scan run for the instance and one container snapshot
  per discovered container, linked to that scan run, except for the two cases below (an invalid image reference, and a failure before the image version is known for a container without an earlier snapshot or whose earlier snapshot could not be loaded). Snapshots are append-only history: every scan adds new rows,
  earlier ones stay until retention removes them ([Scan engine](scan-engine.md)).
- A snapshot holds the instance, container ID, name, compose project, stack name, service name, runtime status,
  running flag, the catalogued image version (registry, repository, tag and the discovered digest, see
  [Image catalog](image-catalog.md)) and its recording time. It starts with update assessment *not evaluated*; the
  assessment fields are filled by [Update detection](update-detection.md).
- The **current** containers of an instance are the snapshots of its most recent runtime scan run that recorded
  snapshots. A later run that recorded none (for example because the Engine was unreachable) does not empty the
  current set; the previous set stays current. An instance without any snapshot of a runtime scan run (for example
  because the runs were deleted) takes the latest snapshot of each container instead. This one set is what the pages,
  the dashboard, the live-image inventory and the `dockerupdateguard.runtime_containers` gauge use.
- A container whose image catalog call raises an error is still recorded: its snapshot takes the image version of the container's latest earlier snapshot, with
  update assessment *failed* and the message `Container '<name>' could not be processed: <reason>`, and the container's
  active findings stay active and move to it. Its resolved and available update version are those of that earlier
  snapshot, provided the running digest is known. A container without an earlier snapshot, or whose active findings or earlier snapshot could not be loaded, records no snapshot; the scan run ends *partial* with that message either way.
- A container whose image reference cannot be parsed, or whose registry, repository or tag is outside the reference
  grammar ([Image catalog](image-catalog.md#image-references)), produces no snapshot, no catalog entry and no log
  entry; the scan run then ends *partial* with the message `Container '<name>' could not be processed: invalid image
  reference`. A digest outside the digest grammar, from the reference or from the repository digests, is stored as no
  digest. The fallback assessment messages of an image that cannot be evaluated name the normalized reference.
- Outcome of the discovery step for the scan run: a *failed* discovery ends the run *failed*; *not configured* or
  *unsupported* ends it *partial*; an unexpected error ends it *failed*. The run's error message joins the distinct
  messages of all problems. One failing instance never stops the scans of the other instances.
- Configured instances that are disabled, or stored instances that are missing from the current configuration, are
  skipped by the scan without a scan run.

### Resource statistics

- Every `DockerUpdateGuard:Scanning:ResourceStatisticsIntervalMinutes` (1–1440, default 5) each enabled, configured
  instance is sampled ([Scan engine](scan-engine.md) owns the schedule).
- Only **running** containers are sampled, one at a time, each with a single non-streaming stats request. A container
  without an ID, with an empty or blank ID, or with an ID longer than 200 characters is left out without a request,
  and so is an item of the list that is not a JSON object. A container whose stats request answers
  non-success, times out, fails at the transport level, or returns a body that is not valid JSON or not a JSON object
  is left out of that round and the others are still sampled. Each one is logged once per round as warning 3111 with
  the instance, the container name and ID and the reason: `returned <status code>`, `timed out after <n> seconds`,
  `connection failed`, `invalid response` for a body that is not valid JSON, has a string that does not decode, or is not a JSON
  object. The container name of a sample is cut to 200 characters
  with a trailing `…`.
- A round sends one request after the other, so with hung containers it can take up to one `RequestTimeoutSeconds`
  per container (plus the list and the host info request); rounds do not overlap ([Scan engine](scan-engine.md)), a
  long round delays the next.
- Per container sample:
  - CPU percent = (container CPU time delta ÷ system CPU time delta) × online CPUs × 100, rounded to 4 decimals; the
    CPU count falls back to the per-CPU usage list length (also when the online CPU count is not a number) and then
    to 1; 0 when either delta is not positive or a container or system CPU time, current or previous, is missing or
    unreadable. A multi-core container can exceed 100.
  - Memory usage and memory limit are the Engine's reported usage and limit in bytes.
  - A value that is missing, is not a JSON number that fits a 64-bit integer, or sits under a member that is not a JSON
    object counts as 0 and does not leave the container out; the other values of the sample are still read,
    except a CPU time, which makes the CPU percent 0.
  - Network receive and transmit totals are the sums over all of the container's network interfaces, in bytes.
  - The recording time is the Engine's stats timestamp, or the current time when it is missing.
  - Receive and transmit rates in bytes per second are computed against the previous sample of the same container ID
    on the same instance, rounded to 4 decimals. The rate is 0 for the first sample, when no time has passed, or when
    the total did not grow (for example after a container restart reset the counter).
- Per instance, one sample per round: container count, CPU percent, memory usage and network totals as the sums over
  the containers sampled in that round, memory limit as the host's total memory reported by the Engine (0 when that
  request fails or its answer holds no readable total), the receive and transmit rates as the sums of those containers' rates (not computed against the
  previous instance sample), and the latest container recording time (the current time when no container was
  sampled). An instance with no container a stats request is sent for still gets a sample with count 0. A round that
  requested stats for at least one container and sampled none fails (see *Limits and errors*).
- Samples are kept until retention removes them ([Scan engine](scan-engine.md)); how they are charted belongs to
  [Web UI](web-ui.md).

## Limits and errors

- Invalid instance configuration fails startup ([Hosting](hosting.md)): a missing `Name`, a duplicate name (after
  trimming, case-insensitive), a missing `BaseUrl`, a `BaseUrl` that is not an absolute URI with scheme `http`,
  `https`, `tcp`, `unix` or `npipe`, a `BaseUrl` with an `@` outside its user info ([Hosting](hosting.md), *Validation*), or a
  `RequestTimeoutSeconds` outside 1–300.
- An unusable `CertificatePath` of an enabled instance fails startup with
  `'CertificatePath' of Docker instance '<Name>' names an unusable client certificate '<path>': <reason>`,
  where the reason is one of:
  - `only password-less PKCS#12 files with the extension .pfx or .p12 are supported` — any other extension (or none);
    the file is not read;
  - `the file does not exist` — the file or its directory is missing;
  - `the file cannot be read or is not a password-less PKCS#12 bundle` — access denied or another read error, corrupt
    content, or a password-protected bundle;
  - `the bundle contains no certificate with a private key`.
- At runtime, an `https` or TLS `tcp` connection whose client certificate cannot be loaded (for example because the
  file was removed after startup) ends the operation *failed* with
  `The client certificate of Docker instance '<Name>' could not be loaded: <reason>` inside the operation's message,
  for example
  `Docker image inspect failed for 'Production': The client certificate of Docker instance 'Production' could not be loaded: the file does not exist`.
- These messages name the configured path (validation only) and the instance name; they never contain file contents,
  certificate fields or the underlying error text.
- When `/version` after a refused request ([Transports](#transports)) shows no common API version, the operation sends
  no further request and ends *failed* with `no common API version: the engine's newest is older than 1.24` or
  `no common API version: the engine's oldest is newer than 1.57` inside the operation's message, for example
  `Docker container discovery failed for 'Production': no common API version: the engine's oldest is newer than 1.57`.
- Every Engine operation reports its outcome as a status (*succeeded*, *not configured*, *unsupported*, *not found*,
  *failed*) instead of throwing; the shared failure model is described in [Integration failures](integration-failures.md).
- A non-success Engine answer is reported as *failed* with the instance name, the HTTP status code and the bounded excerpt of the
  response body ([Integration failures](integration-failures.md#excerpts-of-remote-text)). Unexpected errors are reported with the instance name and a fixed reason
  ([Integration failures](integration-failures.md#fixed-failure-reasons)), except the composed certificate and named-pipe
  messages; every failure is logged with its error. These messages can end up in a scan run's error message and are
  shown in the UI.
- A message or log entry that names an endpoint shows its URL with the user info replaced by `***`; connecting still
  uses the configured URL.
- A resource collection fails for an instance when the list request fails or times out, when the list's root is not a JSON
  array (`invalid response`, no stats request), or when stats were requested
  and no container could be sampled (`Docker container resource sampling failed for '<name>': no container stats
  could be read`); it records **no** samples for that instance in that round and logs the failure once as warning 2103, besides
  warning 3107 for a list request that broke and warning 3111 for each container left out; other instances are not
  affected.
- `SkipCertificateValidation` and a mounted Docker socket are trust relaxations the operator chooses; the socket is
  root-equivalent on the host ([Hosting](hosting.md)).

## Related decisions

- [0007](../decisions/0007-client-certificates-are-validated-as-pkcs12-at-startup.md): client certificates are
  validated as PKCS#12 at startup.
- [0019](../decisions/0019-remote-json-with-undecodable-strings-is-an-invalid-response.md): remote JSON with a string
  that does not decode is an invalid response.
- [0026](../decisions/0026-a-failed-stats-request-drops-only-its-container-from-a-resource-round.md): a failed stats
  request drops only its container from a resource round.
- [0044](../decisions/0044-a-runtime-container-whose-processing-fails-takes-what-it-could-not-determine-from-its-latest-earlier-snapshot.md):
  a runtime container whose processing fails takes what it could not determine from its latest earlier snapshot.
- [0049](../decisions/0049-docker-instance-names-are-trimmed-once-where-the-options-are-built.md): Docker instance
  names are trimmed once where the options are built.
- [0057](../decisions/0057-currently-known-containers-are-resolved-by-one-query-in-the-data-layer.md): currently
  known containers are resolved by one query in the data layer.
- [0068](../decisions/0068-an-unreadable-docker-engine-stats-or-host-memory-number-counts-as-missing.md): an unreadable
  Docker Engine stats or host memory number counts as missing.
- [0069](../decisions/0069-a-docker-engine-list-item-that-is-not-a-json-object-is-left-out.md): a Docker Engine list
  item that is not a JSON object is left out.
- [0070](../decisions/0070-discovery-leaves-out-a-docker-engine-container-without-an-id.md): discovery leaves out a
  Docker Engine container without an ID.
- [0074](../decisions/0074-a-docker-engine-stats-or-image-inspect-answer-that-is-not-a-json-object-is-an-invalid-response.md):
  a Docker Engine stats or image inspect answer that is not a JSON object is an invalid response.
- [0075](../decisions/0075-a-docker-engine-container-list-or-image-history-that-is-not-a-json-array-is-an-invalid-response.md):
  a Docker Engine container list or image history that is not a JSON array is an invalid response.
- [0115](../decisions/0115-docker-engine-operations-negotiate-the-api-version-and-keep-1-41-where-the-engine-supports-it.md):
  Docker Engine operations negotiate the API version and keep 1.41 where the Engine supports it.

## Not here

- When scans and sampling run, retention of snapshots, samples and scan runs: [Scan engine](scan-engine.md).
- How a container's image is evaluated for updates and the assessment statuses: [Update detection](update-detection.md).
- Base-image and derived-runtime detection from inspect and history data: [Base images](base-images.md).
- Image reference parsing and the image catalog: [Image catalog](image-catalog.md).
- Restart and other actions through Portainer: [Container actions](container-actions.md).
- Pages that show instances, containers and resource charts: [Web UI](web-ui.md).
- Startup, validation failure and the container image's socket access: [Hosting](hosting.md).
