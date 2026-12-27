# 0118: Private registry credentials reach Trivy through a Docker configuration of the scan

- **Status:** Accepted
- **Date:** 2026-12-26
- **Area:** Vulnerabilities
- **Source:** Issue #171
- **Supersedes:** —

## Context

Trivy pulls the scanned image itself and needs credentials for a private registry. The issue asked for the environment
variables `TRIVY_USERNAME` and `TRIVY_PASSWORD`. Trivy does not bind them to a registry: it offers them to every
registry the process contacts, and a scan of an image with Java archives also contacts the hosts of Trivy's Java DB
(`mirror.gcr.io`, `ghcr.io`), which would receive the private registry's password. Trivy also splits both variables at
commas and trims them, so some passwords cannot be passed (read in the source of v0.76.2; Trivy's guide on private
registries warns of the first point).

## Options considered

1. **A Docker configuration file in the scan's own temporary directory, named by `DOCKER_CONFIG` and holding only the
   entry of the scanned image's registry (chosen by the Product Manager)** — Trivy looks credentials up by registry, so
   only that registry and the token address it announces get them, and every password works. The password is on disk
   while the scan runs.
2. **The two variables, with the Java DB update switched off for these scans** — nothing leaks, but Java images fail
   until a Java DB exists, and nothing renews it when all Java images come from private registries.
3. **The two variables as they are, the leak documented** — smallest change, but sends a secret to third parties.
4. **One configuration file with all entries, written at startup** — keeps every password on disk permanently and has
   to follow configuration reloads.

## Decision

For an image whose registry has a configured entry, the application writes a Docker configuration with that entry alone
into the scan's temporary directory and passes its directory as `DOCKER_CONFIG`. It never sets `TRIVY_USERNAME` or
`TRIVY_PASSWORD`. The behavior is stated in [Vulnerabilities](../areas/vulnerabilities.md#trivy).

## Consequences

- The password is stored unencrypted on purpose, because Trivy has to read it: in a directory only the application's
  user can enter on Unix, removed with the scan's directory
  ([0116](0116-each-trivy-scan-gets-its-own-temporary-directory-and-the-java-db-stays-with-the-scan.md)). When the
  application is killed during a scan, or the removal fails, the file stays until the next start removes it
  ([0126](0126-a-leftover-trivy-scan-directory-is-recognized-by-its-released-lock-and-removed-at-startup.md)).
- For such a scan the file replaces a Docker configuration file the operator provides to Trivy; other scans keep it.
  An inherited `DOCKER_AUTH_CONFIG` is not replaced: Trivy prefers its entry for a registry to the one in the file.
- A private mirror of the Java DB on another registry gets no credentials from the operator's file during such a scan.
- A registry chooses the text of its refusal, and Trivy repeats it in its error output (measured with v0.76.2: the
  account name). A failed scan that got the file therefore reports a fixed text in place of the error output, in log
  and result. Searching the output for the values was rejected, because a registry can repeat them in another form.
  The cost: a refused login has to be examined outside the application.
- CodeQL does not report this storage: its query takes any call whose name contains `encode` for a protection, and the
  Base64 step is one. The absence of an alert says nothing about the file; the directory's mode and its removal protect
  it.
- Variables an operator sets on the application (`TRIVY_USERNAME`, `TRIVY_PASSWORD`, `TRIVY_REGISTRY_TOKEN`) are still
  inherited by every Trivy process, with the exposure described above; the documentation advises against them.
- The lookup by registry rests on Trivy's behavior; a Trivy update checks it again
  ([CONTRIBUTING](../CONTRIBUTING.md#updating-the-bundled-trivy)).