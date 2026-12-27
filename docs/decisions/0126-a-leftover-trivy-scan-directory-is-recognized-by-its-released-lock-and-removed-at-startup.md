# 0126: A leftover Trivy scan directory is recognized by its released lock and removed at startup

- **Status:** Accepted
- **Date:** 2026-12-27
- **Area:** Vulnerabilities
- **Source:** Issue #767
- **Supersedes:** —

## Context

Every Trivy scan has a temporary directory that is removed with the scan
([0116](0116-each-trivy-scan-gets-its-own-temporary-directory-and-the-java-db-stays-with-the-scan.md)). When
the application is killed during a scan, or the removal fails, it stays, with a partly downloaded Java DB archive (up to
about 1 GB) and possibly the password of a private registry
([0118](0118-private-registry-credentials-reach-trivy-through-a-docker-configuration-of-the-scan.md)).
A container restart keeps it. The next start should remove it, but a second instance can share the temporary directory
and be scanning, and on a host other users can create names there too.

## Options considered

1. **A lock file in each scan directory, held open exclusively while the scan runs; the start removes the directories
   whose lock is free (chosen)** — the operating system releases the lock with the process, also after `SIGKILL`
   (measured), so a restart a second later recognizes the leftover. It works between containers that share a volume on
   one host.
2. **The process id in the directory name** — in a container the application always has the same id, and two containers
   sharing the directory do not see each other's processes.
3. **An age limit above the longest scan** — a container restarted at once finds a directory younger than the limit, so
   the password would stay until some later start: the case the issue is about.
4. **Remove every directory with the prefix** — breaks the running scans of a second instance.
5. **Remove only at shutdown** — does not run when the application is killed.

For the check of the directory's owner:

6. **Read type and owner through the platform's tar writer (chosen)** — .NET has no API for a file's owner; the entry it
   writes for a path carries both, taken from the path itself and not from a link's target (measured). No unsafe code and no
   package.
7. **Call the C library directly** — needs unsafe code in the project and a structure per platform.
8. **Rely on the operating system refusing foreign directories** — it refuses nothing to root, and the owner of a
   directory could exchange its contents for links while it is being removed.

## Decision

A scan holds an exclusive lock on a file in its directory. At startup the application removes the scan directories that
are real directories of its own user, carry a name it can have created, are not empty and whose lock nobody holds; no failure of this step stops the
startup. The behavior is stated in [Vulnerabilities](../areas/vulnerabilities.md#trivy).

## Consequences

- An empty scan directory is kept: another instance may have created it a moment ago and not locked it yet. A kill in
  that moment leaves an empty directory for good, which holds nothing.
- Between creating and locking the file, another starting instance can take the directory for a leftover. The start holds
  the lock until the directory is gone, and a scan checks after locking that its file still exists; such a scan fails
  before it writes anything, and the next refresh repeats it.
- A directory whose owner cannot be read is kept without a log entry: another user can cause that, and choose the name
  that would be logged.
- The lock is advisory. On a file system without working file locks, or with .NET's file locking switched off
  (`DOTNET_SYSTEM_IO_DISABLEFILELOCKING`), a second instance's running scan looks like a leftover. Such a directory must
  not be shared.
- Outside a container a Trivy process can outlive the killed application. The next start removes its directory all the
  same, because the lock belongs to the application, and that process then fails.
- The step runs on Linux only, where the application learns its own user from `/proc`. On other systems leftovers stay.