# Plan: A non-string environment variable of an image configuration fails the whole read

Source: Issue #578
Tier: standard — a behavior change in the parsing of untrusted registry JSON (a lookup that failed now succeeds) that creates, changes or removes no security control.
Security areas touched: Registry and Docker Scout calls (untrusted JSON of `Images/OciRegistryClient.cs`, `DockerHub/DockerHubClient.cs`); Docker Engine access (`Docker/DockerInstanceClient.cs`, only its private string-list reader moves to the shared one)

## Problem / root cause

`OciRegistryClient.TryReadEnvironmentVariables` (`src/DockerUpdateGuard/Images/OciRegistryClient.cs:450–466`), the
inline `Env` read of `DockerHubClient.ExtractImageConfigurationAsync`
(`src/DockerUpdateGuard/DockerHub/DockerHubClient.cs:719–728`) and the tag loop of
`OciRegistryClient.ReadTagNamesAsync` (`OciRegistryClient.cs:705–713`) call `element.GetString()` on every item
without checking its kind. `GetString` throws `InvalidOperationException` for a number, `true`/`false`, an object or
an array; `ExecuteAsync` of each client (OCI `:1091–1111`, Hub `:1036–1056`) catches it, logs a warning and answers
*failed* with `FailureReason.FromException` → `unexpected error` (`Infrastructure/FailureReason.cs:83`), as released
record 0029 states. The readable values of the answer are lost with it.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Both clients call `GetString` on every `Env` item unchecked; the OCI tag listing on every `tags` item | `OciRegistryClient.cs:461–465`, `:705–713`; `DockerHubClient.cs:723–727` | confirmed |
| 2 | A non-string item ends the call *failed* with `unexpected error` and a warning | `FailureReason.cs:53–83`; pinned by `OciRegistryClientGetImageConfigurationAsyncNonStringEnvironmentEntryReturnsUnexpectedErrorAsync` (`OciRegistryClientTests.cs:2566`, `Env: [1]`) and `OciRegistryClientGetTagsAsyncNonStringTagReturnsUnexpectedErrorAsync` (`:2541`, `tags: [1, 2]`) | confirmed |
| 3 | Released record 0029 states this as a consequence and rejected tolerant reading (its option 4) | `docs/decisions/0029-…`, *Options considered* 4 and *Consequences* 2; `git tag --contains` on its commit lists `v1.3.9`, `v1.3.10` | confirmed |
| 4 | A JSON `null` item is already dropped (blank filter; `IsValidTag(null)` is false) | `OciRegistryClient.cs:463`, `:707–709`; `DockerHubClient.cs:726`; `RegistryReferenceValidator.cs:175` | confirmed |
| 5 | The Engine reads its string lists through a private `ReadStringArray` that keeps only string items (record 0071) | `Docker/DockerInstanceClient.cs:838–851`, call sites `:773`, `:779`, `:785`, `:786`, `:807`; each caller passes a JSON object | confirmed |
| 6 | A failed configuration lookup stops base-image resolution and the derived runtime check keeps its earlier findings | `RegistryBaseImageResolver.cs:144–151`, `:169–176`; `ImageScanOrchestrator.cs:315–321` | confirmed |
| 7 | The OCI image specification defines `config.Env` as an array of strings; its example configuration is the sample of this plan | `opencontainers/image-spec` v1.1.0 `config.md`, line 152 and the example at lines 259–316 (fetched) | confirmed |
| 8 | Record 0071 is unreleased and may be edited in place | `git tag --contains` on its adding commit `eb9c0a0` prints nothing (latest tag `v1.3.10`) | confirmed |
| 9 | Control-character replacement before `IsValidTag` changes no tag result: a tag with a control character fails the ASCII tag grammar before and as a name with a space after | `RegistryReferenceValidator.cs:175`; the grammar in `docs/areas/registries.md` | confirmed |
| 10 | A root or a manifest `config` that is not a JSON object, and a Docker Hub listing item that is not an object, also throw (`TryGetProperty` on a non-object) and fail with `unexpected error` (out of scope: follow-up) | `OciRegistryClient.cs:452`, `:699`, `:819`; `DockerHubClient.cs:195`, `:272`, `:610`, `:673`, `:719` | confirmed |

## Acceptance criteria

- AC1: An OCI registry image configuration whose `config.Env` holds an item that is not a JSON string (a number,
  `true`/`false`, `null`, an object, an array) is answered *succeeded*; its environment variables are exactly the string
  items in their order, the labels, creation time, operating system and architecture are read, and no warning is
  logged. An `Env` of only such items gives no environment variables and *succeeded*.
- AC2: The same for a Docker Hub image configuration.
- AC3: The shared reader `JsonStringListReader.ReadStrings` answers the string items of the named array in order, with
  control characters replaced and blank results left out; a missing property and a property that is not an array give
  an empty list; an element that is not a JSON object throws `InvalidOperationException` as today, so a body of another
  shape still fails the call under 0029.
- AC4: The Docker Engine's string lists (repo tags, repo digests, environment variables, root file-system layers,
  history tags) behave as before: the existing tests of record 0071 pass unchanged.
- AC5: An OCI tag listing page whose `tags` holds an item that is not a JSON string is answered *succeeded* with
  exactly the other tags in their order, the skipped item neither inspected nor counted toward the maximum count, and
  no failure warning is logged; a page of only such items gives no tags and *succeeded*.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `OciRegistryClientGetImageConfigurationAsyncWhenEnvironmentItemIsNoStringSkipsItAsync` (rows `7`, `1.5`, `true`, `false`, `null`, `{ "a": "b" }`, `["x"]`); `OciRegistryClientGetImageConfigurationAsyncWhenEnvironmentHoldsOnlyNoStringItemsReturnsNoVariablesAsync` (replaces `…NonStringEnvironmentEntryReturnsUnexpectedErrorAsync`) | `src/Tests/DockerUpdateGuard.Tests/OciRegistryClientTests.cs` |
| AC2 | `DockerHubClientGetImageConfigurationAsyncWhenEnvironmentItemIsNoStringSkipsItAsync` (same rows); `DockerHubClientGetImageConfigurationAsyncWhenEnvironmentHoldsOnlyNoStringItemsReturnsNoVariablesAsync` | `src/Tests/DockerUpdateGuard.Tests/DockerHubClientTests.cs` |
| AC3 | `JsonStringListReaderReadStringsWhenItemIsNoStringSkipsIt` (same rows); `JsonStringListReaderReadStringsWhenPropertyIsNoArrayReturnsEmpty` (rows: missing, `"text"`, `7`, `{}`, `null`); `JsonStringListReaderReadStringsWhenElementIsNoObjectThrows` (rows `[]`, `"text"`, `7`); `JsonStringListReaderReadStringsReplacesControlCharactersAndDropsBlankItems` | `src/Tests/DockerUpdateGuard.Tests/JsonStringListReaderTests.cs` |
| AC4 | existing, unchanged: `DockerInstanceClientInspectImageAsyncWhenListItemIsNoStringSkipsItAsync`, `DockerInstanceClientGetImageHistoryAsyncWhenTagIsNoStringSkipsItAsync`, `DockerInstanceClientDiscoverContainersAsyncWhenRepoDigestIsNoStringResolvesDigestAsync` | `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientListItemsTests.cs` |
| AC5 | `OciRegistryClientGetTagsAsyncWhenTagIsNoStringSkipsItAsync` (same rows); `OciRegistryClientGetTagsAsyncWhenTagsHoldOnlyNoStringItemsReturnsNoTagsAsync` (replaces `…NonStringTagReturnsUnexpectedErrorAsync`) | `src/Tests/DockerUpdateGuard.Tests/OciRegistryClientTests.cs` |

The AC1 and AC2 tests read the OCI example configuration (fact 7) as one constant shared by both test classes, with
`author` replaced by the generated `Example Author <author@example.test>` and the placeholder `ITEM` inserted as the
second `Env` item, replaced per row (as `DockerInstanceClientListItemsTests.ImageInspectDefinitionSample` does).
Expected: `Env` = `PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin`, `FOO=oci_is_a`,
`BAR=well_written_spec` in this order; both labels; `os` `linux`; `architecture` `amd64`; a creation time. The AC5
tests use the shape of the *Listing Tags* answer of the OCI distribution specification (`{ "name": …, "tags": [ … ] }`,
whose example holds placeholders only) with generated names, `ITEM` between two of them, and a maximum count equal to
the number of string tags, so a counted skipped item would drop the last one. The control-character case of AC3 builds
its input with escapes and asserts the escape is in the input (`.squad/team.md`, *Escapes in files*).

## Approach

1. New `internal static class JsonStringListReader` in `src/DockerUpdateGuard/Infrastructure/JsonStringListReader.cs`
   (namespace `DockerUpdateGuard.Infrastructure`): `ReadStrings` returns `[]` when the property is missing or not an
   array; otherwise the items of kind `JsonValueKind.String`, each through `ResponseBodyExcerpt.ReplaceControlCharacters`,
   without null or whitespace-only results, in order — the body of today's `DockerInstanceClient.ReadStringArray`,
   unchanged. It adds no object check: `TryGetProperty` on a non-object element keeps throwing
   `InvalidOperationException`, so a root of another shape still fails the call (0029; every Engine caller passes an
   object). A string that does not decode still throws
   in `GetString` and stays `invalid response` (record 0019).
2. `DockerInstanceClient`: delete `ReadStringArray`; its five call sites call `JsonStringListReader.ReadStrings` with
   the same arguments.
3. `OciRegistryClient.TryReadEnvironmentVariables`: keep the `config` object check, then
   `return JsonStringListReader.ReadStrings(configElement, "Env");`.
4. `DockerHubClient.ExtractImageConfigurationAsync`: the `environmentVariables` ternary becomes
   `config` exists and is an object `? JsonStringListReader.ReadStrings(configElement, "Env") : []`.
5. `OciRegistryClient.ReadTagNamesAsync`: the `tags` lookup and loop become
   `JsonStringListReader.ReadStrings(jsonDocument.RootElement, "tags")` filtered by `RegistryReferenceValidator.IsValidTag`
   into `tagNames` (fact 9: no tag result changes). A page root that is not an object still throws, as today.

No new log event and no user-visible output.

Early draft PR: no — the change is exercised by unit tests alone, no CI-only behavior.

## Options considered

1. **Leave the item out through one shared reader for the Engine and both registry string lists (chosen)** — the
   issue asks to decide as 0071 did; one rule in one place; record 0072 answers 0029's option 4.
2. **Keep failing the call, as 0029 states** — the issue names it; loses every readable value for an input no real
   registry sends (record 0072).
3. **Only `Env`, the OCI tags kept failing under 0029** — two rules for two string lists of one client (record 0072).
4. **A kind filter in each client, the Engine's reader kept private** — the same filter in several places, which the
   duplication condition and a one-copy fix punish (record 0072).
5. **Read the list as empty when any item is not a string** — rejected in 0071, same reason.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Infrastructure/JsonStringListReader.cs` | new shared reader |
| DockerUpdateGuard | `Docker/DockerInstanceClient.cs` | `ReadStringArray` deleted, call sites use the reader |
| DockerUpdateGuard | `Images/OciRegistryClient.cs` | `TryReadEnvironmentVariables` and `ReadTagNamesAsync` use the reader |
| DockerUpdateGuard | `DockerHub/DockerHubClient.cs` | `Env` read of `ExtractImageConfigurationAsync` uses the reader |

## Signatures (for the Dev's skeleton)

- `internal static class JsonStringListReader`
- `public static string[] ReadStrings(JsonElement element, string propertyName)` — two parameters, both documented;
  wrapped in a `#region Methods`.

Deleted: `DockerInstanceClient.ReadStringArray(JsonElement element, string propertyName)` is removed (private; its
callers are rewritten in the skeleton since the reader's body is the moved code).

## Test files

- `src/Tests/DockerUpdateGuard.Tests/JsonStringListReaderTests.cs` (new, Tester)
- `src/Tests/DockerUpdateGuard.Tests/OciRegistryClientTests.cs` (Tester: the two tests pinning `unexpected error` at
  `:2541` and `:2566` are replaced by the AC5 and AC1 only-non-string tests; their old `[TestCategory("AC4")]` belonged
  to an earlier plan and goes with them)
- `src/Tests/DockerUpdateGuard.Tests/DockerHubClientTests.cs` (Tester)
- the shared sample constant: `src/Tests/DockerUpdateGuard.Tests/Data/ImageConfigurationSamples.cs` (new, Tester)

Existing test code that calls a changed signature: none (only private members change). Existing tests that feed an
`Env` or a `tags` list hold string items only and stay unchanged.

Files no unit test can cover: none.

## Areas

- `docs/areas/registries.md` (+70 words, -10 words):
  - *Image configuration* bullet, after the label rule: an environment variable that is not a JSON string (a number,
    `true`/`false`, `null`, an object, an array) is left out and the other variables are still read, linking 0072.
  - The tag-grammar bullet (`:106–108`): a `tags/list` item that is not a JSON string is skipped the same way (not
    listed, inspected or counted).
  - *Limits and errors* (`:283`): `unexpected error` (anything else, such as a JSON value of an unexpected kind as the
    root or an item of a list other than the string lists of 0072), adding the 0072 link beside 0029's.

## Documentation updates

- `docs/areas/registries.md` as in *Areas* (Dev, once green).
- `.squad/project.md (+1 words)` (Dev reports the exact text, the orchestrator writes it): in *Security areas*, line
  *Registry and Docker Scout calls*, insert `` `Infrastructure/JsonStringListReader.cs`, `` directly after
  `` `Infrastructure/RemoteJsonDocument.cs`, ``.
- `docs/ARCHITECTURE.md`: none — the sweep found no enumeration of the parsing helpers the change extends, and no
  guarantee or flow changes.
- `docs/areas/docker-instances.md`, `docs/areas/integration-failures.md`, `docs/areas/base-images.md`: none — their
  statements hold unchanged.
- No changelog file; the PR carries the `bug` release-notes label (orchestrator).

## Architecture check

The fixed-failure-reason guarantee (records 0009, 0029) is untouched: the change removes paths to `unexpected error`
for items of two string lists and adds none; every other error still answers *failed*. Remote text keeps passing
`ResponseBodyExcerpt.ReplaceControlCharacters`.

## Security considerations

- [x] No limits: the reader adds none; the bodies stay bounded by `RemoteJsonDocument` as today, and the tag count
  limit still applies to valid tags only.
- [x] Exceptions reaching a user-visible reason: none new. The `InvalidOperationException` of `GetString` on an
  `Env` or `tags` item can no longer occur; a lone surrogate still gives `invalid response` (0019); a non-object blob
  root or manifest `config` and a Docker Hub listing item that is not an object still give `unexpected error`
  (fact 10, follow-up).

## Decision records

- `docs/decisions/0072-a-registry-string-list-item-that-is-not-a-json-string-is-left-out.md` (Proposed; index row
  added); amends released 0029 in part (*Supersedes* line), 0029 stays unedited as the records README requires for an
  amendment. `docs/decisions/0071-…` (unreleased) edited in place: its last consequence points to 0072.

## Challenge

- **Major 1 — 0072 reverses released 0029 without naming it.** Accepted. 0072's *Supersedes* line now names 0029 as
  amended in part (its list-item consequence, for the two string lists), its *Context* quotes 0029's consequence and
  option 4, and option 1 answers it: the kind check sits in one reader, not at 25 accessors, and a body of another
  shape (a root or `config` that is not an object still throws; a list that is not an array reads as today) is handled
  as before, so it does not read as an empty
  success. No 0029→0072 pointer: the README forbids any edit of a released record that is only amended. The
  `registries.md:283` sentence is in *Areas*.
- **Major 2 — the OCI tag listing has the same defect.** Accepted, option (a): AC5, Approach step 5, fact 9, the two
  tag tests, the replaced pinning test, 0072 (title and decision now cover both lists; file renamed to
  `0072-a-registry-string-list-item-that-is-not-a-json-string-is-left-out.md`) and the tag-grammar bullet of
  `registries.md`.
- **Minor 1 — latest tag is `v1.3.10`.** Accepted: fact 8 corrected.
- **Minor 2 — a lone surrogate stays `invalid response`.** Accepted: a 0072 consequence, Approach step 1 and the
  security considerations say so.

## Security review

- **Note (fix now): list the reader under *Registry and Docker Scout calls* in `.squad/project.md`.** Taken: under
  *Documentation updates*, inserted after `Infrastructure/RemoteJsonDocument.cs`.

## Out of scope / follow-ups

- Follow-up issue (orchestrator creates it): **"[Registries] A registry answer root, manifest `config` or Docker Hub
  listing item that is not a JSON object fails the call with unexpected error"** — body: `OciRegistryClient` (`:452`,
  `:474`, `:819`) and `DockerHubClient` (`:610`, `:673`, `:719`, `:729`) call `TryGetProperty` on the blob root or the
  manifest's `config` without checking it is a JSON object, and `DockerHubClient.ParseTag` and `ParseRepository`
  (`:193`, `:270`) do so on each item of a listing page, so a JSON array, string or number there throws
  `InvalidOperationException` and the call answers *failed* with `unexpected error` (record 0029). Decide whether such
  an answer is *failed* with a fixed reason (`invalid response`), read as empty, or the item left out, and cover it
  with tests. Found while planning #578.