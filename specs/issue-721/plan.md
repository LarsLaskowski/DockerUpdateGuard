# Plan: A timed-out Trivy scan names the Java DB download and leaves no files behind

Source: Issue #721
Tier: standard — the outcome message, the environment and the clean-up of the Trivy process change; no security control is created, changed or removed.
Security areas touched: External process execution (Trivy's environment and its temporary files)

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
  `javadb.tar.gz` lies elsewhere in the scan's directory.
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
| AC4 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncWhenOtherTimeoutKeepsMessageAsync` (rows: empty directory; `trivy-1/analyzer-composite-1/javadb.tar.gz`, which only the `oci-download-*` condition rejects; `trivy-1/oci-download-1/other.tar.gz`) | `TrivyVulnerabilityProviderScanDirectoryTests.cs` |
| AC5 | `ProcessRunnerRunAsyncWhenCancelledThrowsAfterProcessExitedAsync` (Linux; the child writes its PID, then sleeps; after the throw `/proc/<pid>` is gone) | `ProcessRunnerTests.cs` |
| AC6 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncWhenTemporaryDirectoryCannotBeCreatedReturnsFailedAsync` (Linux; `TMPDIR` names a missing directory, restored in `finally`; the tests do not run in parallel) | `TrivyVulnerabilityProviderScanDirectoryTests.cs` |
| AC7 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncWhenTemporaryDirectoryCannotBeRemovedKeepsResultAsync` (the fake runner deletes the directory itself, so the removal throws `DirectoryNotFoundException`) | `TrivyVulnerabilityProviderScanDirectoryTests.cs` |
| AC8 | check: the Reviewer compares the `DOCKER.md` entry with facts 5, 6 and 8 and with M1's result | — |

AC4 pins behavior that holds today, so it is deferred to step 6. AC5 depends on a race in today's code: the Tester
states in how many of 30 runs it fails before the fix, and it must pass in all 30 after it.

## Approach

- `TrivyScanDirectory` (new) owns the directory. `Create` calls `Directory.CreateTempSubdirectory` with the prefix (mode
  0700 on Unix) and turns `IOException` and `UnauthorizedAccessException` into a `ReportableException` with AC6's reason,
  since `FailureReason` would call an `IOException` "connection failed". `Dispose` deletes recursively (a symbolic link
  is removed, never followed) and logs 3427 on the same two exceptions.
- `ContainsJavaDbDownload` looks at exactly `trivy-*/oci-download-*/javadb.tar.gz`, so files Trivy extracts from an
  untrusted image do not count. If a later Trivy renames them, the general timeout message comes back.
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

## Documentation updates

Owner: the Dev, against the code as built.

- `docs/areas/vulnerabilities.md`, *Trivy*: `TMPDIR` beside `TRIVY_SERVER`; the directory's life (AC1, AC2); the timeout
  bullet gets AC3's message (it covers the unpacking too) and links the `DOCKER.md` entry. *Limits and errors*: the
  reason of AC6 beside the start failure, and that a failed removal is only logged. Link record 0116.
- `docs/areas/hosting.md`, *Container image*: "A killed scan leaves its `/tmp/trivy-<number>` directory behind" is no
  longer true; the scan's files lie in its own directory under `/tmp`, removed when the scan ends, and stay only when the
  application itself is killed, until the container is recreated.
- `DOCKER.md`, *"Trivy scan timed out after N seconds"*: drop the leftover sentence; name AC3's message; add
  `docker exec dockerupdateguard trivy image --download-java-db-only` with: no time limit of the application applies; run
  it while no vulnerability scan runs; the Java DB goes out of date after about three days, and the next Java scan then
  downloads it again, so on a slow connection the command is repeated (by a scheduled job on the host, say); `docker exec`
  does not see certificates mounted in `/app/certs`, so where the download needs them pass the `SSL_CERT_DIR` value from
  the container's start log with `-e`. The volume hint stays.
- `.squad/project.md (+1 words)`, *Security areas*, *External process execution*: add
  `Vulnerabilities/TrivyScanDirectory.cs` (the Dev reports the text, the orchestrator writes it).

The documented command is a single line: a failed or interrupted run leaves no half-finished state that counts as a Java
DB (fact 5), and running it again starts over.

Checked without a hit: `docs/ARCHITECTURE.md` (its Trivy sentences name `TRIVY_SERVER` only for the address),
`docs/areas/integration-failures.md`, `docs/areas/telemetry.md`, `INSTALL.md` (links the `DOCKER.md` entry, whose heading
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

## Security notes

Plan review, issue #721, `specs/issue-721/plan.md` at 19afc6380e6fe4d3e2fdcb513e7a213fd209bb24.

**Result:** no blocking findings, two non-blocking ones. Tier `standard` is right: no security control is created, changed or removed. Server-address handling, the `--` marker and the fixed failure reasons stay as they are.

### What I checked

**Trivy source** (I cloned v0.76.2, commit 3f6334d223b52188324af3b9923b4249cd206652):
- Facts 3, 4, 6 and 8 hold (`pkg/x/os/os.go`, `pkg/oci/artifact.go`, `pkg/commands/app.go` `validateArgs`, `pkg/commands/artifact/run.go` `initJavaDB`, `pkg/javadb/client.go`).
- For fact 2, I confirmed only that `Update` uses `context.Background()`. I did not re-read the `--timeout` transport path.
- I did not re-check fact 5 (archive order).
- I did not repeat M1. Its log entry agrees with the source.

**Can an untrusted image influence the directory?**
- On the image-scan paths I read, files are created under names Trivy chooses: `analyzer-file-*`, `cached-file-*`, `jar-inner-*`, `docker-export-*`, `rpmdb-*/Packages`. Layer files are named by diff ID.
- Copies of image files are set to 0600 rather than the image's mode (`pkg/fanal/analyzer/fs.go`, `CopyFileToTemp`).
- I found no way for image content to produce `trivy-*/oci-download-*/javadb.tar.gz`. Even if it could, only the wording of the message would change.

**Directory mode and symbolic links.** I measured this with a scratch .NET 11 program that calls `Directory.CreateTempSubdirectory`, adds a file link, a directory link and a dangling link, then calls `Directory.Delete(path, true)`.
- Run as root with `dotnet out/m.dll <scratch>/r1`, and as UID 65534 with `setpriv --reuid 65534 --regid 65534 --clear-groups /usr/lib/dotnet/dotnet /tmp/m65534/out/m.dll /tmp/m65534`.
- Output as UID 65534 (root gave the same mode and link result):
```
/tmp/dockerupdateguard-trivy-SEeOe6 mode=UserExecute, UserWrite, UserRead
dir exists=False victim file kept=True
UnauthorizedAccessException: Access to the path '/tmp/dockerupdateguard-trivy-XjDCXs/ro/evil<ESC>[31m<LF>name' is denied.
```
- Mode 0700 and "a symbolic link is removed, never followed" are therefore confirmed.
- The last line comes from a read-only subdirectory I made on purpose. It shows the exception type AC7 catches, and that its message names the path (finding 2).

**Process handling.** Waiting for the exit after the kill closes the window in which Trivy could still write during the removal. The timeout branch already waits the same way.

**Documented command.** `docker exec dockerupdateguard trivy image --download-java-db-only` runs as the container's configured user and gets the image's `TRIVY_CACHE_DIR`, `TRIVY_SKIP_VERSION_CHECK` and `TRIVY_DISABLE_TELEMETRY`. It needs no secret. The entrypoint does print the `SSL_CERT_DIR` value to the start log, as the plan says.

### Findings

1. **[NON-BLOCKING] `plan.md`, header *Security areas touched*: two touched areas are missing.**
   - *Logging and telemetry of external data*: `.squad/project.md` names the `*Logging.cs` files there. The plan adds events 3426 (carries the image reference) and 3427 (carries an exception) to `TrivyVulnerabilityProviderLogging.cs`.
   - *Failure messages and remote text*: AC3 and AC6 add texts that reach a result, one of them through `ReportableException`.
   - I reviewed both areas here. The texts are fixed apart from the configured number, and 3426 carries the same data as 3424, so the tier does not change.
   - Smallest fix, replacing the header line:
     `Security areas touched: External process execution (Trivy's environment and its temporary files); Failure messages and remote text (two new fixed reasons); Logging and telemetry of external data (warnings 3426 and 3427)`

   Recommendation: fix now

2. **[NON-BLOCKING, verbatim] `docs/areas/telemetry.md`, *Credentials and external data*: this change makes the list incomplete, but the plan lists the file under "Checked without a hit".**
   - The list says which log entries carry an exception with its message: the error entries of failed calls, plus the interval-lookup warning, named explicitly. Warning 3427 would be a second such warning.
   - Its message names a local path (measured above). It holds no credential, and I found no image-controlled file name that could reach it, so logging the exception is acceptable.
   - Smallest fix: add `docs/areas/telemetry.md` to the plan's *Areas* and *Documentation updates*, and insert this directly after "client certificate path).":
```
The warning about a Trivy scan's temporary directory that could not be removed carries the exception
  too: its message can name a path in that directory.
```

   Recommendation: fix now

### Observation, no change required

If `TRIVY_CACHE_DIR` is unset and Go finds no user cache directory (neither `HOME` nor `XDG_CACHE_HOME` set), Trivy puts its cache under `os.TempDir()` (`pkg/cache/dir.go`). With this plan that is the per-scan directory, so the Java DB would be discarded after every scan. The shipped image sets `TRIVY_CACHE_DIR` and is not affected.
