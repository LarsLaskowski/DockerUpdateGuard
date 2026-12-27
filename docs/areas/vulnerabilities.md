# Vulnerabilities

## Scope

How DockerUpdateGuard enriches image versions with known vulnerabilities: the choice of provider (Trivy, Docker Scout
or none), how each provider is called and its answer mapped, which image versions a refresh covers, the vulnerability
assessment per image version, the lifecycle of vulnerability findings, the manual rescan and the configuration hints.
Users rely on it to see which running or observed images carry which CVEs; operators rely on it to configure a
provider; the UI and the inventory metrics rely on the stored assessments and findings.

## Behavior

### Configuration

All keys live under `DockerUpdateGuard:Vulnerabilities`:

| Key | Default | Rule |
| --- | --- | --- |
| `Enabled` | `false` | Switches vulnerability refresh on |
| `Provider` | `None` | `None`, `DockerScout` or `Trivy`; must not be `None` when `Enabled` is `true` |
| `TrivyBaseUrl` | none | Absolute `http`/`https` URI without an `@` outside its user info ([Hosting](hosting.md)); required when `Enabled` is `true` and `Provider` is `Trivy` |
| `TrivyExecutablePath` | `trivy` | Executable to start; resolved through `PATH`; an empty value means `trivy` |
| `TrivyRegistryCredentials` | empty | List of `Registry`, `Username` and `Password`, one entry per private registry ([Trivy](#trivy)); rules below |
| `DockerScoutLoginUrl` | `https://hub.docker.com/v2/users/login` | Absolute `http`/`https` URI without an `@` outside its user info, always validated |
| `DockerScoutBaseUrl` | `https://api.scout.docker.com` | Absolute `http`/`https` URI without an `@` outside its user info, always validated |
| `RequestTimeoutSeconds` | `120` | `1`–`300` |
| `MaxParallelScans` | `1` | `1`–`8` |

- The entries of `TrivyRegistryCredentials` are validated only while `Enabled` is `true` and `Provider` is `Trivy`.
  `Registry` is trimmed when the configuration is loaded; `Username` and `Password` are kept as given. In the messages
  below `<entry>` is `DockerUpdateGuard:Vulnerabilities:TrivyRegistryCredentials` and `<i>` the position counted from 0:
  - a blank `Registry`, `Username` or `Password`: `'<entry>:<i>:<property>' must be configured`, one failure per blank
    value;
  - a `Registry` that is not a host with an optional port (a scheme, a path or user info) or that is a Docker Hub host:
    `'<entry>:<i>:Registry' must be a registry host with an optional port, other than Docker Hub`, without the value;
  - a `Registry` that an earlier entry has, ignoring case: `'<entry>' contains duplicate registry '<Registry>'`;
  - a `Username` with a colon: `'<entry>:<i>:Username' must not contain a colon`, without the value.
- A configuration that breaks one of these rules fails startup ([Hosting](hosting.md)).
- The provider is chosen anew at the start of every refresh from the current configuration, so a reloaded
  configuration takes effect with the next refresh. The provider chosen at the start of a refresh is used, and named
  as the source of every finding and assessment it stores, for the whole refresh, also when the configuration is
  reloaded during it; each Trivy call reads the current `TrivyBaseUrl` and `TrivyRegistryCredentials`, so a valid
  reload during a refresh to a configuration without a `TrivyBaseUrl` (Docker Scout, or `Enabled` `false`) makes the remaining Trivy calls *not configured*.
  When `Enabled` is `false`, a refresh does nothing: no provider is
  called, no scan run is recorded and stored assessments and findings stay as they are.
- Docker Scout uses the Docker Hub credentials `DockerUpdateGuard:DockerHub:UserName` and
  `DockerUpdateGuard:DockerHub:Pat`; they are not required by validation.

### What a refresh covers

- A full refresh scans every **live** image version: the current image version of every enabled observed image, the image
  versions of the most recent runtime container scan of each Docker instance (for an instance without such a scan,
  the latest snapshot of each container), and the recorded base images of all of these
  ([Base images](base-images.md)).
- A full refresh runs on the schedule `DockerUpdateGuard:Scanning:VulnerabilityRefreshIntervalMinutes` (default `180`,
  range `1`–`10080`, see [Scan engine](scan-engine.md)) and can be started manually from the scan history page.
- A **manual rescan** of a single image version can be started from the observed image, own image and runtime
  container lists and from the runtime container detail page. It follows the same rules for that one image version. An image version that does not exist is
  ignored without a scan run.
- Every refresh is recorded as one scan run of type *vulnerability* with trigger *scheduled* or *manual*, also when it
  covers no image version.
- Provider calls run in batches of `MaxParallelScans` image versions at a time; the results of a batch are applied and
  saved one image version after the other, each image version while no other refresh applies the same image version
  ([Scan engine](scan-engine.md#overlapping-scans)). A failure to save the results of one image version does not stop the
  others ([Limits and errors](#limits-and-errors)).

### Assessment per image version

Every scanned image version gets an assessment status, the provider it came from, a message, the check time and the
scan run:

| Status | When | Message |
| --- | --- | --- |
| Not scanned | No assessment stored yet | — |
| No findings | Provider succeeded with no advisory | "The vulnerability provider reported no findings" |
| Findings detected | Provider succeeded with advisories | "The vulnerability provider reported N finding(s)", N after deduplication |
| Not configured | Provider not configured (missing Docker Hub credentials, or no Trivy URL after a reload during a refresh) | Provider message |
| Unsupported | Provider cannot scan this image (Docker Scout and a registry other than `docker.io`) | Provider message |
| Unavailable | Image or tag not found by the provider or, for Docker Scout, the tag now points to another digest | Provider message |
| Failed | Any other provider failure, or the results of the image version could not be saved | Provider message, cut to 2000 characters; or `Vulnerability results for '<reference>' could not be saved: <reason>` |

- A failed assessment leaves the image version's findings untouched.
- A failed assessment adds its message to the scan run. The run ends *failed* once any provider call returned
  *failed* (or the run itself failed), otherwise *partial* when any assessment was not successful, otherwise
  *succeeded*. It also ends *failed* when the results of an image version could not be saved.

### Findings

- A finding is identified within an image version by advisory id and affected package, compared case-insensitively.
  Identity and deduplication use the values as stored, after the cut to the stored lengths ([Limits and errors](#limits-and-errors)):
  two advisories that differ only beyond the stored length of the package are one finding. When a provider reports the
  same pair more than once, the entry with the highest severity, then the highest CVSS score, is kept.
- For each reported advisory: a matching active finding is updated; a matching inactive finding (the most recently
  resolved one) is reactivated with a new detection time and the current scan run, and updated; otherwise a new
  finding is created. Updating overwrites title, severity, source, installed and fixed version, fix status, package
  class and type, CVSS score, summary and reference URL.
- A finding that was active before a successful scan of its image version and is not reported again is deactivated
  with a resolution time and the resolving scan run.
- At the end of a full refresh, every active finding of an image version that is neither live nor scanned in this run
  is deactivated the same way. A manual rescan never does this.
- At most one active finding exists per image version, advisory id and affected package.
- Severity is one of *not set*, *low*, *medium*, *high*, *critical*. The source is the provider resolved for the refresh
  (*Trivy* or *Docker Scout*). Every page that shows a vulnerability assessment shows a stored retired assessment source (3 or 4) as "Not set". Fix status is one of *not set*, *fixed*, *affected*, *will not fix*, *fix deferred*, *end of life*.

### Trivy

- Trivy runs as a local process in client mode against the Trivy server at `TrivyBaseUrl`. The process analyses the
  layers the server has no stored result for and sends the results to the server, which keeps them together with the
  vulnerability database and matches the packages against it. No shell is involved; each argument is passed
  separately:
  `image --format json --quiet --scanners vuln --pkg-types os,library --timeout <RequestTimeoutSeconds>s -- <target>`.
  The `--` ends Trivy's options, so a target that begins with `-` (possible for a registered reference) is read as the
  image name, never as an option; when Trivy cannot pull such an image, the scan ends with a non-zero exit code as
  described below.
- The server address is passed as `TRIVY_SERVER` (`TrivyBaseUrl` without trailing `/`, user info unchanged) in the
  process environment, added to the environment inherited from the application (an inherited `TRIVY_SERVER` is
  replaced), so it does not stand on the command line, where every user who can see the process could read the user
  info.
- Every scan also gets a temporary directory of its own, `dockerupdateguard-trivy-<random>` in the application's
  temporary directory, passed to the process as `TMPDIR`
  ([0116](../decisions/0116-each-trivy-scan-gets-its-own-temporary-directory-and-the-java-db-stays-with-the-scan.md)).
  It is removed with everything in it when the scan call ends, whether the scan succeeded, failed, timed out or was
  cancelled; on a timeout and a cancellation the killed Trivy process has exited before. Trivy follows `TMPDIR` on Unix
  only: on Windows its temporary files stay outside this directory, so they are not removed with it and a timeout does
  not name the Java DB.
  The application holds `in-use.lock` in it open exclusively during the scan. On Linux, the next start removes
  directories in its temporary directory named `dockerupdateguard-trivy-` plus six ASCII letters or digits that are
  real directories of its own user, not empty and whose lock nobody holds, and logs their number; a held one is logged
  and kept
  ([0126](../decisions/0126-a-leftover-trivy-scan-directory-is-recognized-by-its-released-lock-and-removed-at-startup.md)).
  Instances may share a temporary directory only where file locks work and `DOTNET_SYSTEM_IO_DISABLEFILELOCKING` is not
  set; otherwise a starting instance removes the directory of another's running scan.
- A scan that starts while the background download of the Java DB (below) is requested or running also gets
  `TRIVY_SKIP_JAVA_DB_UPDATE=true`, so it uses the Java DB that is there, however old, and downloads none. When there
  is none and the scan needs it, Trivy exits non-zero with an error output that names `--skip-java-db-update`; the
  result is then *failed*, "Trivy scan not possible yet: Trivy's Java DB is being downloaded in the background" (also
  for a `TrivyBaseUrl` with an `@`), logged as warning 3428 without Trivy's error text. Any other scan does not get the
  variable from the application, and any other error of a scan that got it is reported as usual.
- **Private registries.** When an entry of `TrivyRegistryCredentials` has the image's registry (port included,
  ignoring case), the application writes a Docker configuration into `docker/config.json` below the scan's temporary
  directory and passes that `docker` directory as `DOCKER_CONFIG`
  ([0118](../decisions/0118-private-registry-credentials-reach-trivy-through-a-docker-configuration-of-the-scan.md)).
  The file holds one entry, keyed by the registry as it stands in the scan target, whose `auth` is the Base64 of
  `<Username>:<Password>` in UTF-8. It is removed with the scan's directory. Without a matching entry no file is written
  and the application sets no `DOCKER_CONFIG`. The application never sets `TRIVY_USERNAME` or `TRIVY_PASSWORD`, and
  the background download of the Java DB gets no `DOCKER_CONFIG` from it. Trivy looks the credentials up by registry
  (measured with v0.76.2: the Java DB host got no `Authorization` header).
  - `Registry` is written as in the image reference, port included: `host` and `host:443` are different registries. A
    name without a dot or port, other than `localhost`, never matches.
  - `Username` must not contain a colon.
  - An inherited `DOCKER_AUTH_CONFIG` is not replaced: Trivy prefers its entry for a registry to the one in the file.
    With an inherited `TRIVY_REGISTRY_TOKEN` the configured entry is not used.
  - An inherited `TRIVY_USERNAME`, `TRIVY_PASSWORD` or `TRIVY_REGISTRY_TOKEN` is offered to every registry Trivy
    contacts; do not set them on the application.
  - The file replaces a Docker configuration file the operator provides to Trivy for that scan, so a private mirror of
    the Java DB on another registry gets no credentials from it during such a scan.
  - For a registry given as a private IPv4 address (`10.0.0.0/8`, `172.16.0.0/12`, `192.168.0.0/16`), a loopback address or `localhost`, Trivy also tries plain HTTP, even when the registry offers HTTPS, and may then send the credentials unencrypted. Name the registry by a DNS name with HTTPS to rule this out.
- Besides the Trivy server, the Trivy process contacts only the Docker Engine at `/var/run/docker.sock` (Trivy reads
  the image from it first when the socket is mounted there) and the registries, including Trivy's Java DB repository
  when an image contains Java archives; the container image switches off Trivy's update check and telemetry
  ([Hosting](hosting.md#container-image)).
- The client downloads no vulnerability database. Its cache directory (`TRIVY_CACHE_DIR`,
  [Hosting](hosting.md#container-image)) receives Trivy's Java DB (`java-db`) and, during a background download, its
  staging directory `dockerupdateguard-java-db`. A scan that starts while no background download runs fetches the Java
  DB when an analyzed layer holds a `.jar`, `.war`, `.ear` or `.par` file and none is there: about 1.0 GB to download
  and 1.6 GB unpacked (2026-12-22). An outdated Java DB is fetched again by such a scan, at most once a day. A failed
  download or write fails the scan.
- The target is `<repository>:<tag>` for `docker.io` images and `<registry>/<repository>:<tag>` otherwise, followed by
  `@<digest>` when the digest is known.
- The process gets `RequestTimeoutSeconds` plus 10 seconds. When that passes, the process and its children are killed
  and the result is *failed*, "Trivy scan timed out after N seconds". When the scan's temporary directory then holds the
  archive of an unfinished Java DB download (`trivy-*/oci-download-*/javadb.tar.gz`, there while the database is
  downloaded and unpacked), the message is "Trivy scan timed out after N seconds while Trivy was downloading its Java
  DB"; [`DOCKER.md`](../../DOCKER.md#trivy-scan-timed-out-after-n-seconds) tells how to fetch it without the scan's time
  limit. Two causes of a long scan are a server that lost
  its cache, so that every layer is analyzed again, and a Java DB download; a scan killed while downloading keeps no
  Java DB from it, so the application then downloads it in the background (below).
- **Background download of the Java DB**
  ([0117](../decisions/0117-the-java-db-is-downloaded-in-the-background-into-a-staging-directory-after-a-scan-timed-out-on-it.md)):
  - A scan that times out with such an unfinished download requests it; its own result stays as above. One download
    runs at a time: a request while one is requested or running is ignored.
  - It needs `TRIVY_CACHE_DIR`, which the container image sets. Without it nothing is started and each request logs
    warning 3437, which names the variable.
  - It runs `image --download-java-db-only --quiet` with the configured executable and a fixed limit of 2 hours (about
    1.0 GB in that time needs about 1.1 Mbit/s). Of the environment it sets `TRIVY_CACHE_DIR` to the staging directory
    `dockerupdateguard-java-db` inside the cache directory and `TMPDIR` to `tmp` below it.
  - The staging directory is created anew; a leftover is removed first, also when the application starts. When both
    `java-db/trivy-java.db` and `java-db/metadata.json` exist, the metadata is copied into it, so Trivy downloads only
    when the Java DB is missing or out of date.
  - While Trivy runs, the Java DB that scans read stays unchanged. After exit code 0 a downloaded `trivy-java.db` is
    moved into `java-db`, then its `metadata.json`; without a new database nothing changes. The staging directory is
    removed when the download ends.
  - A download that times out (warning 3433), exits non-zero (3434, with the exit code and the error excerpt of a scan,
    below) or fails with an error, a staging directory that cannot be prepared and a failed move included (3435),
    leaves the database as it was; only when moving the metadata fails, the new database stays without it. A staging
    directory that cannot be removed is warning 3436; while one is left that cannot be removed, no download starts. The
    next timeout on the Java DB requests a new download.
  - Stopping the application cancels a running download: Trivy is killed and the staging directory removed.
  - While downloads keep failing (warnings 3433 to 3435), Java scans with an outdated Java DB can succeed on it and
    miss newer Java archives, until the [manual command](../../DOCKER.md#trivy-scan-timed-out-after-n-seconds) or a
    completed download renews it.
- A non-zero exit code whose error output contains `MANIFEST_UNKNOWN`, `manifest unknown`, or both `manifest` and
  `not found` (any case) means the image is gone from the registry: *unavailable*, "The image is no longer available
  in the registry. The tag was likely re-published with a newer digest, leaving this version orphaned." Any other
  non-zero exit code is *failed*, "Trivy exited with code X: <last line of the error output cut to 500 characters followed by `…`, with control characters replaced ([Integration failures](integration-failures.md#excerpts-of-remote-text)), or 'no error output'>".
  When `TrivyBaseUrl` contains an `@` (which validation allows only as the end of its user info), a non-empty error output is
  replaced by "error output withheld because TrivyBaseUrl may carry credentials" in the message and the log, because
  Trivy may repeat parts of the URL's user info there (measured with Trivy v0.58.1: the password masked but the user
  name kept, a user name alone in full, the raw URL for an invalid escape).
  Otherwise, when the scan got `DOCKER_CONFIG`, a non-empty error output is replaced in the message and the log by
  "error output withheld because it may carry the registry credentials", because the registry chooses text that Trivy
  repeats (measured with v0.76.2: the account name). The two cases above (missing Java DB, image gone) are recognized
  first and keep their results. A refused login then has to be examined outside the application.
- The JSON report on standard output is mapped per vulnerability of every result block: advisory id from
  `VulnerabilityID`; title from `Title`, else the advisory id; severity from `Severity` (`LOW`, `MEDIUM`, `HIGH`,
  `CRITICAL`, any case, everything else *not set*); affected package, installed and fixed version from `PkgName`,
  `InstalledVersion`, `FixedVersion`; fix status from `Status` (`fixed`, `affected`, `will_not_fix`, `fix_deferred`,
  `end_of_life`, any case, everything else *not set*); package class and type from the result block's `Class` and
  `Type`; summary from `Description`; reference URL from `PrimaryURL`, else the first of `References`. Every text value
  has its control characters replaced by spaces ([Integration failures](integration-failures.md#remote-text-fields)); a title that is then
  blank falls back to the advisory id, and a class or type that is then blank is *none*.
- The CVSS score is the NVD v3 score, else the first v3 score of any source, else the NVD v2 score, else the first v2
  score of any source, else none.

### Docker Scout

- Docker Scout scans only `docker.io` images, by tag; every Docker Hub spelling counts as `docker.io` after parsing
  ([Image catalog](image-catalog.md#image-references)). A repository without a namespace is looked up under `library`.
- **Digest check.** Docker Scout looks up tags only, so an image reference with a digest is checked first, after the
  credentials, registry and path checks (an image reference without a digest skips the check, and a reference those
  checks answer is not checked). The provider reads the tag from Docker Hub's web API through the registry metadata
  service, in a service scope of its own that it disposes after the lookup, and continues only when the reference's
  digest equals the tag record's digest or one of its platform image digests (compared case-insensitively;
  [Registries](registries.md#what-can-be-read)). Otherwise, also when the tag record has no digest, the lookup
  sends neither the login nor a Docker Scout request and gives *not found*, `The tag of '<reference>' now points to a
  different digest; Docker Scout looks up tags only and cannot assess this version.`, shown as *unavailable* with the
  stored findings untouched. A tag lookup that gives *not found* gives *not found* with the registry's message; any
  other unsuccessful status gives *failed* with the registry's message, or `Tag digest lookup failed for
  '<reference>'` when it has none; an unexpected error gives *failed*, `Docker Scout scan failed: <reason>`. The check
  costs one Docker Hub web API request per lookup of a reference with a digest; it takes a Docker Hub request slot,
  and its time limit is `DockerHub:RequestTimeoutSeconds`, not `Vulnerabilities:RequestTimeoutSeconds`
  ([Registries](registries.md#request-timeout)). A tag republished between the check and the Docker Scout request is
  not detected ([0031](../decisions/0031-docker-scout-assesses-a-digest-only-while-its-tag-still-points-to-it.md)).
- The provider logs in by posting the Docker Hub user name and token to `DockerScoutLoginUrl` and caches the returned
  token for the whole process until one minute before the expiry stated in the token, or for five minutes when the
  expiry cannot be read (no `exp`, one that is not a whole number, or one outside 1 … 253402300799
  seconds, `0` and negative values included). Only one login runs at a time. A failed login gives *failed*, "Docker Hub authentication
  failed". The login is a non-idempotent request for the retry handler, so it is retried only on a 429 without a
  `Retry-After` or one of at most 30 seconds and after an error before any byte was sent, not on a 5xx
  ([Integration failures](integration-failures.md#retry-of-transient-http-failures)). After a login answered 429 with a positive `Retry-After`, the provider logs in no more before the window
  ends, and neither does it after the Docker Hub client's login to the same URL with the same trimmed user name was
  answered so: the lookup sends nothing and gives *failed* with `Docker Hub authentication token request for '<user>'
  not sent: Docker Hub answered HTTP 429 and asked to wait until <until>`, also on the refresh after a 401
  ([Integration failures](integration-failures.md#logins-inside-a-retry-after-window)).
- A login takes a Docker Hub request slot (`DockerHub:MaxParallelRequests`,
  [Registries](registries.md#docker-hub-request-budget-and-parallelism)) and waits for one after the `Retry-After`
  check. The tag lookup of the digest check takes a slot as every Docker Hub web API request does; lookups with a
  cached token and the Docker Scout API requests take none.
- Vulnerabilities are read from `<DockerScoutBaseUrl>/v1/repositories/<namespace>/<repository>/tags/<tag>/vulnerabilities`,
  following the `next` link of each page. Each segment is percent-encoded. A repository or tag
  with a `.` or `..` segment is not requested: the lookup logs nothing, does not log in, and gives *not found* with the
  message `Registry request path would contain a '.' or '..' segment`, shown as *unavailable* on the vulnerability pages
  ([Registries](registries.md#request-paths)).
- The `next` link is followed only on the origin of `DockerScoutBaseUrl` (same scheme, host and port); a root-relative
  link is resolved against the current request. A link to another origin is not requested, so the bearer token never
  leaves that origin: the provider answers *failed*, "Docker Scout vulnerability listing for '<reference>' stopped: the
  next-page link pointed to a different origin (<origin>)", with only scheme, host and non-default port of the link (cut to 300 characters followed by `…`, as in [Registries](registries.md#pagination-links)) in
  the message and the log; the stored findings stay untouched. A proxy in front of Docker Scout must rewrite next-page
  links to its own origin ([Registries](registries.md#pagination-links)).
- After the origin check, a `next` link whose request the fetch already sent (the first page, a page itself, or a link
  that differs only in its fragment) makes the listing *failed*, "Docker Scout vulnerability listing for '<reference>'
  stopped: the next-page link repeated a page already read", with warning 3407. A listing whose 1,000th page
  (`PaginationLinkGuard.MaxListingPages`) still links to a next page is *failed*, "Docker Scout vulnerability listing
  for '<reference>' stopped: the listing did not end within 1000 pages", with warning 3419. Both stops return no
  advisories, send no further request and leave the stored findings untouched; a listing of exactly 1,000 pages whose
  last page has no link succeeds. The rule is in [Registries](registries.md#pagination-links).
- HTTP 401 discards the cached token, logs in once more and reads again from the first page; a second 401 gives
  *failed*, "Docker Scout rejected the authentication token". HTTP 404 gives *unavailable*, "Image <reference> not
  found in Docker Scout". Any other unsuccessful status gives *failed*, "Docker Scout request failed with status X".
- Each login and each page request is limited to `RequestTimeoutSeconds`, its retries and waits included; the
  requests go through the transient-failure retry
  ([Integration failures](integration-failures.md#retry-of-transient-http-failures)): a page answered 408, 429 or 5xx
  is read again, a 401 is not retried by it and is handled as above.
- Mapping: advisory id and title from `id`, severity from `severity` (as for Trivy; an unknown value maps to *not set* and is logged cut to 100 characters, followed by `…` when it was longer, with its control characters replaced), summary from `description`,
  reference URL from the first of `links`; the text values have their control characters replaced by spaces
  ([Integration failures](integration-failures.md#remote-text-fields)). Docker Scout supplies no package, versions, fix status or CVSS score.

### Configuration hints

The dashboard shows at most one hint about the vulnerability configuration:

- *Scanning disabled* when `Enabled` is `false`.
- *Docker Hub credentials missing* when `Provider` is `DockerScout` and that run ended *partial* or *failed* with a
  message containing "Docker Hub credentials are required for Docker Scout".
- No hint otherwise.

## Limits and errors

- Providers never raise errors for expected failures; they report *not configured*, *unsupported*, *not found* or
  *failed* with a message ([Integration failures](integration-failures.md#outcomes)). An unexpected error inside a provider call becomes *failed*
  with `Trivy scan failed: <reason>` or `Docker Scout scan failed: <reason>`, where `<reason>` is a fixed reason
  ([Integration failures](integration-failures.md#fixed-failure-reasons)); a Trivy process that cannot be started reads `Trivy
  scan failed: the Trivy executable could not be started`. When the temporary directory of a Trivy scan cannot be
  created, no process starts and the result is *failed*, `Trivy scan failed: the temporary directory of the scan could
  not be created`, also when it cannot be locked. When the Docker configuration with the registry credentials cannot be
  written, no process starts and the result is *failed*, `Trivy scan failed: the registry credentials of the scan could not be written`.
  Cancellation is not converted.
- A temporary directory of a Trivy scan that cannot be removed is only logged as a warning; the scan's result stays as
  it is. At startup, a leftover that cannot be removed or locked, or a failed search, is a warning too; the start
  continues.
- An unexpected error during a refresh ends the scan run *failed* with `Vulnerability refresh failed: <reason>`; work
  saved before stays saved, and the changes of the step that was aborted, by an error or a cancellation, are discarded
  before the run's final state is saved ([decision 0041](../decisions/0041-an-aborted-vulnerability-refresh-discards-its-unsaved-changes-before-the-runs-final-save.md)).
  If saving the final run state fails, it is retried once on a fresh state: the retry saves the run alone with the
  status and message it already has ([decision 0040](../decisions/0040-a-scan-item-whose-save-fails-is-saved-again-alone-as-failed.md)).
- Stored lengths: advisory id 100 characters, title 300, affected package 200, installed and fixed version 100 each,
  package class and type 50 each, CVSS score 5 digits with 2 decimals, assessment message 2000; summary and reference
  URL are unlimited. A longer advisory id, title, package, version, class or type, and a longer assessment message
  (also in the scan run's message), is cut where the refresh stores it to the stored length including a final `…`,
  never splitting a surrogate pair ([Integration failures](integration-failures.md#excerpts-of-remote-text)).
- When applying or saving the results of one image version throws (not a cancellation), the refresh discards that
  image version's pending changes, stores its assessment *Failed* with
  `Vulnerability results for '<reference>' could not be saved: <reason>` (a fixed reason), leaves its findings as
  they were, adds the message to the scan run, logs a warning with the image reference and continues with the remaining
  image versions; the run ends *failed*. The stale-findings pass of a full refresh still runs and keeps the findings of
  that image version. If saving the *Failed* assessment fails as well, the refresh ends as for an unexpected error and the image version keeps the assessment stored before the refresh.
  A cancellation is not turned into such a failure: the cancelled image version's results are not stored, and the run ends *failed* with `Vulnerability refresh failed: cancelled`.
- Messages are built from the image reference and the provider's error output (Trivy's excerpt, or for Docker
  Scout the failure message of Docker Hub's tag lookup with its body excerpt,
  [Integration failures](integration-failures.md#excerpts-of-remote-text)) or a fixed reason; no tokens or
  passwords are put into them by the application. For a Trivy scan that got registry credentials the error output is
  replaced by a fixed text ([Trivy](#trivy)).

## Related decisions

- [0004](../decisions/0004-pagination-follows-only-same-origin-links.md): pagination follows only same-origin links.
- [0024](../decisions/0024-registry-listings-stop-failed-after-a-page-cap.md): listings stop *failed* at a repeated
  link or after a page cap.
- [0047](../decisions/0047-the-docker-scout-listing-stops-failed-at-a-repeated-link-or-after-the-shared-page-cap.md): the Docker Scout listing stops *failed* at a repeated link or after the
  shared page cap.
- [0005](../decisions/0005-urls-are-output-with-user-info-masked.md): URLs are output with their user info masked;
  Trivy's error output is withheld for a `TrivyBaseUrl` with an `@`; the Trivy server address is passed in the
  environment.
- [0015](../decisions/0015-the-trivy-scan-target-follows-an-end-of-options-marker.md): the Trivy scan target follows
  an end-of-options marker (`--`).
- [0016](../decisions/0016-the-bundled-trivy-skips-its-update-check-and-telemetry.md): the bundled Trivy skips its
  update check and telemetry through the image's environment.
- [0051](../decisions/0051-the-bundled-trivy-and-the-compose-trivy-servers-move-to-v0-76-2.md): the bundled Trivy and
  the compose Trivy servers move to v0.76.2, measured again.
- [0027](../decisions/0027-over-long-vulnerability-values-are-cut-to-their-column-length-where-the-refresh-stores-them.md):
  over-long vulnerability values are cut to their column length where the refresh stores them.
- [0028](../decisions/0028-a-failed-save-of-one-image-version-does-not-stop-the-vulnerability-refresh.md): a failed
  save of one image version does not stop the vulnerability refresh.
- [0031](../decisions/0031-docker-scout-assesses-a-digest-only-while-its-tag-still-points-to-it.md): Docker Scout
  assesses a digest only while its tag still points to it.
- [0116](../decisions/0116-each-trivy-scan-gets-its-own-temporary-directory-and-the-java-db-stays-with-the-scan.md):
  each Trivy scan gets its own temporary directory, and the Java DB stays with the scan.
- [0117](../decisions/0117-the-java-db-is-downloaded-in-the-background-into-a-staging-directory-after-a-scan-timed-out-on-it.md):
  the Java DB is downloaded in the background into a staging directory after a scan timed out on it.
- [0118](../decisions/0118-private-registry-credentials-reach-trivy-through-a-docker-configuration-of-the-scan.md):
  private registry credentials reach Trivy through a Docker configuration of the scan.
- [0126](../decisions/0126-a-leftover-trivy-scan-directory-is-recognized-by-its-released-lock-and-removed-at-startup.md):
  a leftover scan directory is recognized by its released lock and removed at startup.

## Not here

- Refresh schedule, scan run statuses, stuck-run repair and cleanup of resolved findings: [Scan engine](scan-engine.md).
- Which base images an image version has: [Base images](base-images.md).
- Docker Hub credentials and registry access: [Registries](registries.md); the retry of transient HTTP failures:
  [Integration failures](integration-failures.md).
- Validation at startup, the bundled Trivy CLI in the container image: [Hosting](hosting.md).
- How assessments, findings, severities and the rescan control are displayed: [Web UI](web-ui.md).
- Inventory gauges for active findings: [Telemetry](telemetry.md).
