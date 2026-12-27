# 0116: Each Trivy scan gets its own temporary directory, and the Java DB stays with the scan

- **Status:** Accepted
- **Date:** 2026-12-25
- **Area:** Vulnerabilities
- **Source:** Issue #721
- **Supersedes:** —

## Context

The bundled Trivy client downloads its Java DB (about 1.0 GB) inside the first scan that meets a Java archive. The
download counts against that scan's process time, at most 310 seconds, and Trivy's own `--timeout` does not stop it. On a
slow connection the process is killed every time. A killed download keeps nothing, the message did not say what the
time went into, and each attempt left Trivy's temporary directory, whose random name only Trivy knows.

## Options considered

1. **A temporary directory per scan, handed to Trivy as `TMPDIR`; the application removes it and recognizes an unfinished
   Java DB download by its file there; the operator can run the download alone in the container (chosen)** — small, and
   safe with parallel scans. On a slow connection the operator repeats the command when the Java DB is out of date.
2. **The application downloads the Java DB in the background after such a timeout** — no manual step, but needs a limit
   of its own, single flight, shutdown handling and protection against a scan that unpacks at the same time. Built
   later, in addition to option 1: [0117](0117-the-java-db-is-downloaded-in-the-background-into-a-staging-directory-after-a-scan-timed-out-on-it.md).
3. **Let the scan run on while the download is in progress** — a stalled connection would block the refresh and a manual
   rescan for each Java image.
4. **Raise the maximum of `RequestTimeoutSeconds`** — every hung scan would get the same long limit, and the cause would
   still not be named.
5. **Delete `/tmp/trivy-*` after a kill** — also hits the directory of a parallel scan or of an operator's own Trivy run.
6. **Read the cause from Trivy's error output** — `--quiet` hides the download lines; without it the error line the
   provider reports would change.

## Decision

Every scan runs Trivy with a temporary directory of its own, which the application removes when the scan ends. A timeout
with an unfinished Java DB download in it is reported as such; the download itself keeps the scan's time limit. The
behavior is stated in [Vulnerabilities](../areas/vulnerabilities.md#trivy).

## Consequences

- The recognition rests on Trivy's file layout, read in the source of v0.76.2 and measured with that version. If a later
  version changes it, the general timeout message appears again and nothing else breaks. A Trivy update repeats the
  measurement ([CONTRIBUTING](../CONTRIBUTING.md#updating-the-bundled-trivy)).
- A repeated download command makes timeouts rarer, not impossible: a Java scan between the Java DB's expiry and the next
  run still downloads it itself.
- `TMPDIR` works on Unix only; on Windows neither the clean-up nor the recognition applies.
- When the application itself is killed during a scan, or the removal fails, that scan's directory stays until the next
  start removes it ([0126](0126-a-leftover-trivy-scan-directory-is-recognized-by-its-released-lock-and-removed-at-startup.md)).
- Option 2 was added by [0117](0117-the-java-db-is-downloaded-in-the-background-into-a-staging-directory-after-a-scan-timed-out-on-it.md)
  without changing this decision's clean-up: a scan still downloads the Java DB itself first, and its timeout starts the
  background download.