# Plan: A timed-out Trivy scan names the Java DB download and leaves no files behind

Source: Issue #721
Tier: standard — the outcome message, the environment and the clean-up of the Trivy process change; no security control is created, changed or removed.
Security areas touched: External process execution (Trivy's environment and its temporary files); Failure messages and remote text (two new fixed reasons); Logging and telemetry of external data (warnings 3426 and 3427)

## Problem / root cause

`TrivyVulnerabilityProvider.GetVulnerabilitiesAsync` gives the Trivy process `RequestTimeoutSeconds` plus 10 seconds and
`ProcessRunner.RunAsync` then kills it. Trivy fetches its Java DB inside that process, on first use. SIGKILL skips
Trivy's own clean-up, so its temporary directory stays; nobody else knows its random name, so nobody removes it. The
provider reports every timeout with the same text, so the operator cannot see that the Java DB is the cause.

## Verified facts

Trivy rows were read in the v0.76.2 source (the bundled version), shallow clone of the tag.

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The download counts against the process time, 10 seconds above the setting (1 to 300, default 120) | `TrivyVulnerabilityProvider.GetVulnerabilitiesAsync`, `_processTimeoutGracePeriod`; `DockerUpdateGuardOptionsValidator.ValidateVulnerabilityOptions` | confirmed |
| 2 | Trivy's own `--timeout` does not stop the download; only the kill does | `pkg/javadb/client.go`, `Updater.Update` uses `context.Background()`; the flag reaches HTTP only as the dial timeout (`pkg/x/http/transport.go`, `NewTransport`) | confirmed |
| 3 | All temporary files of a run lie under one directory `trivy-<random>` in Go's `os.TempDir()`, which is `$TMPDIR` on Unix | `pkg/x/os/os.go`, `initTempDir`; Go `os.TempDir` | confirmed |
| 4 | While the Java DB is downloaded and unpacked, `trivy-<n>/oci-download-<n>/javadb.tar.gz` exists; it is removed afterwards | `pkg/oci/artifact.go`, `download` (deferred `RemoveAll` after the unpacking); file name: `trivy-java-db` `.github/workflows/cron.yml` and the measurement in #721 | confirmed |
| 5 | A kill while unpacking leaves no Java DB that Trivy takes for complete | the archive holds `trivy-java.db` before `metadata.json` (`trivy-java-db` `Makefile`); without metadata `Update` downloads again | confirmed |
| 6 | `trivy image --download-java-db-only` needs no image argument and no server, fetches only the Java DB into `TRIVY_CACHE_DIR` and exits 0 | `pkg/commands/app.go`, `validateArgs`; `pkg/commands/artifact/run.go`, `initJavaDB` (returns `SkipScan` before the vulnerability DB) | confirmed |
| 7 | The command of fact 6 runs as read, end to end | M1 below, run by the orchestrator: (a) and (b) as described | confirmed |
| 8 | An outdated Java DB is fetched again: past its next-update time (Trivy logs "cached for 3 days") and not downloaded within the last day | `pkg/javadb/client.go`, `isNewDB`, `Update` | confirmed |
| 9 | On the caller's cancellation `ProcessRunner` kills the process but throws without waiting for its exit, so files could still be written while they are removed (related defect) | `ProcessRunner.RunAsync`, second `catch` | confirmed |
| 10 | The files this plan changes carry no analyzer diagnostic today | *Analyzer gate* in a scratch worktree with the five existing files touched: 0 | confirmed |

**M1** (executes the vendor binary; the issue does not ask for it): Trivy v0.76.2 from the pinned image or its release,
`TRIVY_CACHE_DIR` and `TMPDIR` set to empty scratch directories. (a) Run fact 6's command, kill it (SIGKILL) during
the download: the file of fact 4 lies under `TMPDIR`, nowhere else. (b) Run it to the end: exit 0, `java-db` in the
cache, `TMPDIR` empty. If the session is refused the binary or the registry, log that; facts 4 and 6 then rest on the
source and the design stays.

## Acceptance criteria

- AC1: Every scan starts Trivy with `TMPDIR` set to an existing, empty directory made for that scan alone, named
  `dockerupdateguard-trivy-<random>` in the application's temporary directory; `TRIVY_SERVER` stays as it is.
- AC2: That directory and everything in it are gone when the scan call ends: after success, a non-zero exit, a timeout,
  a process that cannot be started, and a cancellation.
- AC3: A timeout while Trivy fetches its Java DB (file of fact 4 present in the scan's directory) gives *failed*,
  `Trivy scan timed out after <N> seconds while Trivy was downloading its Java DB`, `<N>` being `RequestTimeoutSeconds`,
  and logs warning 3426 instead of 3424.
- AC4: Any other timeout keeps `Trivy scan timed out after <N> seconds` and warning 3424, also when a file
  `javadb.tar.gz` lies elsewhere in the scan's directory, and when that directory cannot be read.
- AC5: When the caller cancels, `ProcessRunner` throws only after the killed process has exited.
- AC6: When the directory cannot be created, no process starts and the result is *failed*, `Trivy scan failed: the
  temporary directory of the scan could not be created`.
- AC7: When the directory cannot be removed, the scan's result stays as it is and warning 3427 is logged.
- AC8: `DOCKER.md` tells the operator how to fetch the Java DB without the scan's time limit.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncPassesOwnTemporaryDirectoryPerScanAsync` (two scans, two directories; checked inside the fake runner) | `TrivyVulnerabilityProviderScanDirectoryTests.cs` |
| AC2 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncRemovesTemporaryDirectoryAsync` (one row per ending; the fake runner leaves nested files) | `TrivyVulnerabilityProviderScanDirectoryTests.cs` |
| AC3 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncWhenJavaDbDownloadTimesOutNamesItAsync` | `TrivyVulnerabilityProviderScanDirectoryTests.cs` |
| AC4 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncWhenOtherTimeoutKeepsMessageAsync` (rows: empty directory; `trivy-1/analyzer-composite-1/javadb.tar.gz`, which only the `oci-download-*` condition rejects; `trivy-1/oci-download-1/other.tar.gz`; the fake runner deletes the scan's directory and returns a timed-out result, which only the `catch` of `ContainsJavaDbDownload` turns into the general message) | `TrivyVulnerabilityProviderScanDirectoryTests.cs` |
| AC5 | `ProcessRunnerRunAsyncWhenCancelledThrowsAfterProcessExitedAsync` (Linux; the child writes its PID, then sleeps; after the throw `/proc/<pid>` is gone) | `ProcessRunnerTests.cs` |
| AC6 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncWhenTemporaryDirectoryCannotBeCreatedReturnsFailedAsync` (Linux; `TMPDIR` names a missing directory, restored in `finally`; the tests do not run in parallel) | `TrivyVulnerabilityProviderScanDirectoryTests.cs` |
| AC7 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncWhenTemporaryDirectoryCannotBeRemovedKeepsResultAsync` (the fake runner deletes the directory itself, so the removal throws `DirectoryNotFoundException`) | `TrivyVulnerabilityProviderScanDirectoryTests.cs` |
| AC8 | check: the Reviewer compares the `DOCKER.md` entry with facts 5, 6 and 8 and with M1's result | — |

AC4 pins behavior that holds today, so it is deferred to step 6; its last row is written against the implementation. AC5 depends on a race in today's code: the Tester
states in how many of 30 runs it fails before the fix, and it must pass in all 30 after it.

## Approach

- `TrivyScanDirectory` (new) owns the directory. `Create` calls `Directory.CreateTempSubdirectory` with the prefix (mode
  0700 on Unix) and turns `IOException` and `UnauthorizedAccessException` into a `ReportableException` with AC6's reason,
  since `FailureReason` would call an `IOException` "connection failed". `Dispose` deletes recursively (a symbolic link
  is removed, never followed) and logs 3427 on the same two exceptions.
- `ContainsJavaDbDownload` looks at exactly `trivy-*/oci-download-*/javadb.tar.gz`, so files Trivy extracts from an
  untrusted image do not count. It catches `IOException` and `UnauthorizedAccessException` and returns `false`; the
  provider's general `catch` would otherwise report the timeout as "connection failed". If a later Trivy renames them, the general timeout message comes back.
- The provider creates the directory inside its `try`, in a `using` block, so it is removed before the failure is mapped
  and before a cancellation leaves the method. The run and the mapping of its result move into a private method and the
  timeout result into another, which keeps `GetVulnerabilitiesAsync` shorter than today (RH2008).
- `BuildEnvironmentVariables` also gets the directory and adds `TMPDIR`. Arguments stay as they are (0015).
- `ProcessRunner`: one `catch (OperationCanceledException)` kills, waits for the exit with `CancellationToken.None`,
  rethrows if the caller cancelled and otherwise sets `timedOut`.
- `TMPDIR` is Unix only. On a Windows development machine Trivy keeps using the user's temporary directory and AC3's
  message does not appear; the shipped image is Linux.

Early draft PR: no

## Options considered

1. **A temporary directory per scan, the cause read from it, and a documented download command (chosen)** — meets the
   issue with one small type.
2. **The application downloads the Java DB itself in the background after such a timeout** — no manual step, but needs a
   limit of its own, single flight, shutdown handling and protection against a scan unpacking at the same time. Offered
   as a follow-up.
3. **Keep the scan alive while the download runs** — a stalled connection would block the refresh and a manual rescan
   for each Java image, up to the longer limit.
4. **Raise the 300-second maximum** — gives every hung scan the same long limit and still names no cause.
5. **Delete `/tmp/trivy-*` after a kill** — also hits a parallel scan's directory (`MaxParallelScans` up to 8) or an
   operator's own Trivy run.
6. **Read the cause from Trivy's error output** — `--quiet` hides the download lines, and without it the last error line
   the provider reports would change.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| `DockerUpdateGuard` | `Vulnerabilities/TrivyScanDirectory.cs` | new |
| `DockerUpdateGuard` | `Vulnerabilities/TrivyVulnerabilityProvider.cs` | directory per scan, `TMPDIR`, timeout message |
| `DockerUpdateGuard` | `Vulnerabilities/TrivyVulnerabilityProviderLogging.cs` | events 3426 and 3427 |
| `DockerUpdateGuard` | `Infrastructure/ProcessRunner.cs` | waits for the exit on cancellation |

## Signatures (for the Dev's skeleton)

- `internal sealed class TrivyScanDirectory : IDisposable`
- `public static TrivyScanDirectory Create(ILogger logger)`
- `public string FullPath { get; }`
- `public bool ContainsJavaDbDownload()`
- `public void Dispose()`
- `public static partial void TrivyJavaDbDownloadTimedOut(this ILogger logger, string imageReference, int timeoutSeconds)` — 3426, Warning, `Trivy scan timed out for {ImageReference} after {TimeoutSeconds} seconds while Trivy was downloading its Java DB`
- `public static partial void TrivyScanDirectoryNotRemoved(this ILogger logger, string directory, Exception exception)` — 3427, Warning, `The temporary directory {Directory} of a Trivy scan could not be removed`

The two log methods are generated, so the skeleton already holds them for real. The provider does not call the new type
in the skeleton.

## Test files

- `src/Tests/DockerUpdateGuard.Tests/TrivyVulnerabilityProviderScanDirectoryTests.cs` (new)
- `src/Tests/DockerUpdateGuard.Tests/ProcessRunnerTests.cs`
- `src/Tests/DockerUpdateGuard.Tests/TrivyVulnerabilityProviderTests.cs`:
  `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncPassesServerAddressThroughEnvironmentAsync` expects exactly one
  environment variable. The Tester changes it to exactly `TRIVY_SERVER` and `TMPDIR` in step 5.

No existing signature changes. Files no unit test can cover: none.

## Areas

- `docs/areas/vulnerabilities.md (+110 words)`
- `docs/areas/hosting.md (+20 words)`
- `docs/areas/telemetry.md (+25 words)`

## Documentation updates

Owner: the Dev, against the code as built.

- `docs/areas/vulnerabilities.md`, *Trivy*: `TMPDIR` beside `TRIVY_SERVER`; the directory's life (AC1, AC2); the timeout
  bullet gets AC3's message (it covers the unpacking too) and links the `DOCKER.md` entry. *Limits and errors*: the
  reason of AC6 beside the start failure, and that a failed removal is only logged. Link record 0116.
- `docs/areas/hosting.md`, *Container image*: "A killed scan leaves its `/tmp/trivy-<number>` directory behind" is no
  longer true; the scan's files lie in its own directory under `/tmp`, removed when the scan ends, and stay only when the
  application itself is killed, until the container is recreated.
- `docs/areas/telemetry.md`, *Credentials and external data*, directly after "client certificate path).": "The warning
  about a Trivy scan's temporary directory that could not be removed carries the exception too: its message can name a
  path in that directory."
- `DOCKER.md`, *"Trivy scan timed out after N seconds"*: drop the leftover sentence; name AC3's message; add
  `docker exec dockerupdateguard trivy image --download-java-db-only` with:
  - no time limit of the application applies; run it while no vulnerability scan runs;
  - it downloads only when the Java DB is missing or out of date (after about three days), so a run before that changes
    nothing;
  - repeating it, by a scheduled job on the host for example, makes timeouts rarer but does not rule them out: a Java
    scan that starts after the Java DB went out of date and before the next run downloads it itself and can time out;
  - `docker exec` does not see certificates mounted in `/app/certs`; where the download needs them, pass the
    `SSL_CERT_DIR` value from the container's start log with `-e`.

  The volume hint stays. `TRIVY_SKIP_JAVA_DB_UPDATE` is not mentioned: nobody has run it with v0.76.2.
- `docs/CONTRIBUTING.md`, *Updating the bundled Trivy*: name record 0116 beside 0015 and 0016 as resting on measurements
  of the bundled version; after step 5 insert a step that repeats M1 (with `TRIVY_CACHE_DIR` and `TMPDIR` set to empty
  directories, kill `trivy image --download-java-db-only` during the download: the only file is
  `trivy-*/oci-download-*/javadb.tar.gz` under `TMPDIR`; run it to the end: exit 0, `java-db` in the cache, `TMPDIR`
  empty); today's step 6 becomes step 7.
- `.squad/project.md (+1 words)`, *Security areas*, *External process execution*: add
  `Vulnerabilities/TrivyScanDirectory.cs` (the Dev reports the text, the orchestrator writes it).

The documented command is a single line: a failed or interrupted run leaves no half-finished state that counts as a Java
DB (fact 5), and running it again starts over.

Checked without a hit: `docs/ARCHITECTURE.md` (its Trivy sentences name `TRIVY_SERVER` only for the address),
`docs/areas/integration-failures.md`, `INSTALL.md` (links the `DOCKER.md` entry, whose heading
stays), `README.md`, `docs/UNIT_TESTS.md`.

## Architecture check

Fixed failure reasons (0009): both new texts are fixed, with a configured number at most; the exception goes to the log
only. Trivy stays an external process behind `IProcessRunner`. No guarantee changes.

## Security considerations

- [x] No limits on parsed input: only the presence of a file is checked, its content is never read.
- [x] Exceptions that reach a result: a failed creation as AC6's fixed reason; a failed removal reaches only the log
  (3427, with the temporary path).
- The directory has a random name and mode 0700, and the recursive delete works only on the path the application created.
- `TMPDIR` is added to the inherited environment; no image or remote text flows into it.

## Decision records

- `docs/decisions/0116-each-trivy-scan-gets-its-own-temporary-directory-and-the-java-db-stays-with-the-scan.md` (Proposed)

## Out of scope / follow-ups

- Files left when the application itself is killed during a scan stay until the container is recreated.
- Proposed issue, title "Download Trivy's Java DB in the background when a scan times out on it": on a connection that
  cannot fetch about 1.0 GB within `RequestTimeoutSeconds` plus 10 seconds, the operator has to repeat
  `trivy image --download-java-db-only` whenever the Java DB is out of date. The application could run that download
  itself, once at a time and with a limit of its own, and let the next scan use the result (option 2 of record 0116).

## Challenge

No major objection. The three minor ones are accepted:

1. `ContainsJavaDbDownload` on an unreadable directory: it returns `false` (*Approach*); AC4 and its test cover it.
2. `docs/CONTRIBUTING.md` missed record 0116: added to *Documentation updates*, with a step that repeats M1.
3. The `DOCKER.md` text overstated a scheduled job: it now says when the command downloads and that a Java scan can still
   time out. `TRIVY_SKIP_JAVA_DB_UPDATE` is left out, as it was not measured.

## Security review

Approved with two non-blocking findings, both fixed in this plan rather than filed, since each is part of this change:

1. *Security areas touched* missed two areas: the header names *Failure messages and remote text* and *Logging and
   telemetry of external data*. The tier stays `standard`.
2. `docs/areas/telemetry.md` lists which log entries carry an exception: added to *Areas* and *Documentation updates* with
   Security's sentence.

Security's observation needs no change: without `TRIVY_CACHE_DIR` and without a user cache directory Trivy would put its
cache into the scan's directory; the image sets `TRIVY_CACHE_DIR`. Security measured mode 0700 and that the recursive
delete removes a symbolic link without following it.
