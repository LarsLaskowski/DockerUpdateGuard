# Plan: Private registry credentials for Trivy scans

Source: Issue #171
Tier: security — the change stores and hands over registry credentials.
Security areas touched: Secrets in configuration; External process execution; Logging and telemetry of external data

## Problem / root cause

`TrivyVulnerabilityProvider.BuildEnvironmentVariables` passes only the server address, the temporary directory and the Java DB switch. No setting for registry credentials exists, so Trivy pulls anonymously and a scan of a private image ends *failed*.

The issue prescribes `TRIVY_USERNAME`/`TRIVY_PASSWORD`. The Product Manager replaced them on 2026-12-26 with a Docker configuration per scan (`DOCKER_CONFIG`), because of facts 3 and 4.

## Verified facts

Trivy was read at tag v0.76.2, the bundled version.

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The issue: no credentials are passed to Trivy | `BuildEnvironmentVariables`; inherited variables still reach the process (`ProcessRunner` adds to `ProcessStartInfo.Environment`) | confirmed |
| 2 | The issue: `IProcessRunner.RunAsync` takes no environment | It has a required `environmentVariables` parameter; no signature changes | refuted |
| 3 | `TRIVY_USERNAME`/`TRIVY_PASSWORD` are offered to every registry, the Java DB hosts included | `authOptions` in `pkg/remote/remote.go`; `downloadDB` in `pkg/javadb/client.go`; `mirror.gcr.io` and `ghcr.io` answer `/v2/` with a Bearer challenge (curl) | confirmed |
| 4 | Trivy splits both variables at commas and trims them | `parse` in `pkg/flag/options.go`, `ToOptions` in `pkg/flag/registry_flags.go` | confirmed |
| 5 | Without those variables Trivy uses the Docker keychain: `DOCKER_CONFIG/config.json`, entry looked up by the registry as written in the target, `auth` split at the first `:` | `authOptions`; go-containerregistry v0.22.1 `pkg/authn/keychain.go`; docker/cli v29.8.2 `file_store.go`, `decodeAuth` | confirmed |
| 6 | With such a file Trivy pulls a private image, and the Java DB host gets no `Authorization` header | to verify: measurement M1 below, orchestrator, before Security's plan review | unverified |
| 7 | The issue: the Trivy **server** needs access to the scanned registries | The CLI in the application container pulls the image, the server only gets the analysis (`docs/areas/vulnerabilities.md`, *Trivy*; `DOCKER.md`, introduction) | refuted |
| 8 | The scan's directory is removed after every ending, and only its owner can enter it on Unix | `TrivyScanDirectory.Dispose`; `Directory.CreateTempSubdirectory` creates it with mode 0700 (.NET documentation) | confirmed |
| 9 | Parsed references have a lower-case registry host with its port, and every Docker Hub spelling becomes `docker.io` | `ImageReferenceParser.Parse` | confirmed |
| 10 | CodeQL's cleartext-storage query reports a password that flows into a file write, but not through a call whose name contains `encode` | `ExternalLocationSink.qll`, `CleartextStorageQuery.qll`, read in `github/codeql`; whether the pull request stays clean shows in its CodeQL run (step 11) | confirmed |
| 11 | The production files edited here and `DockerUpdateGuardOptionsValidatorTests.cs` carry no diagnostic today; the other extended test files were not checked | *Analyzer gate* in a scratch worktree with a comment added to each: 0 diagnostics, PASS | confirmed |

**M1** (orchestrator; it runs a downloaded vendor binary; the issue calls an end-to-end check optional, the Lead asks for it because the design rests on it). Trivy v0.76.2, taken from the digest-pinned image or the release with its checksum checked, against two local HTTP stand-ins: a registry with Basic authentication holding a small image with a `.jar`, and a second host named by `TRIVY_JAVA_DB_REPOSITORY` that answers `/v2/` with 401 and a Bearer challenge and logs every request's headers. `trivy image --format cyclonedx` needs no vulnerability database. Cases:

- (a) `DOCKER_CONFIG` with the registry's entry and the password `p,a:s s#1`: the image is pulled, the second host sees no `Authorization`.
- (b) A wrong password: non-zero exit, and neither password nor `auth` value in the error output.
- (c) Control with `TRIVY_USERNAME`/`TRIVY_PASSWORD`: the second host does see `Authorization`, so the observation works.

If (a) or (b) differs, the plan comes back to the Lead before step 4.

## Acceptance criteria

`<entry>` is `DockerUpdateGuard:Vulnerabilities:TrivyRegistryCredentials`, `<i>` the position in the list, counted from 0.

- AC1: When a configured `Registry` equals the image's registry, port included and ignoring case, the Trivy process gets `DOCKER_CONFIG` naming a directory inside the scan's temporary directory. Its `config.json` holds one entry, keyed by the registry as it stands in the scan target, whose `auth` is the Base64 of `<Username>:<Password>` in UTF-8, unchanged also for a comma, a colon, spaces or non-ASCII characters in the password.
- AC2: Without a matching entry (another host, the same host with another port, a `docker.io` image) the process gets no `DOCKER_CONFIG` and no file is written: the environment is as today.
- AC3: User name, password and `auth` value appear in no argument, no environment value, no log entry and no result message, also when Trivy exits non-zero. `TRIVY_USERNAME` and `TRIVY_PASSWORD` are never set, and the Java DB background download gets no `DOCKER_CONFIG`.
- AC4: The file is gone when the scan call has ended, after success, a non-zero exit, a timeout, a start failure and a cancellation.
- AC5: When the file cannot be written, the reason is `the registry credentials of the scan could not be written`, and Trivy is not started.
- AC6: With `Enabled` `true` and `Provider` `Trivy`, a blank `Registry`, `Username` or `Password` fails validation with `'<entry>:<i>:<property>' must be configured`, one failure per blank value.
- AC7: Under the same condition, a `Registry` that is not a host with an optional port (a scheme, a path, user info) or that is a Docker Hub host fails with `'<entry>:<i>:Registry' must be a registry host with an optional port, other than Docker Hub`. The message does not contain the value.
- AC8: Under the same condition, a repeated `Registry`, compared trimmed and ignoring case, fails with `'<entry>' contains duplicate registry '<Registry>'`.
- AC9: Complete, distinct entries bound from configuration pass, `Registry` is trimmed and `Username` and `Password` are kept as given. With another provider or `Enabled` `false` the entries are not validated.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncMatchingRegistryPassesDockerConfigurationAsync` (rows: same case, other case, host with port, password `p,a:s s#ü`) | `TrivyVulnerabilityProviderRegistryCredentialsTests.cs` |
| AC2 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncOtherRegistryPassesNoDockerConfigurationAsync` (rows: other host, other port, `docker.io`; asserts the exact set of keys) | `TrivyVulnerabilityProviderRegistryCredentialsTests.cs` |
| AC3 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncKeepsCredentialsOutOfProcessCallAndLogAsync` (rows: exit code 0 and 1) | `TrivyVulnerabilityProviderRegistryCredentialsTests.cs` |
| AC3 | `TrivyJavaDbDownloadBackgroundServiceDownloadPassesNoRegistryCredentialsAsync` | `TrivyJavaDbDownloadBackgroundServiceTests.cs` |
| AC4 | `TrivyVulnerabilityProviderGetVulnerabilitiesAsyncRemovesDockerConfigurationAsync` (one row per ending) | `TrivyVulnerabilityProviderRegistryCredentialsTests.cs` |
| AC5 | `TrivyScanDirectoryWriteDockerConfigurationWhenDirectoryIsBlockedThrowsReportableException` (a file named `docker` stands in the way) | `TrivyScanDirectoryTests.cs` |
| AC6 | `DockerUpdateGuardOptionsValidatorIncompleteTrivyRegistryCredentialReturnsFailure` (each property, empty and whitespace, second entry so the position shows) | `DockerUpdateGuardOptionsValidatorTests.cs` |
| AC7 | `DockerUpdateGuardOptionsValidatorInvalidTrivyCredentialRegistryReturnsFailure` (`https://registry.example.com`, `registry.example.com/team`, `user:pw@registry.example.com`, `docker.io`, `index.docker.io`) | `DockerUpdateGuardOptionsValidatorTests.cs` |
| AC8 | `DockerUpdateGuardOptionsValidatorDuplicateTrivyCredentialRegistryReturnsFailure` | `DockerUpdateGuardOptionsValidatorTests.cs` |
| AC9 | `DockerUpdateGuardOptionsValidatorValidTrivyRegistryCredentialsReturnSuccess`, `DockerUpdateGuardOptionsValidatorTrivyRegistryCredentialsOfOtherProviderAreNotValidated` | `DockerUpdateGuardOptionsValidatorTests.cs` |
| AC9 | `DockerUpdateGuardOptionsPostConfigurePostConfigureTrimsTrivyCredentialRegistryOnly` | `DockerUpdateGuardOptionsPostConfigureTests.cs` |
| AC9 | `ServiceCollectionExtensionsTrivyRegistryCredentialsAreBoundFromConfiguration` | `ServiceCollectionExtensionsTests.cs` |

The provider tests read `config.json` inside the substituted process call, since it is gone afterwards. The AC2, AC3 (Java DB) and "not validated" tests pin behavior that holds without the change; those that pass on the skeleton are deferred to step 6.

## Approach

- **Options.** `TrivyRegistryCredentials` is an `IList` like `DockerInstances`. `DockerUpdateGuardOptionsPostConfigure` trims each `Registry` that is not empty.
- **Validation.** A private helper, called in the existing Trivy branch of `ValidateVulnerabilityOptions`, walks the list with its index. For `Registry` the order is blank, then invalid, then duplicate, so a value that may hold credentials (`user:pw@host`) is never echoed. It reuses `RegistryReferenceValidator.IsValidRegistry` and `DockerHubHosts.IsDockerHubHost`, on the trimmed value.
- **Matching.** `RunScanAsync` reads the entry from the options snapshot of the scan. A private static method of the provider picks the first entry whose `Registry` equals `ImageReference.Registry` with `OrdinalIgnoreCase`. AC7 already keeps Docker Hub entries out, so the provider has no check of its own for them.
- **File.** `TrivyScanDirectory.WriteDockerConfiguration` creates `docker/config.json` below the scan's directory with `{"auths":{"<registry>":{"auth":"<Base64>"}}}`, serialized with `System.Text.Json` (never concatenated), and returns the directory. The Base64 value comes from a private method named `EncodeAuth`, after Docker's own `encodeAuth` (fact 10). The storage in clear text is deliberate and recorded in 0118. `IOException` and `UnauthorizedAccessException` become a `ReportableException` with the AC5 text, as `Create` does; the provider's existing `catch` turns it into the result.
- **Environment.** `BuildEnvironmentVariables` takes the directory as an optional value and adds `DOCKER_CONFIG` when it is set. Nothing else in the process call changes.
- **Length.** `RunScanAsync` grows by two statements. If RH2008 or RH2009 reports it, the Dev moves the choice of the executable into a private method.

Early draft PR: no

## Options considered

1. Docker configuration per scan — chosen by the Product Manager.
2. The two variables with the Java DB update switched off — Java images from private registries would fail or use an ageing database.
3. The two variables exactly as the issue says — sends the password to the Java DB hosts and breaks on commas.
4. One file with all entries written at startup — every password on disk permanently, and reloads to follow.

Details: record 0118.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Configuration/TrivyRegistryCredentialOptions.cs` | new |
| DockerUpdateGuard | `Configuration/VulnerabilityOptions.cs` | new property |
| DockerUpdateGuard | `Configuration/DockerUpdateGuardOptionsValidator.cs`, `Configuration/DockerUpdateGuardOptionsPostConfigure.cs` | rules, trimming |
| DockerUpdateGuard | `Vulnerabilities/TrivyScanDirectory.cs` | writes the file |
| DockerUpdateGuard | `Vulnerabilities/TrivyVulnerabilityProvider.cs` | match and `DOCKER_CONFIG` |
| DockerUpdateGuard | `appsettings.json` | `"TrivyRegistryCredentials": []` after `TrivyExecutablePath` |

## Signatures (for the Dev's skeleton)

- `public class TrivyRegistryCredentialOptions`
- `public string Registry { get; set; } = string.Empty;`
- `public string Username { get; set; } = string.Empty;`
- `public string Password { get; set; } = string.Empty;`
- `public IList<TrivyRegistryCredentialOptions> TrivyRegistryCredentials { get; set; } = [];` in `VulnerabilityOptions`
- `public string WriteDockerConfiguration(string registry, TrivyRegistryCredentialOptions credential)` in the internal `TrivyScanDirectory`

The options properties are real in the skeleton, so the binding test of AC9 is deferred to step 6. The provider does not call the new method before step 6.

## Test files

- New: `TrivyVulnerabilityProviderRegistryCredentialsTests.cs`, `TrivyScanDirectoryTests.cs`
- Extended: `TrivyJavaDbDownloadBackgroundServiceTests.cs`, `DockerUpdateGuardOptionsValidatorTests.cs`, `DockerUpdateGuardOptionsPostConfigureTests.cs`, `ServiceCollectionExtensionsTests.cs`

All in `src/Tests/DockerUpdateGuard.Tests/`. Existing call sites of a changed signature: none. Files no unit test can cover: none.

## Areas

- `docs/areas/vulnerabilities.md` (+260 words)
- `docs/areas/hosting.md` (+50 words)
- `docs/areas/telemetry.md` (+50 words)
- `docs/areas/web-ui.md` (+5 words)

## Documentation updates

Dev, after the code is green:

- `docs/areas/vulnerabilities.md`: *Configuration* table row and the rules of AC6 to AC9; the reload sentence (each Trivy call reads the current entries too); *Trivy*: `DOCKER_CONFIG`, its content, the match and its lifetime, that it replaces an operator's Docker configuration for that scan, and that inherited `TRIVY_USERNAME`, `TRIVY_PASSWORD` or `TRIVY_REGISTRY_TOKEN` go to every registry; *Limits and errors*: the AC5 text; *Related decisions*: 0118.
- `docs/areas/hosting.md`: the list of secrets under loading configuration; *Validation*: messages may also name a configured registry host; *Container image*: a directory left by a killed application can hold a registry password.
- `docs/areas/telemetry.md`, *Credentials and external data*: add the registry credentials to the list of values never logged; "Credentials travel only in request headers" gets its exceptions (the scan's Docker configuration, `TRIVY_SERVER`); both lists of what validation failures name get the registry host.
- `docs/areas/web-ui.md`, *Secrets*: add the registry credentials to the list.
- `docs/ARCHITECTURE.md`, *Secrets in configuration*: add the registry credentials to the list and one sentence on `DOCKER_CONFIG`, linking 0118.
- `docs/CONTRIBUTING.md`, *Updating the bundled Trivy*: 0118 in the list of records, and M1's cases as a step.
- `README.md`: a row in the `Vulnerabilities` table.
- `DOCKER.md`: a row in the settings table and a section with a JSON example and the environment form (`DockerUpdateGuard__Vulnerabilities__TrivyRegistryCredentials__0__Registry` and so on). It says that the credentials are plain configuration values like the other secrets, that a read-only account is enough, that the password is on disk during a scan, and that the application container, not the Trivy server, needs network access to the registry (fact 7; this replaces the statement the issue asks for).
- `.squad/project.md` (+4 words), *Secrets in configuration*: the Dev reports, the orchestrator writes "the Docker Hub PAT, Portainer password and API token, private registry passwords, database password".

`INSTALL.md` and the compose files stay as they are: the setting is optional. No documentation links a third-party page.

## Architecture check

Layering is unchanged and there is no new client or service. The guarantee of fixed failure reasons holds: AC5 is a fixed text. The trusted-perimeter posture is unchanged.

## Security considerations

- [x] Limits on parsed input: no limits; `Registry` keeps the existing length bound of `IsValidRegistry`.
- [x] Exceptions reaching a user-visible message: the write failure, with the fixed AC5 text. The log entry carries the exception, whose message can name the path but no content.
- The credentials go only to the registry the operator named, and to the token address that registry announces.
- Forms of `Registry` that `IsValidRegistry` accepts: a DNS name, an IPv4 address or a bracketed IPv6 address, each with an optional port. It rejects a scheme, a path, `@`, whitespace and an empty value. A name without dot or port is accepted but never matches, since the parser reads it as part of a Docker Hub repository; `localhost` does match.
- The file mode is not set separately: the 0700 parent directory protects it on Unix. On Windows the user's temporary directory does.

## Decision records

- `docs/decisions/0118-private-registry-credentials-reach-trivy-through-a-docker-configuration-of-the-scan.md` (Proposed)

## Out of scope / follow-ups

- Credentials for Docker Hub images (the issue excludes them) and for the application's own registry client, which reads tags of private registries anonymously.