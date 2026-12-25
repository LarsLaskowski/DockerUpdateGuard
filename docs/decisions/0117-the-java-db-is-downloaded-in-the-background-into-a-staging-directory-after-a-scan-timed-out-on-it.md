# 0117: The Java DB is downloaded in the background into a staging directory after a scan timed out on it

- **Status:** Proposed
- **Date:** 2026-12-25
- **Area:** Vulnerabilities
- **Source:** Issue #760
- **Supersedes:** —

## Context

Trivy downloads its Java DB (about 1.0 GB) inside the first scan that needs it, within that scan's time limit
([0116](0116-each-trivy-scan-gets-its-own-temporary-directory-and-the-java-db-stays-with-the-scan.md)). On a slow
connection the scan is killed every time, and the operator had to run the download by hand whenever the database was
out of date. A download by the application runs beside scans that read the same database, and Trivy v0.76.2 deletes the
old database before it unpacks the new one (read in its source).

## Options considered

1. **Download into a staging directory inside Trivy's cache directory, move the finished files into place, and let scans
   run meanwhile without a Java DB update (chosen)** — a scan never sees half a database and does not compete for the
   connection. Needs room for the old and the new database at once, and the cache directory must be known.
2. **Download straight into the cache directory** — no extra space, but a scan during the unpacking finds no database or
   an incomplete one.
3. **Download straight into the cache directory and hold scans back until it is done** — one slow download would stop
   every refresh and manual rescan for up to its whole limit, also for images without Java archives.
4. **Leave scans unchanged while the download runs** — each Java scan would start a download of its own, slow down the
   one in the background and time out again.
5. **A configurable limit** — a further setting for a value few operators need to change; it can be added later.
6. **A scheduled download that keeps the database fresh** — about 1.0 GB every few days, also where no image with Java
   archives is scanned.

## Decision

A scan that times out on the Java DB download requests a download by the application, of which one runs at a time with a
fixed limit of its own. It works in a staging directory inside `TRIVY_CACHE_DIR`, and scans that start meanwhile run
without updating the Java DB. The behavior is stated in [Vulnerabilities](../areas/vulnerabilities.md#trivy).

## Consequences

- The operator's command is needed only where the connection is too slow even for the background limit.
- The scan that triggers the download still fails, and without any Java DB so do the Java scans until it is done. With
  an outdated one they succeed on the old data. On a connection too slow even for the background limit this lasts: such
  scans report success but can miss Java archives newer than the database, and only the log's warnings and the
  documentation say so, until the operator's command renews it.
- The cache directory needs room for the archive and both databases during a download, in memory when it lies on a tmpfs.
- Without `TRIVY_CACHE_DIR`, which the container image sets, the application downloads nothing and logs why.
- The staging layout, the use of `metadata.json` and the error text of a scan without a Java DB rest on the source of
  Trivy v0.76.2; a Trivy update checks them again ([CONTRIBUTING](../CONTRIBUTING.md#updating-the-bundled-trivy)). If the
  text changes, the general exit code message appears and nothing else breaks.
- A scan killed while it unpacks the Java DB leaves no current metadata beside half a database, because `metadata.json`
  comes after the database in the archive. The build of `trivy-java-db` sets that order, independently of Trivy's
  version; the background download does not depend on it.
- An application killed during a download leaves the staging directory, which its next start removes.