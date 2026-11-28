# Plan: A non-string environment variable of an image configuration fails the whole read

Source: Issue #578
Tier: standard — a behavior change in the parsing of untrusted registry JSON (a lookup that failed now succeeds) that creates, changes or removes no security control.
Security areas touched: Registry and Docker Scout calls (untrusted JSON of `Images/OciRegistryClient.cs`, `DockerHub/DockerHubClient.cs`); Docker Engine access (`Docker/DockerInstanceClient.cs`, only its private string-list reader moves to the shared one)

## Problem / root cause

`OciRegistryClient.TryReadEnvironmentVariables` (`src/DockerUpdateGuard/Images/OciRegistryClient.cs:450–466`) and the
inline `Env` read of `DockerHubClient.ExtractImageConfigurationAsync`
(`src/DockerUpdateGuard/DockerHub/DockerHubClient.cs:719–728`) call `element.GetString()` on every `Env` item without
checking its kind. `GetString` throws `InvalidOperationException` for a number, `true`/`false`, an object or an array;
`ExecuteAsync` of each client (OCI `:1091–1111`, Hub `:1036–1056`) catches it, logs a warning and answers *failed*
with `FailureReason.FromException` → `unexpected error` (`Infrastructure/FailureReason.cs:83`). The readable
variables, labels, creation time, OS and architecture are lost with it.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Both clients call `GetString` on every `Env` item unchecked | `OciRegistryClient.cs:461–465`, `DockerHubClient.cs:723–727` | confirmed |
| 2 | A non-string item ends the lookup *failed* with `unexpected error` and a warning | `FailureReason.cs:53–83` (no case for `InvalidOperationException`); the existing test `OciRegistryClientGetImageConfigurationAsyncNonStringEnvironmentEntryReturnsUnexpectedErrorAsync` (`OciRegistryClientTests.cs:2566`) pins it for `Env: [1]` | confirmed |
| 3 | A JSON `null` item is already dropped (`GetString` answers null, then the blank filter) | `OciRegistryClient.cs:463`, `DockerHubClient.cs:726` | confirmed |
| 4 | The Docker Engine reads its string lists through a private `ReadStringArray` that keeps only `JsonValueKind.String` items (record 0071) | `Docker/DockerInstanceClient.cs:838–851`, call sites `:773`, `:779`, `:785`, `:786`, `:807`; each caller passes a JSON object | confirmed |
| 5 | A failed configuration lookup stops base-image resolution and makes the derived runtime check return without replacing earlier findings | `RegistryBaseImageResolver.cs:144–151`, `:169–176`; `ImageScanOrchestrator.cs:315–321` | confirmed |
| 6 | The OCI image specification defines `config.Env` as an array of strings; its example configuration is the sample of this plan | `opencontainers/image-spec` v1.1.0 `config.md`, line 152 and the example at lines 259–316 (fetched) | confirmed |
| 7 | Record 0071 is unreleased and may be edited in place | `git tag --contains` on its adding commit `eb9c0a0` prints nothing (latest tag `v1.3.9`) | confirmed |
| 8 | A blob root, or a manifest `config`, that is not a JSON object also throws (`TryGetProperty` on a non-object) and fails with `unexpected error` (out of scope: follow-up) | `OciRegistryClient.cs:452`, `:819`; `DockerHubClient.cs:610`, `:673`, `:719` | confirmed |

## Acceptance criteria

- AC1: An OCI registry image configuration whose `config.Env` holds an item that is not a JSON string (a number,
  `true`/`false`, `null`, an object, an array) is answered *succeeded*; its environment variables are exactly the string
  items in their order, the labels, creation time, operating system and architecture are read, and no warning is
  logged. An `Env` of only such items gives no environment variables and *succeeded*.
- AC2: The same for a Docker Hub image configuration.
- AC3: The shared reader `JsonStringListReader.ReadStrings` answers the string items of the named array in order, with
  control characters replaced and blank results left out; an element that is not a JSON object, a missing property and
  a property that is not an array give an empty list.
- AC4: The Docker Engine's string lists (repo tags, repo digests, environment variables, root file-system layers,
  history tags) behave as before: the existing tests of record 0071 pass unchanged.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `OciRegistryClientGetImageConfigurationAsyncWhenEnvironmentItemIsNoStringSkipsItAsync` (rows `7`, `1.5`, `true`, `false`, `null`, `{ "a": "b" }`, `["x"]`); `OciRegistryClientGetImageConfigurationAsyncWhenEnvironmentHoldsOnlyNoStringItemsReturnsNoVariablesAsync` (replaces `…NonStringEnvironmentEntryReturnsUnexpectedErrorAsync`) | `src/Tests/DockerUpdateGuard.Tests/OciRegistryClientTests.cs` |
| AC2 | `DockerHubClientGetImageConfigurationAsyncWhenEnvironmentItemIsNoStringSkipsItAsync` (same rows); `DockerHubClientGetImageConfigurationAsyncWhenEnvironmentHoldsOnlyNoStringItemsReturnsNoVariablesAsync` | `src/Tests/DockerUpdateGuard.Tests/DockerHubClientTests.cs` |
| AC3 | `JsonStringListReaderReadStringsWhenItemIsNoStringSkipsIt` (same rows); `JsonStringListReaderReadStringsWhenPropertyIsNoArrayReturnsEmpty` (rows: missing, `"text"`, `7`, `{}`, `null`); `JsonStringListReaderReadStringsWhenElementIsNoObjectReturnsEmpty` (rows `[]`, `"text"`, `7`); `JsonStringListReaderReadStringsReplacesControlCharactersAndDropsBlankItems` | `src/Tests/DockerUpdateGuard.Tests/JsonStringListReaderTests.cs` |
| AC4 | existing, unchanged: `DockerInstanceClientInspectImageAsyncWhenListItemIsNoStringSkipsItAsync`, `DockerInstanceClientGetImageHistoryAsyncWhenTagIsNoStringSkipsItAsync`, `DockerInstanceClientDiscoverContainersAsyncWhenRepoDigestIsNoStringResolvesDigestAsync` | `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientListItemsTests.cs` |

The AC1 and AC2 tests read the OCI example configuration (fact 6) as one constant shared by both test classes, with
`author` replaced by the generated `Example Author <author@example.test>` and the placeholder `ITEM` inserted as the
second `Env` item, replaced per row (the way `DockerInstanceClientListItemsTests.ImageInspectDefinitionSample` does).
Expected: `Env` = `PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin`, `FOO=oci_is_a`,
`BAR=well_written_spec` in this order; both labels; `os` `linux`; `architecture` `amd64`; a creation time. The
control-character case of AC3 builds its input with escapes and asserts the escape is in the input (`.squad/team.md`,
*Escapes in files*).

## Approach

1. New `internal static class JsonStringListReader` in `src/DockerUpdateGuard/Infrastructure/JsonStringListReader.cs`
   (namespace `DockerUpdateGuard.Infrastructure`): `ReadStrings` returns `[]` when `element` is not a JSON object or
   the property is missing or not an array; otherwise the items of kind `JsonValueKind.String`, each through
   `ResponseBodyExcerpt.ReplaceControlCharacters`, without null or whitespace-only results, in order — the body of
   today's `DockerInstanceClient.ReadStringArray` plus the object check.
2. `DockerInstanceClient`: delete `ReadStringArray`; its five call sites call `JsonStringListReader.ReadStrings` with
   the same arguments.
3. `OciRegistryClient.TryReadEnvironmentVariables`: keep the `config` object check, then
   `return JsonStringListReader.ReadStrings(configElement, "Env");` (the `Env` array check moves into the reader).
4. `DockerHubClient.ExtractImageConfigurationAsync`: the `environmentVariables` ternary becomes
   `config` exists and is an object `? JsonStringListReader.ReadStrings(configElement, "Env") : []`.

No new log event and no user-visible output.

Early draft PR: no — the change is exercised by unit tests alone, no CI-only behavior.

## Options considered

1. **Leave the item out through one shared reader for Engine and both registry clients (chosen)** — the issue asks to
   decide as 0071 did; one rule in one place.
2. **Keep failing the lookup** — the issue names it; loses every readable value for an input no real registry sends
   (record 0072).
3. **A `.Where(kind == String)` in each registry client, the Engine's reader kept private** — smallest diff, but the
   same filter three times, which the duplication condition and a one-copy fix punish (record 0072).
4. **Read the list as empty when any item is not a string** — rejected in 0071, same reason.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Infrastructure/JsonStringListReader.cs` | new shared reader |
| DockerUpdateGuard | `Docker/DockerInstanceClient.cs` | `ReadStringArray` deleted, call sites use the reader |
| DockerUpdateGuard | `Images/OciRegistryClient.cs` | `TryReadEnvironmentVariables` uses the reader |
| DockerUpdateGuard | `DockerHub/DockerHubClient.cs` | `Env` read of `ExtractImageConfigurationAsync` uses the reader |

## Signatures (for the Dev's skeleton)

- `internal static class JsonStringListReader`
- `public static string[] ReadStrings(JsonElement element, string propertyName)` — two parameters, both documented;
  wrapped in a `#region Methods`.

Deleted: `DockerInstanceClient.ReadStringArray(JsonElement element, string propertyName)` is removed (private; its
callers are rewritten in the skeleton since the reader's body is the moved code).

## Test files

- `src/Tests/DockerUpdateGuard.Tests/JsonStringListReaderTests.cs` (new, Tester)
- `src/Tests/DockerUpdateGuard.Tests/OciRegistryClientTests.cs` (Tester: the test pinning `unexpected error` at
  `:2566` is replaced by the AC1 empty-list test; its old `[TestCategory("AC4")]` belonged to an earlier plan and goes
  with it)
- `src/Tests/DockerUpdateGuard.Tests/DockerHubClientTests.cs` (Tester)
- the shared sample constant: `src/Tests/DockerUpdateGuard.Tests/Data/ImageConfigurationSamples.cs` (new, Tester)

Existing test code that calls a changed signature: none (only private members change). Existing tests that feed an
`Env` (`OciRegistryClientTests.cs:1596`, `:1649`; `DockerHubClientTests.cs:2010`, `:2056`;
`OciRegistryClientPublicationTimeTests.cs:89`; `RegistryBaseImageResolverTests.cs:105`) hold string items only and
stay unchanged.

Files no unit test can cover: none.

## Areas

- `docs/areas/registries.md` (+40 words): in the *Image configuration* bullet, after the label rule: an environment
  variable that is not a JSON string (a number, `true`/`false`, `null`, an object, an array) is left out and the other
  variables are still read, linking [0072](../../docs/decisions/0072-a-registry-image-configuration-environment-variable-that-is-not-a-json-string-is-left-out.md).

## Documentation updates

- `docs/areas/registries.md` as in *Areas* (Dev, once green).
- `docs/ARCHITECTURE.md`: none — the sweep found no enumeration of the parsing helpers the change extends, and no
  guarantee or flow changes.
- `docs/areas/docker-instances.md`, `docs/areas/integration-failures.md`, `docs/areas/base-images.md`: none — their
  statements hold unchanged.
- No changelog file; the PR carries the `bug` release-notes label (orchestrator).

## Architecture check

The fixed-failure-reason guarantee (record 0009) is untouched: the change removes one path to `unexpected error` and
adds none. Remote text keeps passing `ResponseBodyExcerpt.ReplaceControlCharacters`.

## Security considerations

- [x] No limits: the reader adds none; the blob stays bounded by `RemoteJsonDocument` as today.
- [x] Exceptions reaching a user-visible reason: none new. The `InvalidOperationException` of `GetString` on an `Env`
  item can no longer occur; a non-object blob root or manifest `config` still gives `unexpected error` (fact 8,
  follow-up).

## Decision records

- `docs/decisions/0072-a-registry-image-configuration-environment-variable-that-is-not-a-json-string-is-left-out.md`
  (Proposed; index row added). `docs/decisions/0071-…` (unreleased) edited in place: its last consequence now points to
  0072.

## Out of scope / follow-ups

- Follow-up issue (orchestrator creates it): **"[Registries] A configuration blob or manifest `config` that is not a
  JSON object fails the lookup with unexpected error"** — body: `OciRegistryClient` (`:452`, `:474`, `:819`) and
  `DockerHubClient` (`:610`, `:673`, `:719`, `:729`) call `TryGetProperty` on the blob root or the manifest's `config`
  without checking it is a JSON object, so a JSON array, string or number there throws `InvalidOperationException` and
  the lookup answers *failed* with `unexpected error`. Decide whether such an answer is *failed* with a fixed reason
  (`invalid response`) or read as empty, and cover it with tests. Found while planning #578.