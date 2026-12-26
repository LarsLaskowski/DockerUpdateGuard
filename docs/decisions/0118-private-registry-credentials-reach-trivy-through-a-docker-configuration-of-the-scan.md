# 0118: Private registry credentials reach Trivy through a Docker configuration of the scan

- **Status:** Proposed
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
   no other host gets them, and every password works. The password is on disk while the scan runs.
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
  application is killed during a scan, or the removal fails, the file stays until the container is recreated.
- For such a scan the file replaces a Docker configuration the operator provides to Trivy; other scans keep it.
- Variables an operator sets on the application (`TRIVY_USERNAME`, `TRIVY_PASSWORD`, `TRIVY_REGISTRY_TOKEN`) are still
  inherited by every Trivy process, with the exposure described above; the documentation advises against them.
- The lookup by registry rests on Trivy's behavior; a Trivy update checks it again
  ([CONTRIBUTING](../CONTRIBUTING.md#updating-the-bundled-trivy)).