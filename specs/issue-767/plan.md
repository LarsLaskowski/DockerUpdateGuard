# Plan: Remove leftover Trivy scan directories at startup

Source: Issue #767
Tier: security — the change deletes directories in a location other users can write to, so the check that confines what is deleted is a guard, and it limits how long a registry password stays on disk.
Security areas touched: External process execution (`TrivyScanDirectory`), Secrets in configuration (private registry passwords on disk), Logging and telemetry of external data (three new log messages)

## Problem / root cause

`TrivyScanDirectory.Dispose` is the only code that removes a scan directory. It does not run when the process is killed,
and a failed removal is only logged (3427). Nothing looks for leftovers at startup, unlike the Java DB staging directory
(`TrivyJavaDbStaging.RemoveLeftover`, called from `TrivyJavaDbDownloadBackgroundService.StartAsync`).

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Each scan gets `dockerupdateguard-trivy-<random>` in `Path.GetTempPath()`, removed when the scan call ends | `TrivyScanDirectory.Create`, `Dispose`; `using` in `TrivyVulnerabilityProvider` | confirmed |
| 2 | It can hold a partial Java DB archive and `docker/config.json` with registry credentials | `ContainsJavaDbDownload`, `WriteDockerConfiguration` | confirmed |
| 3 | No startup step removes it | search for the prefix in `src`: only `TrivyScanDirectory` | confirmed |
| 4 | `InitializeDockerUpdateGuardAsync` runs before `RunAsync`, so before every hosted service and scan | `Program.cs` | confirmed |
| 5 | A `FileStream` with `FileShare.None` makes a second open in another process fail with `IOException`; after `SIGKILL` of the holder the file opens, also while a child process the holder started still runs | probe on this SDK (11.0.101, Linux) | confirmed |
| 6 | `TarWriter.WriteEntry` (format `Pax`) gives type and `Uid` of the path itself: `Directory`, or `SymbolicLink` for a link to a directory; also for a directory with mode 0 and for user ids without an account (1000680000). `V7` and `Ustar` throw for such large ids | same probe | confirmed |
| 7 | The owner of `/proc/self/task` is the process's own user | same probe as user 0, 64000 and 1000680000 | confirmed |
| 8 | `Directory.Delete(path, true)` removes links inside the tree, and a link given as the path, without touching their targets | same probe | confirmed |
| 9 | Opening a directory as a file throws `UnauthorizedAccessException`, also as root; a missing file `FileNotFoundException` | same probe | confirmed |
| 10 | Event ids 3429, 3438 and 3439 are free | search of `src` | confirmed |
| 11 | Records 0116 and 0118 are unreleased | `git tag --contains` of their commits is empty | confirmed |
| 12 | Two existing tests assert an empty scan directory | *Test files* | confirmed |

## Acceptance criteria

- AC1: At startup, before the database is contacted and before the first scan, every non-empty directory
  `dockerupdateguard-trivy-*` of the application's own user in its temporary directory that no running scan holds is
  removed with everything in it. When at least one was removed, their number is logged once (information 3429: `Removed
  {Count} leftover temporary directories of Trivy scans`). Other names stay.
- AC2: A directory whose scan still runs, in this or another instance, is kept with its contents and logged (information
  3438: `The temporary directory {Directory} of a Trivy scan is kept because the scan is still running`).
- AC3: An empty directory with the prefix is kept and nothing is logged for it.
- AC4: A directory that cannot be removed logs warning 3427 with its path and the exception, and the others are still
  removed. When the search itself fails, warning 3439 is logged (`Leftover temporary directories of Trivy scans in
  {Directory} could not be searched`). Neither stops the startup.
- AC5: A symbolic link with the prefix and a directory of another user are kept, and nothing is logged for them. A link
  inside a leftover is removed without touching its target.
- AC6: While Trivy runs, the scan's directory holds the exclusively opened file `in-use.lock` and nothing else the
  application did not need to write; after the scan the directory is gone, as before.

## Tests per criterion

All new tests that remove or keep directories run in a temporary directory of their own and carry
`[OSCondition(OperatingSystems.Linux)]`. They must pass as root and as a normal user.

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `TrivyScanDirectoryCleanupRemoveLeftoversRemovesLeftoversAndLogsCount` (one with a free `in-use.lock` and `docker/config.json`, one with a file but no lock file, one directory of another name that stays); `TrivyScanDirectoryCleanupRemoveLeftoversWithoutLeftoversLogsNothing` | `TrivyScanDirectoryCleanupTests.cs` |
| AC1 | `ApplicationInitializationExtensionsInitializeDockerUpdateGuardRemovesLeftoverScanDirectoriesBeforeDatabaseAsync` (no database context registered, so the start fails there; the leftover is gone) | `ApplicationInitializationExtensionsTests.cs` |
| AC2 | `TrivyScanDirectoryCleanupRemoveLeftoversKeepsDirectoryOfRunningScan` (a live `TrivyScanDirectory` with a Docker configuration; only the lock check keeps it) | `TrivyScanDirectoryCleanupTests.cs` |
| AC3 | `TrivyScanDirectoryCleanupRemoveLeftoversKeepsEmptyDirectory` | `TrivyScanDirectoryCleanupTests.cs` |
| AC4 | `TrivyScanDirectoryCleanupRemoveLeftoversWhenDirectoryCannotBeRemovedLogsWarningAndContinues` (`in-use.lock` is a directory: fact 9); `TrivyScanDirectoryCleanupRemoveLeftoversWhenSearchFailsLogsWarning` (missing temporary directory) | `TrivyScanDirectoryCleanupTests.cs` |
| AC5 | `TrivyScanDirectoryCleanupRemoveLeftoversKeepsLinkAndItsTarget`; `TrivyScanDirectoryCleanupRemoveLeftoversKeepsTargetOfLinkInsideLeftover`; `TrivyScanDirectoryCleanupTryRemoveKeepsDirectoryOfOtherUser` (owner id plus one; only the owner check keeps it) | `TrivyScanDirectoryCleanupTests.cs` |
| AC5 | `UnixFileOwnerGetDirectoryOwnerReturnsUserOfProcessAsync` (own directory and `/proc/self/task` both equal the output of `id -u`); `UnixFileOwnerGetDirectoryOwnerForLinkReturnsNull` | `UnixFileOwnerTests.cs` |
| AC6 | `TrivyScanDirectoryCreateHoldsLockUntilDisposed` (a second open fails while it lives; the directory is gone afterwards) and the two adapted tests under *Test files* | `TrivyScanDirectoryTests.cs` |

## Approach

- **Lock.** `TrivyScanDirectory.Create` creates `in-use.lock` right after the directory, inside the same `try`, with
  `FileMode.CreateNew`, `FileAccess.Write`, `FileShare.None`, and hands the stream to the private constructor. A
  failure is the existing "could not be created" reason; the empty directory it leaves is harmless. `Dispose` closes
  the stream before `Directory.Delete`.
- **Owner.** `UnixFileOwner` writes the path as one `Pax` entry into a `MemoryStream` and reads it back; it returns the
  user id for the entry type `Directory`, else `null`.
- **Cleanup.** `RemoveLeftovers` returns at once when the system is not Linux. It lists `dockerupdateguard-trivy-*`
  directories into an array first and returns when there is none, then reads its own user id from `/proc/self/task`
  and calls `TryRemove` for each. It logs 3429 when the count is above zero. One outer `catch (Exception)` logs 3439,
  so nothing of this step can stop the startup. An own user id of `null` removes nothing and logs 3439.
- **Order in `TryRemove`** (it matters): 1. owner is the given user, else `false`; 2. the directory has an entry, else
  `false`; 3. open `in-use.lock` with `FileMode.Open`, `FileAccess.ReadWrite`, `FileShare.None`: a missing file means a
  leftover (a removal that failed halfway), any other `IOException` means in use (3438, `false`); close it; 4.
  `Directory.Delete(directory, true)`. `IOException` and `UnauthorizedAccessException` of the other steps log 3427.
  Entries are checked before the lock because a scan creates the lock file first: a directory that is not empty has
  already got it.
- **Call.** First statement of `InitializeDockerUpdateGuardAsync` after `ApplicationInitializationStarted`, before the
  service scope is created, with `Path.GetTempPath()`. It runs synchronously: local file work only. The comment there
  about "local database work" is corrected.

Early draft PR: no

## Options considered

Weighed in record 0126: process id in the name, an age limit, removing everything with the prefix, removal at shutdown
only; for the owner check, calling the C library or relying on the operating system's refusal. Also:

- **Call it from a hosted service like the Java DB staging clean-up** — hosted services start after the database steps, so a
  start that fails there would leave the password; and `VulnerabilityRefreshBackgroundService` is registered earlier.
- **Lock file beside the directory** — keeps Trivy's directory empty, but is a second leftover to clean up.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| `DockerUpdateGuard` | `Vulnerabilities/TrivyScanDirectory.cs` | lock file, constants visible to the cleanup |
| `DockerUpdateGuard` | `Vulnerabilities/TrivyScanDirectoryCleanup.cs` (new) | search and removal |
| `DockerUpdateGuard` | `Vulnerabilities/TrivyScanDirectoryCleanupLogging.cs` (new) | 3429, 3438, 3439; 3427 is reused |
| `DockerUpdateGuard` | `Infrastructure/UnixFileOwner.cs` (new) | owner of a real directory |
| `DockerUpdateGuard` | `ApplicationInitializationExtensions.cs` | the call |

## Signatures (for the Dev's skeleton)

In `TrivyScanDirectory` (both constants with their final value, the first one exists as private):

- `internal const string DirectoryPrefix = "dockerupdateguard-trivy-";`
- `internal const string LockFileName = "in-use.lock";`

In `internal static class TrivyScanDirectoryCleanup`:

- `public static void RemoveLeftovers(string temporaryDirectory, ILogger logger)`
- `public static bool TryRemove(string directory, int userId, ILogger logger)`

In `internal static class UnixFileOwner`:

- `public static int? GetDirectoryOwner(string path)`

In `internal static partial class TrivyScanDirectoryCleanupLogging` (source-generated, final in the skeleton):

- `public static partial void LeftoverScanDirectoriesRemoved(this ILogger logger, int count);`
- `public static partial void ScanDirectoryInUse(this ILogger logger, string directory);`
- `public static partial void LeftoverScanDirectoriesNotSearched(this ILogger logger, string directory, Exception exception);`

The skeleton does not add the call in `InitializeDockerUpdateGuardAsync`: a throwing body would break the existing
startup tests. The Dev adds it in step 6.

## Test files

New: `TrivyScanDirectoryCleanupTests.cs`, `UnixFileOwnerTests.cs`. Extended: `TrivyScanDirectoryTests.cs`,
`ApplicationInitializationExtensionsTests.cs`. All in `src/Tests/DockerUpdateGuard.Tests/`. The tests share one new
helper `Helper/TemporaryDirectoryScope.cs`, which points `TMPDIR` at a directory of its own and restores it.

Existing tests the lock file changes, adapted by the Tester in step 5 to expect exactly `in-use.lock` instead of an empty
directory:

- `TrivyVulnerabilityProviderScanDirectoryTests`: `…PassesOwnTemporaryDirectoryPerScanAsync`
- `TrivyVulnerabilityProviderRegistryCredentialsTests`: `…OtherRegistryPassesNoDockerConfigurationAsync`

No changed signature has call sites in the tests. Files no unit test can cover: none. The return for other systems than
Linux stays uncovered.

## Areas

- `docs/areas/vulnerabilities.md (+130 words)`, now 4835: *Trivy*, the bullet on the scan's temporary directory: the lock
  file, what the next start removes and keeps, Linux only, the shared directory needs working file locks; *Limits and
  errors*: the two warnings do not stop the start; *Related decisions*: 0126.
- `docs/areas/hosting.md (+10 words)`, now 4987, so it must not gain more than 13: the new startup step in one short
  sentence with a link to Vulnerabilities; "Only local database work" becomes "Only local work"; in *Container image*,
  "it stays behind when … A directory left this way can hold a registry password." is replaced by a short clause that
  the next start removes a leftover.
- `docs/areas/telemetry.md (+15 words)`: the sentence on the warning about a scan directory that could not be removed
  also covers the startup and 3439.

## Documentation updates

Owner: the Dev, after the code is green, unless stated otherwise.

- The three area documents above.
- `docs/ARCHITECTURE.md`: "blocks startup on five steps" becomes six, with the new first step (link to 0126). Section on
  secrets in configuration: no change.
- `DOCKER.md`, private registries: the directory left by a killed application or a failed removal is removed at the next
  start. The sentence "directories of earlier starts are not removed" is about the certificate directories; say so.
- `.squad/project.md (+4 words)`, *External process execution*: add `Vulnerabilities/TrivyScanDirectoryCleanup.cs` and
  `Infrastructure/UnixFileOwner.cs`; the Dev reports the text, the orchestrator writes it.
- `docs/UNIT_TESTS.md (Test doubles +15 words)`: a row for `TemporaryDirectoryScope`; owner: the Tester.
- `README.md`, `INSTALL.md`: none; no setting changes.

## Architecture check

- *One instance assumed, duplicate scans wasteful but never incorrect*: kept; a second instance's running scan is
  protected by its lock.
- *Startup does no network work*: kept, the step is local file work. *Layering*: kept.

## Security considerations

- [x] Limits on parsed input: no limits; the only parsed bytes are the entry the application has just written itself.
- [x] Exceptions that reach a user: none. 3427 and 3439 carry the exception in the log only, whose message can name a
  path; no file content is read or logged.
- What is deleted is confined by: the application's own temporary directory (not its subdirectories), the fixed prefix,
  a real directory, and the own user id. Other users cannot create such a directory, so no foreign name reaches the log.
- After the owner check the path could only be exchanged by someone who may rename entries of the temporary directory;
  the sticky bit of `/tmp` prevents that. A shared directory without it is unsafe for every temporary file already.
- Running as root the owner check still compares ids, so root removes only root's directories.
- Forms the lock file can take: free, held, missing, a directory (3427, kept).

## Decision records

- `docs/decisions/0126-a-leftover-trivy-scan-directory-is-recognized-by-its-released-lock-and-removed-at-startup.md` (Proposed)
- 0116 and 0118 (unreleased): their consequence "stays until the container is recreated" now names the next start and
  links 0126; done with this plan.

## Out of scope / follow-ups

- The certificate directories `dockerupdateguard-ca.*` of the entrypoint also stay after a restart; they hold only public
  certificates, and `DOCKER.md` documents it.
