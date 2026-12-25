# Plan: Download Trivy's Java DB in the background when a scan times out on it

Source: Issue #760
Tier: standard — a new background download and a changed scan environment; no security control is created, changed or removed.
Security areas touched: External process execution, Failure messages and remote text, Logging and telemetry of external data, Container image and runtime user (what the application writes under `/tmp/trivy`)
Plan size: thirteen criteria over a new service, its file handling and the scan path, plus eight documents to keep true; the accepted review notes added about 230 words.

## Problem / root cause

The Java DB download runs inside the scan and counts against the scan's process time
(`TrivyVulnerabilityProvider.RunScanAsync`: `RequestTimeoutSeconds` plus 10 seconds, at most 310). Trivy keeps nothing
of a killed download, so on a slow connection every scan of a Java image starts over and fails, until the operator downloads
it by hand. Record 0116 left the download by the application open (option 2).

## Verified facts

Trivy sources are read at tag v0.76.2 (the bundled version), `trivy-java-db` at the commit its `go.mod` pins.

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | A scan is killed after at most 310 seconds, also during the download | `RunScanAsync` (`processTimeout`); validator range 1–300 | confirmed |
| 2 | The application recognizes such a timeout | `TrivyScanDirectory.ContainsJavaDbDownload`, used by `CreateTimeoutResult` | confirmed |
| 3 | `--download-java-db-only` downloads only when the DB is missing or out of date, needs no target and ends before anything contacts the Trivy server, also with `TRIVY_SERVER` inherited | `pkg/commands/artifact/run.go` `initDB`, `initJavaDB` (returns `SkipScan`, exit 0) | confirmed |
| 4 | Trivy's own `--timeout` does not bound the download | `pkg/javadb/client.go` `Update` uses `context.Background()`; the transport uses the value for dialing only (`pkg/x/http/transport.go`) | confirmed |
| 5 | Whether the DB is current is read from `java-db/metadata.json` alone; the DB is `java-db/trivy-java.db` | `Updater.Update`, `isNewDB`; `trivy-java-db` `pkg/db/metadata.go`, `db.go` | confirmed |
| 6 | After the archive is complete, Trivy deletes `java-db` and unpacks into it, so a scan at that moment finds no or half a DB; until then the old DB stays | `pkg/oci/artifact.go` `download`, `pkg/downloader/download.go` `Download` (`os.RemoveAll(dst)`) | confirmed |
| 7 | With `TRIVY_SKIP_JAVA_DB_UPDATE=true` a scan uses the DB that is there, however old; without one it fails with `'--skip-java-db-update' cannot be specified on the first run` | `Updater.Update`; name of the variable: `pkg/flag/options.go` `BindEnv`; the error ends the scan: `pkg/fanal/artifact/image/image.go` ("post analysis error") | confirmed |
| 8 | That text reaches standard error although the scan runs with `--quiet` | `pkg/log/logger.go` `Fatal` writes to stderr even when the logger is disabled | confirmed |
| 9 | `ProcessRunner` kills the process tree on timeout and cancellation and returns only once it is gone | `Infrastructure/ProcessRunner.cs` `RunAsync` | confirmed |
| 10 | The image sets `TRIVY_CACHE_DIR=/tmp/trivy`; outside the image nothing sets it | `src/DockerUpdateGuard/Dockerfile`; no other hit in `src/` | confirmed |
| 11 | Record 0116 is unreleased | latest remote tag v1.4.1 is not on its commit 0d91be4, the head of `main` | confirmed |

## Acceptance criteria

`<cache>` is the value of `TRIVY_CACHE_DIR`, `<staging>` is `<cache>/dockerupdateguard-java-db`.

- AC1: A scan that times out with an unfinished Java DB download requests the background download once and keeps its result and warning 3426. A scan that times out otherwise, succeeds or ends with a non-zero exit code requests none.
- AC2: A request starts one Trivy process: the configured executable (`trivy` when empty), exactly the arguments `image --download-java-db-only --quiet`, a limit of 2 hours, and exactly the variables `TRIVY_CACHE_DIR=<staging>` and `TMPDIR=<staging>/tmp`, both directories existing at the start.
- AC3: From the request until the download has ended and `<staging>` is removed, the download counts as running and further requests start no process; a request after that starts a new one.
- AC4: While the process runs, the files in `<cache>/java-db` stay unchanged. After exit code 0 with a new DB in `<staging>/java-db`, `<cache>/java-db` (created if missing) holds the new `trivy-java.db` and `metadata.json`, and `<staging>` is gone.
- AC5: When `<cache>/java-db` holds both files, `<staging>/java-db/metadata.json` is a copy of the current one at the start; with only one of them nothing is copied. Exit code 0 without a new `trivy-java.db` in `<staging>` leaves `<cache>/java-db` unchanged and logs that the DB is up to date.
- AC6: A download that times out, exits non-zero, cannot be started or throws before the first file is moved leaves `<cache>/java-db` unchanged; when moving `metadata.json` fails, the new `trivy-java.db` stays without its new metadata. Each case removes `<staging>`, logs one warning, and a later request starts a new download.
- AC7: Stopping the host cancels a running download; the stop completes after the runner has returned and `<staging>` is removed, without a warning.
- AC8: A `<staging>` left behind by a killed application is removed before the service's start completes and before a download starts. When `<staging>` cannot be prepared, no process starts and the download fails as in AC6.
- AC9: Without `TRIVY_CACHE_DIR` a request starts no process, does not count as running and logs one warning that names the variable.
- AC10: A scan that starts while the download is running gets `TRIVY_SKIP_JAVA_DB_UPDATE=true`; any other scan does not get the variable.
- AC11: When a scan with that variable exits non-zero and its standard error contains `--skip-java-db-update`, the result is *failed* with `Trivy scan not possible yet: Trivy's Java DB is being downloaded in the background`, also for a `TrivyBaseUrl` with an `@`. The same error of a scan without the variable, and another error of a scan with it, keep `Trivy exited with code X: …`.
- AC12: The warning of a non-zero exit of the download carries the exit code and the same error excerpt as a scan's: last line, cut, control characters replaced, withheld when `TrivyBaseUrl` contains an `@`.
- AC13: The host registers the download as one instance, reached as `ITrivyJavaDbDownload` and run as a hosted service.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncWhenJavaDbDownloadTimesOutRequestsBackgroundDownloadAsync`; `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncWhenScanEndsOtherwiseRequestsNoDownloadAsync` (rows: general timeout, success, non-zero exit) | `TrivyVulnerabilityProviderJavaDbDownloadTests.cs` |
| AC2 | `TrivyJavaDbDownloadBackgroundServiceRequestStartsTrivyWithStagingDirectoryAsync` (rows: configured path, empty) | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC3 | `TrivyJavaDbDownloadBackgroundServiceRequestWhileRunningStartsNoSecondProcessAsync` | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC4 | `TrivyJavaDbDownloadBackgroundServiceCompletedDownloadReplacesJavaDbAsync` (rows: old DB present, no `java-db`) | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC5 | `TrivyJavaDbDownloadBackgroundServiceCurrentJavaDbKeepsFilesAsync`; `TrivyJavaDbDownloadBackgroundServiceIncompleteJavaDbCopiesNoMetadataAsync` (rows: only metadata, only DB) | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC6 | `TrivyJavaDbDownloadBackgroundServiceFailedDownloadKeepsJavaDbAndAcceptsNextRequestAsync` (rows: timeout, non-zero exit, start failure, `IOException` of the runner; each writes a partial `trivy-java.db` into staging first); `TrivyJavaDbDownloadBackgroundServiceFailedMetadataMoveKeepsNewJavaDbAsync` (a directory named `metadata.json` in `<cache>/java-db`) | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC7 | `TrivyJavaDbDownloadBackgroundServiceStopCancelsDownloadAndRemovesStagingAsync` | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC8 | `TrivyJavaDbDownloadBackgroundServiceStartRemovesLeftoverStagingAsync`; `TrivyJavaDbDownloadBackgroundServiceRequestReplacesLeftoverStagingAsync` (leftover created after `StartAsync` returned); `TrivyJavaDbDownloadBackgroundServiceUnusableStagingStartsNoProcessAsync` (a plain file at `<staging>`) | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC9 | `TrivyJavaDbDownloadBackgroundServiceRequestWithoutCacheDirectoryStartsNothingAsync` | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC10 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncSkipsJavaDbUpdateOnlyWhileDownloadRunsAsync` (rows: running, not running) | `TrivyVulnerabilityProviderJavaDbDownloadTests.cs` |
| AC11 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncMissingJavaDbDuringDownloadNamesItAsync` (rows: URL without and with `@`); `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncOtherErrorKeepsExitCodeMessageAsync` (rows: same error without the variable, other error with it) | `TrivyVulnerabilityProviderJavaDbDownloadTests.cs` |
| AC12 | `TrivyJavaDbDownloadBackgroundServiceNonZeroExitLogsErrorExcerptAsync` (rows: over-long line with a control character, URL with `@`, empty output, URL null: the excerpt is logged, warning 3434) | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC13 | `ServiceCollectionExtensionsAddDockerUpdateGuardHostRegistersOneTrivyJavaDbDownload` | `ServiceCollectionExtensionsTests.cs` |

Guards and the input only each rejects: the running check at the request (AC3, second request while the runner's task is
open); the both-files check before the metadata copy (AC5, second test); the existence check of the new DB before the
install (AC5, first test); the exit code and timeout checks before it (AC6, partial DB in staging); the variable check
before the text match (AC11, second test, first row). No unit test arranges a directory that resists deletion (the tests
may run as root): the Reviewer checks that `Create` does not catch that exception.

The service tests use the substituted `IProcessRunner`, whose answer a `TaskCompletionSource` holds open, and wait on
signals, never on the clock. They set `TRIVY_CACHE_DIR` to a temporary directory and restore it in `finally` (the
assembly runs unparallelized). To see a download end they yield (`Task.Yield`, as
`Helper/ScanLockObserver.cs`) until `IsRunning` is false, bounded by the test's cancellation token.

## Approach

1. **Request.** `CreateTimeoutResult` calls `ITrivyJavaDbDownload.Request()` in its Java DB branch. The result text
   stays: the scan did time out there.
2. **Service.** `TrivyJavaDbDownloadBackgroundService` is a plain `BackgroundService`, not a
   `ScheduledBackgroundService` (it has no interval). `Request()` returns with the AC9 warning when `TRIVY_CACHE_DIR` is
   blank; otherwise it sets the running flag with `Interlocked.CompareExchange` and, only when it was unset, writes to a
   bounded channel of capacity 1. The overridden `StartAsync` removes a leftover staging directory before it calls
   the base method (`ExecuteAsync` runs detached, so nothing could wait for a removal there); `ExecuteAsync` reads the
   channel until the stopping token ends it. The flag is cleared in a `finally` after the staging directory is
   disposed. Resource bound: one process at a time, observed through the calls `IProcessRunner` receives.
   Every exception except the host's cancellation is caught and logged.
   `StartAsync` skips the clean-up when `TRIVY_CACHE_DIR` is blank; a failed clean-up never stops the host's start. The
   AC9 test starts the service without the variable.
3. **Staging.** `TrivyJavaDbStaging` owns `<staging>`, a fixed name inside the cache directory: inside the
   cache because a rename needs the same file system (a volume may be mounted there).
   Trivy gets it as its cache directory, so its delete-and-unpack (fact 6) never touches the DB that scans read.
   `Create` removes a leftover, creates the directories and copies `metadata.json` when both current files exist: Trivy
   then decides itself whether a download is due, and a late request from a scan that started earlier costs nothing.
   When the leftover cannot be removed, `Create` throws and no process starts: a partial DB in it beside current metadata
   would otherwise be installed. `RemoveLeftover` at the start only logs that (3436).
   `TryInstall` returns false when staging holds no `trivy-java.db`; otherwise it moves the DB, then the metadata, each
   with overwrite. A scan with the old file open keeps reading it (Unix). `metadata.json` last: an
   interruption between the two only leads to another download.
4. **Scans during the download.** `RunScanAsync` reads `IsRunning` once before it builds the environment and passes the
   flag on. Move the non-zero exit branch of `RunScanAsync` into a private method that
   checks the AC11 condition before `IsManifestNotFound`. Log it as warning 3428, without the error text.
5. **Shared excerpt.** `GetErrorExcerpt` and its constant `WithheldErrorOutput` move unchanged from the provider to
   `TrivyErrorOutput`, which both callers use. The name of the `TMPDIR` variable and the default executable are needed
   twice too: make the provider's constants `internal` and reuse them, no copies.
6. **Logging** in `TrivyJavaDbDownloadLogging`: 3430 started, 3431 completed, 3432 up to date (all information); 3433
   timed out, 3434 non-zero exit, 3435 failed with exception, 3436 staging directory not removed, 3437
   `TRIVY_CACHE_DIR` not set (all warnings).

The limit of 2 hours is a constant: 1.0 GB in that time needs about 1.1 Mbit/s. The AC11 message is
shown where every scan message is.

Early draft PR: no

## Options considered

Chosen: a staging directory, while scans go on without a Java DB update. Rejected, with reasons in record 0117:
downloading straight into the cache directory, holding scans back meanwhile, leaving scans unchanged, a configurable
limit, a scheduled download.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Vulnerabilities/`: `Interfaces/ITrivyJavaDbDownload.cs`, `TrivyJavaDbDownloadBackgroundService.cs`, `TrivyJavaDbDownloadLogging.cs`, `TrivyJavaDbStaging.cs` | new |
| DockerUpdateGuard | `Vulnerabilities/TrivyErrorOutput.cs` | new, code moved from the provider |
| DockerUpdateGuard | `Vulnerabilities/TrivyVulnerabilityProvider.cs`, `TrivyVulnerabilityProviderLogging.cs` | request, skip variable, message, event 3428 |
| DockerUpdateGuard | `ServiceCollectionExtensions.cs` (`AddApplicationServices`) | registration (AC13) |

## Signatures (for the Dev's skeleton)

- `public interface ITrivyJavaDbDownload` with `bool IsRunning { get; }` and `void Request();`
- `public sealed class TrivyJavaDbDownloadBackgroundService : BackgroundService, ITrivyJavaDbDownload`
- `public TrivyJavaDbDownloadBackgroundService(IProcessRunner processRunner, IOptionsMonitor<DockerUpdateGuardOptions> optionsMonitor, ILogger<TrivyJavaDbDownloadBackgroundService> logger)`
- `internal sealed class TrivyJavaDbStaging : IDisposable`
- `public static TrivyJavaDbStaging Create(string cacheDirectory, ILogger logger)`
- `public static void RemoveLeftover(string cacheDirectory, ILogger logger)`
- `public string FullPath { get; }` and `public string TemporaryDirectory { get; }`
- `public bool TryInstall()`
- `internal static class TrivyErrorOutput` with `public static string GetExcerpt(string standardError, string trivyBaseUrl)`
- `public TrivyVulnerabilityProvider(IProcessRunner processRunner, IOptionsMonitor<DockerUpdateGuardOptions> optionsMonitor, ITrivyJavaDbDownload javaDbDownload, ILogger<TrivyVulnerabilityProvider> logger)`

`TrivyJavaDbStaging` is tested through the service. The options' `TrivyBaseUrl` may be null when the service reads it
after a reload; the service passes an empty string then. The skeleton holds the registration and the moved
`GetExcerpt` for real, and `ExecuteAsync` waits for the stopping token instead of throwing (a throwing hosted service
would stop the host in other tests); the `StartAsync` override comes with the implementation; the AC13 test is deferred to step 6.

## Test files

New: `TrivyJavaDbDownloadBackgroundServiceTests.cs`, `TrivyVulnerabilityProviderJavaDbDownloadTests.cs`; extended:
`ServiceCollectionExtensionsTests.cs`, all in `src/Tests/DockerUpdateGuard.Tests/`.

Call sites of the changed constructor, adapted by the Tester with `Substitute.For<ITrivyJavaDbDownload>()` (whose
`IsRunning` is false): both `CreateProvider` methods of `TrivyVulnerabilityProviderTests.cs`, `CreateProvider` of
`TrivyVulnerabilityProviderScanDirectoryTests.cs`, `CreateResolver` of `VulnerabilityProviderResolverTests.cs`.

Files no unit test can cover: none.

## Areas

- `docs/areas/vulnerabilities.md` (+390 words): *Trivy*, *Limits and errors*, *Related decisions*.
- `docs/areas/hosting.md` (+90 words): *Container image*.
- `docs/areas/scan-engine.md` (+35 words): *Background jobs*.
- `docs/areas/telemetry.md` (+45 words): *Credentials and external data*.

## Documentation updates

All by the Dev:

- `docs/areas/vulnerabilities.md`: the background download (trigger, single run, limit and the connection speed it needs,
  staging directory, install, failure, shutdown, `TRIVY_CACHE_DIR` required, scans meanwhile, AC11 message) and 0117;
  while downloads keep failing (warnings 3433 to 3435), Java scans can succeed on an outdated Java DB and miss newer Java
  archives, until the manual command or a completed download renews it.
  Sentences that become untrue or incomplete: the cache directory "receives
  only Trivy's Java DB"; "An outdated Java DB is fetched again by a scan that needs it"; "a killed download keeps no
  Java DB, so the next attempt starts it over"; the description of the scan's environment (the skip variable).
- `docs/areas/hosting.md`: `/tmp/trivy` "holds only the Java DB" — also `dockerupdateguard-java-db` during a download;
  the space sentence: with an outdated DB in place a background download needs up to about 4.2 GB in the cache directory
  (archive 1.0, new DB 1.6, old DB 1.6), and its archive lies there, not in `/tmp` itself; a leftover is removed at the
  next start.
- `docs/areas/scan-engine.md`: the seven recurring jobs stay seven; add that the Java DB download runs on request,
  without interval and scan run, linking Vulnerabilities.
- `docs/areas/telemetry.md`: the sentence on the scan directory's warning also covers the download's warnings 3435 and
  3436, whose exception can name a path in the cache directory and, when the process cannot be started, the configured
  executable and the working directory; Trivy's error message includes the download's.
- `docs/ARCHITECTURE.md`: §3 step 5 ("all 7 background jobs") and §8 name the on-request service beside the seven
  scheduled jobs; the client table row of `TrivyVulnerabilityProvider` names it.
- `DOCKER.md`, *"Trivy scan timed out after N seconds"*: the application now downloads the DB itself after such a
  timeout and a later scan uses it; the AC11 message; the manual command remains for a connection slower than the limit
  or a first use without waiting; correct "the next scan starts it over" and the note on repeating the command. The
  volume row for `/tmp/trivy` gets the peak size. Also: the warning on outdated Java DBs as in `vulnerabilities.md`; the
  manual command must not run during a background download either, since it writes straight into `java-db`; the
  introduction's "only Trivy's Java DB" also holds the staging directory; at the volume's ownership note, a UID that
  cannot write there makes every background download fail with a log warning while the scan names only the time-out.
- `docs/CONTRIBUTING.md`, *Updating the bundled Trivy*: add 0117 to the records that rest on the version; step 6 also
  checks facts 5 to 7 (a cache directory with only a current `metadata.json` downloads nothing; a Java scan with
  `TRIVY_SKIP_JAVA_DB_UPDATE=true` and no DB fails with the text of fact 7; `tar tzf` lists `trivy-java.db` before `metadata.json` in the archive).
- `.squad/project.md (+4 words)`, *External process execution*, reported by the Dev as exact text: add
  `Vulnerabilities/TrivyJavaDbDownloadBackgroundService.cs` and `Vulnerabilities/TrivyJavaDbStaging.cs`.

No change: `README.md` and `appsettings.json` (no new key), `INSTALL.md` (links the DOCKER.md entry), the compose files.

## Architecture check

- Fixed failure reasons (record 0009): the AC11 message is fixed text.
- One application instance: a second one sharing the cache volume could remove the other's staging directory; that
  download then fails and is requested again.

## Security considerations

- [x] Byte or length limits: the error excerpt is cut by `ResponseBodyExcerpt` after decoding, as for scans; no other limits.
- [x] Exceptions that reach a user: none; the download's failures are logged only.
- The arguments are constants; no image reference or remote text reaches the command line. The environment is
  inherited as for a scan, without the server address added.
- Paths come from `TRIVY_CACHE_DIR` (set by whoever starts the process) and constants. The recursive delete hits only
  the fixed name `dockerupdateguard-java-db` below it, and .NET's recursive delete removes links without following them.

## Decision records

- `docs/decisions/0117-the-java-db-is-downloaded-in-the-background-into-a-staging-directory-after-a-scan-timed-out-on-it.md` (Proposed)
- `docs/decisions/0116-each-trivy-scan-gets-its-own-temporary-directory-and-the-java-db-stays-with-the-scan.md`, unreleased, edited in place: option 2 and *Consequences* point to 0117.

## Challenge

1. Archive order: accepted. Record 0117 (*Consequences*) and step 6 of the CONTRIBUTING section name it.
2. Start clean-up: accepted. It moves into `StartAsync`, so it is done when the start returns (AC8, Approach 2); the
   tests wait with `Task.Yield`.
3. AC6 against Approach 3: accepted. AC6 now separates a failure before the first move from one between the moves, with a
   test of its own that also pins the order of the moves.
4. `DOCKER.md`: accepted, all three places are in *Documentation updates*.

## Security review

Approved without blocking findings. The four notes are all fixed now, none becomes an issue:

1. Unremovable leftover: `Create` throws and no process starts (AC8, Approach 3).
2. Success on an outdated Java DB: stated in `vulnerabilities.md`, `DOCKER.md` and record 0117.
3. *Failure messages and remote text* is listed under *Security areas touched*.
4. The `telemetry.md` sentence names the executable and the working directory.

## Out of scope / follow-ups

- Repeating the timed-out scan as soon as the download ends: the issue asks for the next scan to use it.

## Security notes

### Security plan review, issue #760, round 2 (mode `plan`, delta 07c5aad..12b7cb6)

**Result:** all four of my findings are resolved. The revision adds no blocking finding and two small non-blocking ones. Tier `standard` still holds.

#### My earlier findings

1. **Unremovable leftover: resolved.** `Create` now throws and no process starts (AC8, Approach 3).
   - A plain file at `<staging>` tests an unusable staging directory.
   - The plan says openly that a directory resisting deletion has no unit test, and assigns that check to the Reviewer.
2. **Success on an outdated Java DB: resolved.** It is in the plans for `vulnerabilities.md` and `DOCKER.md`, and in record 0117.
3. **Missing security area: resolved.** *Failure messages and remote text* is listed.
4. **Telemetry sentence for 3435: resolved.** It names the executable and the working directory.

#### Changes from the challenge

- **AC6, metadata move fails:** safe. The new DB is complete because Trivy exited 0. Old or missing metadata only leads to another download.
- **AC8, clean-up in `StartAsync`:** safe apart from finding 1 below. No request can be processed before the leftover is gone.
- **Archive order:** confirmed. I read the `trivy-java-db` `Makefile` (branch `main`) with `curl` and `grep`. Line 26 is `tar cvzf $(CACHE_DIR)/db/javadb.tar.gz -C $(CACHE_DIR)/db/ trivy-java.db metadata.json`. I did not download a published archive.

#### New findings

1. `[NON-BLOCKING]` **`StartAsync` has no stated behavior without `TRIVY_CACHE_DIR`.**
   - Only `Request()` checks for a blank value (Approach 2). The clean-up now runs in `StartAsync`, where an exception stops the host from starting. In `ExecuteAsync`, the plan's rule that every exception is caught and logged covered it.
   - Outside the image nothing sets the variable (fact 10). Building the path from null throws `ArgumentNullException`, and an empty value gives a path relative to the working directory.
   - Fix: add to Approach 2 "`StartAsync` skips the clean-up when `TRIVY_CACHE_DIR` is blank; a failed clean-up never stops the host's start." Let the AC9 test start the service without the variable.
   - Recommendation: fix now

2. `[NON-BLOCKING, verbatim]` **Record 0117 names the wrong source for the archive order.**
   - *Consequences* says the order rests on "the source of Trivy v0.76.2". It is set by the build of `trivy-java-db`, which publishes archives independently of Trivy releases, so it can change without a Trivy update.
   - The background download does not depend on the order, because it installs only after exit code 0. The order matters only for a scan killed while unpacking straight into `java-db`.
   - Replace the bullet that starts "The staging layout" with:

   ```
   - The staging layout, the use of `metadata.json` and the error text of a scan without a Java DB rest on the source of
     Trivy v0.76.2; a Trivy update checks them again ([CONTRIBUTING](../CONTRIBUTING.md#updating-the-bundled-trivy)). If the
     text changes, the general exit code message appears and nothing else breaks.
   - A scan killed while it unpacks the Java DB leaves no current metadata beside half a database, because `metadata.json`
     comes after the database in the archive. The build of `trivy-java-db` sets that order, independently of Trivy's
     version; the background download does not depend on it.
   ```

   - Recommendation: fix now
