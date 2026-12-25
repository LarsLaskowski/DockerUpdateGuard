# Plan: Download Trivy's Java DB in the background when a scan times out on it

Source: Issue #760
Tier: standard — a new background download and a changed scan environment; no security control is created, changed or removed.
Security areas touched: External process execution, Logging and telemetry of external data, Container image and runtime user (what the application writes under `/tmp/trivy`)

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
- AC6: A download that times out, exits non-zero, cannot be started or throws leaves `<cache>/java-db` unchanged, removes `<staging>`, logs one warning, and a later request starts a new download.
- AC7: Stopping the host cancels a running download; the stop completes after the runner has returned and `<staging>` is removed, without a warning.
- AC8: A `<staging>` left behind by a killed application is removed when the service starts and before a download starts.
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
| AC6 | `TrivyJavaDbDownloadBackgroundServiceFailedDownloadKeepsJavaDbAndAcceptsNextRequestAsync` (rows: timeout, non-zero exit, start failure, `IOException`; each writes a partial `trivy-java.db` into staging first) | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC7 | `TrivyJavaDbDownloadBackgroundServiceStopCancelsDownloadAndRemovesStagingAsync` | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC8 | `TrivyJavaDbDownloadBackgroundServiceStartRemovesLeftoverStagingAsync`; `TrivyJavaDbDownloadBackgroundServiceRequestReplacesLeftoverStagingAsync` (leftover created after the start) | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC9 | `TrivyJavaDbDownloadBackgroundServiceRequestWithoutCacheDirectoryStartsNothingAsync` | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC10 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncSkipsJavaDbUpdateOnlyWhileDownloadRunsAsync` (rows: running, not running) | `TrivyVulnerabilityProviderJavaDbDownloadTests.cs` |
| AC11 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncMissingJavaDbDuringDownloadNamesItAsync` (rows: URL without and with `@`); `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncOtherErrorKeepsExitCodeMessageAsync` (rows: same error without the variable, other error with it) | `TrivyVulnerabilityProviderJavaDbDownloadTests.cs` |
| AC12 | `TrivyJavaDbDownloadBackgroundServiceNonZeroExitLogsErrorExcerptAsync` (rows: over-long line with a control character, URL with `@`, empty output) | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC13 | `ServiceCollectionExtensionsAddDockerUpdateGuardHostRegistersOneTrivyJavaDbDownload` | `ServiceCollectionExtensionsTests.cs` |

Guards and the input only each rejects: the running check at the request (AC3, second request while the runner's task is
open); the both-files check before the metadata copy (AC5, second test); the existence check of the new DB before the
install (AC5, first test); the exit code and timeout checks before it (AC6, partial DB in staging); the variable check
before the text match (AC11, second test, first row).

The service tests use the substituted `IProcessRunner`, whose answer a `TaskCompletionSource` holds open, and wait on
signals, never on the clock. They set `TRIVY_CACHE_DIR` to a temporary directory and restore it in `finally` (the
assembly runs unparallelized). To see a download end they wait until `IsRunning` is false, bounded by the test's
cancellation token.

## Approach

1. **Request.** `CreateTimeoutResult` calls `ITrivyJavaDbDownload.Request()` in its Java DB branch. The result text
   stays: the scan did time out there.
2. **Service.** `TrivyJavaDbDownloadBackgroundService` is a plain `BackgroundService`, not a
   `ScheduledBackgroundService` (it has no interval). `Request()` returns with the AC9 warning when `TRIVY_CACHE_DIR` is
   blank; otherwise it sets the running flag with `Interlocked.CompareExchange` and, only when it was unset, writes to a
   bounded channel of capacity 1. `ExecuteAsync` first removes a leftover staging directory (AC8), then reads the
   channel until the stopping token ends it. The flag is cleared in a `finally` after the staging directory is
   disposed. Resource bound: one process at a time, observed through the calls `IProcessRunner` receives.
   Every exception except the host's cancellation is caught and logged.
3. **Staging.** `TrivyJavaDbStaging` owns `<staging>`, a fixed name inside the cache directory: inside the
   cache because a rename needs the same file system (a volume may be mounted there).
   Trivy gets it as its cache directory, so its delete-and-unpack (fact 6) never touches the DB that scans read.
   `Create` removes a leftover, creates the directories and copies `metadata.json` when both current files exist: Trivy
   then decides itself whether a download is due, and a late request from a scan that started earlier costs nothing.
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

The limit of 2 hours is a constant: 1.0 GB in that time needs about 1.1 Mbit/s. The only new user-visible
output is the AC11 message, shown where every scan message is.

Early draft PR: no

## Options considered

Chosen: a staging directory, while scans go on without a Java DB update. Record 0117 weighs it against downloading
straight into the cache directory (a scan could read half a DB), holding scans back meanwhile (one slow download would
stop every refresh for hours), leaving scans unchanged (they compete for the connection), a configurable limit and a
scheduled download.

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
would stop the host in other tests); so the AC13 test is deferred to step 6.

## Test files

New: `TrivyJavaDbDownloadBackgroundServiceTests.cs`, `TrivyVulnerabilityProviderJavaDbDownloadTests.cs`; extended:
`ServiceCollectionExtensionsTests.cs`, all in `src/Tests/DockerUpdateGuard.Tests/`.

Call sites of the changed constructor, adapted by the Tester with `Substitute.For<ITrivyJavaDbDownload>()` (whose
`IsRunning` is false): both `CreateProvider` methods of `TrivyVulnerabilityProviderTests.cs`, `CreateProvider` of
`TrivyVulnerabilityProviderScanDirectoryTests.cs`, `CreateResolver` of `VulnerabilityProviderResolverTests.cs`.

Files no unit test can cover: none.

## Areas

- `docs/areas/vulnerabilities.md` (+330 words): *Trivy*, *Limits and errors*, *Related decisions*.
- `docs/areas/hosting.md` (+90 words): *Container image*.
- `docs/areas/scan-engine.md` (+35 words): *Background jobs*.
- `docs/areas/telemetry.md` (+35 words): *Credentials and external data*.

## Documentation updates

All by the Dev:

- `docs/areas/vulnerabilities.md`: the background download (trigger, single run, limit and the connection speed it needs,
  staging directory, install, failure, shutdown, `TRIVY_CACHE_DIR` required, scans meanwhile, AC11 message) and 0117.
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
  3436; Trivy's error message includes the download's.
- `docs/ARCHITECTURE.md`: §3 step 5 ("all 7 background jobs") and §8 name the on-request service beside the seven
  scheduled jobs; the client table row of `TrivyVulnerabilityProvider` names it.
- `DOCKER.md`, *"Trivy scan timed out after N seconds"*: the application now downloads the DB itself after such a
  timeout and a later scan uses it; the AC11 message; the manual command remains for a connection slower than the limit
  or a first use without waiting; correct "the next scan starts it over" and the note on repeating the command. The
  volume row for `/tmp/trivy` gets the peak size.
- `docs/CONTRIBUTING.md`, *Updating the bundled Trivy*: add 0117 to the records that rest on the version; step 6 also
  checks facts 5 to 7 (a cache directory with only a current `metadata.json` downloads nothing; a Java scan with
  `TRIVY_SKIP_JAVA_DB_UPDATE=true` and no DB fails with the text of fact 7).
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

## Out of scope / follow-ups

- Repeating the timed-out scan as soon as the download ends: the issue asks for the next scan to use it.

## Security notes

### Security plan review, issue #760 (mode `plan`)

Reviewed `plan.md` and record 0117 at 07c5aad, against `TrivyVulnerabilityProvider.cs`, `TrivyScanDirectory.cs`, `ProcessRunner.cs`, `ResponseBodyExcerpt.cs`, the Dockerfile, the area documents and the Trivy v0.76.2 source.

**Result:** no blocking findings, four non-blocking.

**Tier:** `standard` is correct. The credential control (error output withheld when `TrivyBaseUrl` contains `@`) moves unchanged to `TrivyErrorOutput`. No other guard, permission, exposure or build trust changes.

#### Findings

1. `[NON-BLOCKING]` **An unremovable leftover can reach the install.**
   - Approach 3 and event 3436 log a failed removal of `<staging>`, but the plan does not say what `Create` does next.
   - If it continues, a partial `trivy-java.db` from a killed run could survive next to the freshly copied, current `metadata.json`. Trivy would then exit 0 without downloading (`isNewDB` reads the metadata only), and `TryInstall` would move the partial DB over the good one.
   - This is unlikely, because a file that cannot be deleted usually cannot be renamed either. The result would be an unusable DB marked as current.
   - Fix: add to Approach 3 "When the leftover cannot be removed, `Create` throws and the download fails as in AC6; no process starts." At service start (AC8), logging alone is enough.
   - Recommendation: fix now

2. `[NON-BLOCKING]` **Scans on an outdated Java DB succeed without saying so, possibly for a long time.**
   - On a connection too slow for the 2-hour limit, every failed download is followed by another request. Most scans then run with `TRIVY_SKIP_JAVA_DB_UPDATE=true` and report success on an ever older DB, so Java archives missing from it can go unidentified. Today those scans fail visibly.
   - Record 0117 accepts the old data, but neither it nor the documentation list says this can persist or how an operator notices.
   - Fix: have the planned `DOCKER.md` and `vulnerabilities.md` texts say that while downloads keep failing (warnings 3433 to 3435), Java scans can succeed on an outdated Java DB and miss newer Java archives, and that the manual command fixes this.
   - Recommendation: fix now

3. `[NON-BLOCKING]` **A security area is touched but not listed.**
   - The plan adds a user-visible failure message (AC11) and moves the code that decides which remote error text a result may carry (Approach 5). That is *Failure messages and remote text* in `.squad/project.md`.
   - I covered it in this review: the AC11 text is fixed, and the match on standard error only selects it, so no remote text or user info gets through.
   - Fix: add the area to *Security areas touched*.
   - Recommendation: fix now

4. `[NON-BLOCKING]` **The planned telemetry sentence is incomplete for event 3435.**
   - The plan extends the sentence about the scan directory's warning, whose message "can name a path in that directory". Event 3435 also covers a failed process start, and that exception's message can name the configured executable and the working directory.
   - Fix: name both in the `telemetry.md` sentence.
   - Recommendation: fix now

#### Checked, no finding

- **Command line:** the arguments are constants, so no image reference or remote text reaches them. `ProcessRunner` uses `ArgumentList` without a shell.
- **Download-only path (fact 3):** `initJavaDB` returns `SkipScan` before the server address is used, and `validateArgs` accepts a missing target. The path does not contact the Trivy server.
- **Facts 4 to 6:** confirmed in `pkg/javadb/client.go`, `pkg/oci/artifact.go` and `pkg/downloader/download.go`. I compared the first two with the v0.76.2 tag using `curl … | diff -`, and they are identical.
- **Facts 7 and 8:** the error text is in `Updater.Update`. `log.Fatal` in the tag's `pkg/log/logger.go` sets the output to `os.Stderr` even when the logger is disabled. I read this and did not run a Trivy binary.
- **Credentials:** the download gets no server address from the application, and AC12 keeps the withholding rule. An empty string for a null URL is safe.
- **Forced downloads by a scanned image:** `ContainsJavaDbDownload` looks only at Trivy's own download location, and AC3 limits the service to one process.
- **Container:** user, permissions and network destinations are unchanged. The higher disk or tmpfs peak is in the documentation list.

#### Measurement: recursive delete and links

The plan's claim that .NET's recursive delete does not follow links holds. I ran a scratch `net11.0` console program with `dotnet run -- <scratchpad>/sec-del/data`. It calls `Directory.Delete(path, true)` and `File.Move(src, dst, true)`. Output:

```
nested: staging exists=False victim kept=True
toplevel: no exception
toplevel: link exists=False victim kept=True
dangling: DirectoryNotFoundException
file: DirectoryNotFoundException
move over link: victim content=x dst is link=False
```

- Links inside `<staging>`, and `<staging>` itself being a link, are removed without touching the target. The overwriting move replaces a link instead of writing through it.
- A dangling link or a plain file at `<staging>` throws `DirectoryNotFoundException`, an `IOException`. The fix for finding 1 covers that case too.

## Challenge notes

Plan challenge, issue #760 (`/home/user/DockerUpdateGuard/specs/issue-760/plan.md`)

The plan holds up: no major objections. I read the Trivy v0.76.2 and `trivy-java-db` sources (not a running Trivy) and the repository code. Facts 1 to 11 are correct. For facts 4 and 8 I read only the code the plan names. The four constructor call sites are complete, and event ids 3428 and 3430 to 3437 are unused.

I looked hardest at one case: the triggering scan is killed while it unpacks, not while it downloads. `ContainsJavaDbDownload` is also true then. AC5 would be wrong if that left a current `metadata.json` beside half a database: Trivy would report "up to date" and the broken database would stay. It does not happen. The archive holds `trivy-java.db` before `metadata.json` (`trivy-java-db` Makefile, `db-compress`; the first entry of today's published layer is `trivy-java.db`, 1,614,950,400 bytes). A killed unpack therefore leaves only the database file, and AC5's both-files check forces a full download.

**Minor objections (for *Challenge notes*)**

1. **Lead/Dev: record that archive order.** The both-files check of AC5 is safe only because Trivy's archive unpacks `metadata.json` last, and neither the plan nor record 0117 says so.
   - Add it to the 0117 consequence that begins "The staging layout, the use of `metadata.json` and the error text …".
   - Add it to step 6 of *Updating the bundled Trivy* in `docs/CONTRIBUTING.md`: `tar tzf javadb.tar.gz` lists `trivy-java.db` before `metadata.json`.
   - Minor because the behavior is right for the bundled version.

2. **Dev/Tester: make the start clean-up of AC8 observable.** `BackgroundService.StartAsync` runs `ExecuteAsync` through `Task.Run` and returns at once (current dotnet/runtime source), so a clean-up at the top of `ExecuteAsync` has no signal a test can wait for.
   - `…StartRemovesLeftoverStagingAsync` could then check too early.
   - `…RequestReplacesLeftoverStagingAsync` could create its leftover before the start clean-up runs. It would then pass without the clean-up before the download.
   - Either call `RemoveLeftover` in an overridden `StartAsync` before `base.StartAsync`, or have both tests first wait, bounded by the cancellation token, until a leftover placed before the start is gone.
   - Bounded waits, including the one on `IsRunning`, use `Task.Yield` as `src/Tests/DockerUpdateGuard.Tests/Helper/ScanLockObserver.cs:26` does. `docs/UNIT_TESTS.md` (*Time in tests*) forbids waiting with `Task.Delay` for time to pass.
   - Minor because only the call's place or the test's wait changes.

3. **Tester/Reviewer: AC6 contradicts Approach step 3 (changes AC6).** AC6 says a download that "throws leaves `<cache>/java-db` unchanged". Approach step 3 accepts an interruption between the two moves, which leaves a new `trivy-java.db` with the old or no `metadata.json`.
   - Read AC6 as "a failure before the first file is moved leaves `<cache>/java-db` unchanged; a failure between the two moves leaves the new database without its new metadata, which only leads to another download".
   - The `IOException` row of the test belongs to the runner call, not the install.
   - Minor because the resulting behavior is harmless and already intended.

4. **Dev: three more places in `DOCKER.md` become incomplete.** The plan lists only the time-out entry and the volume row.
   - Line 9: the cache directory "holds no scan results, only Trivy's Java DB". It now also holds the staging directory during a download.
   - Lines 107–108: with a volume the running UID cannot write, the staging directory cannot be created either. Each background download then fails with a warning in the log while the scan message still names only the time-out. Say so there.
   - Time-out entry, "Run it while no vulnerability scan runs": the manual command writes straight into `java-db`, so it should also not run while a background download is running.
   - Minor because these are document details.
