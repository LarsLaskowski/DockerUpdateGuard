# Plan: Document what the bundled Trivy client keeps in its cache directory

Source: Issue #705
Tier: trivial — documentation only, but it changes area documents, which tier `docs` excludes.
Security areas touched: none
Plan size: the measurement AC1 asks for needs its six cases and setup written out for the orchestrator.

## Problem / root cause

The documents say "the Trivy cache" is in `/tmp/trivy`. In client mode the scan cache and the vulnerability database
are on the server; the client directory holds only the Java DB, fetched on demand and not small (fact 4).

## Verified facts

Source: tag `v0.76.2` of `aquasecurity/trivy`, the bundled version.

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The client downloads no vulnerability database | `pkg/commands/artifact/run.go` `initDB` returns when `ServerAddr` is set | confirmed |
| 2 | Layer results are stored on the server, and only layers missing there are analyzed | `pkg/cache/remote.go` `PutBlob`; `pkg/fanal/artifact/image/image.go` `Inspect` | confirmed |
| 3 | The client writes `<cache>/java-db` when an analyzed layer holds a `.jar`, `.war`, `.ear` or `.par`; it refetches an outdated DB over a day old | `java/jar/jar.go` `PostAnalyze`; `pkg/javadb/client.go` | confirmed |
| 4 | The Java DB is "small" | Manifest `mirror.gcr.io/aquasec/trivy-java-db:1`: 1,020,171,379 bytes compressed | refuted |
| 5 | A failed Java DB download or write fails the scan | `jar.go` and `analyzer.go` return the error | confirmed |
| 6 | Temporary files go to `/tmp/trivy-<random>`, not the cache | `pkg/x/os/os.go` | confirmed |
| 7 | `/tmp/trivy` stays empty without Java and holds `java-db` with it | to verify: M1, M2, orchestrator, before step 6 | unverified |
| 8 | A repeat scan writes nothing; after losing the server cache it analyzes all layers again, slower | to verify: M3, M4, same | unverified |
| 9 | A new named volume is `root:root` 0755, so UID 64000 cannot write; `chown 64000:0` fixes it | to verify: M5, same | unverified |
| 10 | A scan killed during the download keeps no Java DB and leaves its temporary files | to verify: M6, same | unverified |

## Acceptance criteria

- AC1: `measurements.md` records commands, output and Trivy version of M1–M6.
- AC2: `docs/areas/hosting.md`, `docs/areas/vulnerabilities.md`, `docs/ARCHITECTURE.md`, `DOCKER.md` and `INSTALL.md`
  match the measurement; none suggests scan results in `/tmp/trivy`.
- AC3: They name the server's `/root/.cache` as the volume to keep, the effect of losing it, that `/tmp/trivy` needs
  no volume, when one helps (Java DB) and its permissions.
- AC4: `DOCKER.md` has a troubleshooting entry for `Trivy scan timed out after N seconds`.
- AC5: M1–M4 show no defect of the cache directory (`TRIVY_CACHE_DIR` applied, default directory writable for UID
  64000). Otherwise the plan returns to the Lead for a fix with tests.

## Verification without tests

Steps 4, 5 and the *Coverage gate* are not applicable: no production or test code changes.

- AC1: check: the orchestrator runs M1–M6, the Reviewer reads `measurements.md`
- AC2: check: the Reviewer compares each statement with `measurements.md` and sweeps for `/tmp/trivy` and "database lookup"
- AC3: check: the Reviewer, in the diff
- AC4: check: the Reviewer, in the diff
- AC5: check: the orchestrator compares M1–M4 with facts 7 and 8

## Approach

**Measurement (orchestrator, before the Dev starts).** Docker Hub manifests and both
database blobs answer through the proxy. Start `dockerd --iptables=false --bridge=none` with `HTTPS_PROXY`; run containers with
`--network host`, the proxy variables, `NO_PROXY=127.0.0.1` and the mounted CA bundle as `SSL_CERT_FILE`. Server:
`aquasec/trivy:0.76.2 server --listen 127.0.0.1:4954` with a volume on `/root/.cache`. Client: the Dockerfile's
`TRIVY_IMAGE` digest (the binary the build copies), `--user 64000:0`, its three `TRIVY_*` variables, `TRIVY_SERVER`,
and the provider's arguments with `--timeout 1800s`. After each run list `/tmp/trivy` and `/tmp/trivy-*` with owner
and size and note duration and exit code.

- M1: `library/alpine:3.20`, empty client directory.
- M2: `library/tomcat:11-jre21`, empty client directory.
- M3: M2 again, client directory emptied, server kept.
- M4: M2 again, server volume recreated; list the server's `/root/.cache`.
- M5: M4 with a new named volume on `/tmp/trivy`, before and after `chown 64000:0`.
- M6: M4 with the client killed (`SIGKILL`) during the Java DB download.

A result that contradicts facts 7–10 goes to the Lead (`revise`) before step 6.

**Documentation.** `vulnerabilities.md` states what each cache holds, `hosting.md` volumes and permissions; the
others link. Sizes read "about", with the date.

Early draft PR: no

## Affected projects and types

Documentation only.

## Signatures (for the Dev's skeleton)

None.

## Test files

None.

## Areas

- `docs/areas/vulnerabilities.md (+150 words)`: *Trivy*
- `docs/areas/hosting.md (+100 words)`: *Container image*

## Documentation updates

All by the Dev:

- `docs/areas/vulnerabilities.md`, *Trivy*: correct "only the vulnerability database lookup goes to the server"
  (facts 1–3); add the Java DB's trigger, size and refresh; at the timeout bullet, a lost server cache and a Java DB
  download as causes.
- `docs/areas/hosting.md`, *Container image*: correct the cache sentence; add the volume to keep, when a
  `/tmp/trivy` volume helps (a recreated container loses the Java DB), write access for the running UID, and the
  space `/tmp` needs, also as a tmpfs.
- `docs/ARCHITECTURE.md`, design decisions table, Trivy row: the same "only … lookup" sentence.
- `DOCKER.md`: the Trivy paragraph; an optional `/tmp/trivy` row in *Volumes and mounts*; troubleshooting entry (keep
  the server cache, raise `Vulnerabilities:RequestTimeoutSeconds`, at most 300, Java DB).
- `INSTALL.md`, *Troubleshooting*: name `dockerupdateguard-trivy-cache` as the volume to keep, link the entry.

## Architecture check

No guarantee touched.

## Security considerations

- [x] No limits.
- [x] Exceptions: none.

## Decision records

- none: no decision beyond correcting the documents

## Out of scope / follow-ups

- Standalone scan mode.
- If M6 confirms fact 10, a linked issue (text in the Lead's result): Java image scans can time out on every attempt.
