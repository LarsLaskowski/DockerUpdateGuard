# Plan: A registry answer, manifest `config` or listing item that is not a JSON object

Source: Issue #581
Tier: standard — changes how the registry clients read untrusted JSON (a fixed failure reason, skipped items), creating or removing no security control.
Security areas touched: Registry and Docker Scout calls (untrusted JSON: `Infrastructure/RemoteJsonDocument.cs`, `DockerHub/DockerHubClient.cs`, `Images/OciRegistryClient.cs`, `Images/Helper/ManifestPlatformSelector.cs`); Failure messages and remote text (which fixed reason these answers carry; the new refusal's fixed message reaches the log)

## Problem / root cause

`JsonElement.TryGetProperty` throws `InvalidOperationException` when the element is not an object. The registry
clients call it, directly or through their private `TryGetString`, on values they never check:

- the root of every answer (14 parses: `OciRegistryClient.cs:691, 785, 999, 1292`; `DockerHubClient.cs:560, 602,
  671, 717, 1011, 1100, 1180, 1252, 1343, 1419`);
- a manifest's `config` (`OciRegistryClient.cs:800–802`, `DockerHubClient.cs:610–613, 673–676`);
- each Docker Hub listing item (`ParseTag`, `DockerHubClient.cs:193`, from `AppendTagPage:467`; `ParseRepository:268`
  from `AppendRepositoryPage:512`);
- related, not named by the issue: each image index entry and its `platform` (`ManifestPlatformSelector.cs:41–44,
  87–92`), used by both clients.

The client wrappers (`ExecuteAsync`) map every exception but `JsonException` (→ `invalid response`) to `unexpected
error` (`FailureReason.cs:71–83`), so the call answers *failed* with `unexpected error`, and one unreadable listing item
fails the whole listing.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | `TryGetProperty` on a non-object throws `InvalidOperationException` | .NET API reference of `JsonElement.TryGetProperty` (Exceptions: "This value's ValueKind is not Object"); `DockerHubClientTests.cs:3318–3333` pins `unexpected error` for a `[]` tag page | confirmed |
| 2 | Wrappers map `JsonException` to `invalid response`, other errors to `unexpected error`, with one warning (2100 OCI, 3213 Docker Hub) | `FailureReason.cs:71–83`; `OciRegistryClient.cs:1073–1093`; `DockerHubClient.cs` `ExecuteAsync` | confirmed |
| 3 | Issue's OCI lines `:452, :474, :819` | Line numbers shifted by #582; root accessors now at 440/452/468 (blob), 693 (tags page through `JsonStringListReader`), 800–803 (manifest), 825 (index), 1001–1012 (token). The blob's own `config` is already kind-checked (453, 469) | confirmed |
| 4 | Issue's Docker Hub lines `:610, :673, :719, :729` | More sites than named: 610/673 manifest root and unchecked `config`; 632 index root; 719–730 blob root (`config` checked at 720/724); further roots 562, 1013, 1103–1107, 1183–1185, 1254, 1345–1349, 1422–1424 | confirmed |
| 5 | `ParseTag`/`ParseRepository` read each item unchecked; platform images are already skipped when not objects | `DockerHubClient.cs:193, 268, 239` | confirmed |
| 6 | Index entries and `platform` are read unchecked; 0062 states a failure, a test pins it | `ManifestPlatformSelector.cs:41–44, 87`; `OciRegistryClientTests.cs:2676` (`…NullPlatformReturnsFailedAsync`) | confirmed |
| 7 | All 14 registry parses use `RemoteJsonDocument.ParseAsync`; the Docker Engine uses it for array roots | grep `RemoteJsonDocument.`; `DockerInstanceClient.cs:926, 958, 1137` | confirmed |
| 8 | Every registry answer read is a JSON object | real samples `NginxTagRecordJson` (`DockerHubClientTests.cs:56`), `BuildKitIndex` (`ManifestPlatformSelectorTests.cs:18`), `OciExampleConfiguration`; OCI image-spec v1.1.0 `manifest.md` example (fetched) | confirmed |
| 9 | Docker Hub image-configuration sub-steps and the login run inside the calling wrapper | `DockerHubClient.cs:1490–1519`; `SendGetAsync:761` → `ApplyAuthenticationAsync` → `RequestAccessTokenAsync` | confirmed |
| 10 | The OCI publication-time blob read is wrapped; a failure leaves the time unknown | `OciRegistryClient.cs:1305–1321` | confirmed |
| 11 | Discovery drops blank repositories and disables images no longer listed | `DockerHubAccountImageDiscoveryService.cs:136, 157` | confirmed |
| 12 | No string list or label read is affected | `JsonStringListReader` and `ImageConfigurationLabelReader:23` check kinds; after this change no unchecked `TryGetProperty` remains in the two clients and the selector (grep of `TryGetProperty`/`EnumerateArray`) | confirmed |

## Acceptance criteria

`<reference>` is `ImageReference.FullReference`; "non-object" means each of an array, a string, a number, `true`,
`false` and `null`.

- AC1: `RemoteJsonDocument.ParseObjectAsync` returns the document for an object root; for a non-object root it throws
  `JsonException` with the message `The remote response is not a JSON object` and no inner exception; a body with a
  string that does not decode is refused as by `ParseAsync` (inner `InvalidOperationException`). `ParseAsync` is
  unchanged.
- AC2: OCI: a non-object root of a tag listing page, a manifest or image index, an image configuration blob or a bearer
  token answer fails the call with `Tag lookup failed for '<registry>/<repository>': invalid response`, `Registry tag
  lookup failed for '<reference>': invalid response` or `Registry image configuration lookup failed for '<reference>':
  invalid response`, with exactly one warning (event 2100) carrying the exception; in a listing, a tag whose manifest
  is such an answer is listed by name only.
- AC3: OCI: a non-object configuration blob read for a tag's publication time leaves the time unknown; the tag lookup
  succeeds with its digest; one warning (2100).
- AC4: Docker Hub: a non-object root of a tag listing page, repository listing page, tag record, repository record,
  current-user answer or login answer, or in the image configuration lookup of the registry token answer, the
  manifest, an index's platform manifest or the configuration blob, fails the call with `<call message>: invalid
  response` — `Tag lookup failed for '<repository>'`, `Docker Hub repository listing failed for '<account>'`, `Tag
  metadata lookup failed for '<reference>'`, `Repository metadata lookup failed for '<repository>'`, `Docker Hub
  current user lookup failed`, `Image configuration lookup failed for '<reference>'` — with exactly one warning (3213)
  carrying the exception.
- AC5: A manifest whose `config` is non-object names no configuration blob: the OCI image configuration lookup answers
  *not found* `Registry image '<reference>' did not expose a config digest`; the OCI tag lookup succeeds with its
  digest and no publication time; the Docker Hub image configuration lookup (image manifest, and platform manifest of
  an index) answers *not found* `Config blob digest could not be resolved for '<reference>'` — each without a blob
  request and without a warning.
- AC6: A non-object item of a Docker Hub tag or repository listing page is left out without a log entry; the other
  items are read as before and the listing succeeds.
- AC7: A non-object image index entry is skipped, and a non-object `platform` reads as no platform (the selection of
  the same entry without `platform`), in both clients; an OCI image configuration lookup over such an index succeeds
  with the chosen entry's configuration, without a warning.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `RemoteJsonDocumentParseObjectAsyncWhenRootIsAnObjectReturnsDocumentAsync`, `RemoteJsonDocumentParseObjectAsyncWhenRootIsNoObjectThrowsJsonExceptionAsync` (`[]`, `["x"]`, `"x"`, `7`, `1.5`, `true`, `false`, `null`), `RemoteJsonDocumentParseObjectAsyncWhenAStringDoesNotDecodeThrowsJsonExceptionAsync` | `RemoteJsonDocumentTests.cs` |
| AC2 | `OciRegistryClientGetTagsAsyncWhenTagPageIsNoObjectReturnsInvalidResponseAsync`, `OciRegistryClientGetTagAsyncWhenManifestIsNoObjectReturnsInvalidResponseAsync` (both manifest and both index media types), `OciRegistryClientGetImageConfigurationAsyncWhenConfigurationBlobIsNoObjectReturnsInvalidResponseAsync`, `OciRegistryClientGetTagAsyncWhenTokenAnswerIsNoObjectReturnsInvalidResponseAsync`, `OciRegistryClientGetTagsAsyncWhenInspectedManifestIsNoObjectListsTagByNameAsync` | `OciRegistryClientTests.cs` |
| AC3 | `OciRegistryClientGetTagAsyncWhenConfigurationBlobIsNoObjectLeavesPublicationTimeUnknownAsync` | `OciRegistryClientPublicationTimeTests.cs` |
| AC4 | `DockerHubClientGetTagsAsyncWhenTagPageIsNoObjectReturnsInvalidResponseAsync` (the adapted `…ArrayBodyReturnsUnexpectedErrorAsync`), `DockerHubClientGetRepositoriesAsyncWhenRepositoryPageIsNoObjectReturnsInvalidResponseAsync`, `DockerHubClientGetTagAsyncWhenTagRecordIsNoObjectReturnsInvalidResponseAsync`, `DockerHubClientGetRepositoryAsyncWhenRepositoryRecordIsNoObjectReturnsInvalidResponseAsync`, `DockerHubClientGetCurrentUserAsyncWhenUserAnswerIsNoObjectReturnsInvalidResponseAsync`, `DockerHubClientGetTagAsyncWhenLoginAnswerIsNoObjectReturnsInvalidResponseAsync`, `DockerHubClientGetImageConfigurationAsyncWhenRegistryAnswerIsNoObjectReturnsInvalidResponseAsync` (one row per answer of the four) | `DockerHubClientTests.cs` |
| AC5 | `OciRegistryClientGetImageConfigurationAsyncWhenManifestConfigIsNoObjectReturnsNotFoundAsync`; `OciRegistryClientGetTagAsyncWhenManifestConfigIsNoObjectLeavesPublicationTimeUnknownAsync`; `DockerHubClientGetImageConfigurationAsyncWhenManifestConfigIsNoObjectReturnsNotFoundAsync` (image manifest and platform manifest rows) | `OciRegistryClientTests.cs`; `OciRegistryClientPublicationTimeTests.cs`; `DockerHubClientTests.cs` |
| AC6 | `DockerHubClientGetTagsAsyncWhenTagItemIsNoObjectLeavesItOutAsync`, `DockerHubClientGetRepositoriesAsyncWhenRepositoryItemIsNoObjectLeavesItOutAsync` | `DockerHubClientTests.cs` |
| AC7 | `ManifestPlatformSelectorSelectManifestDigestEntryIsNoObjectIsSkipped`, `ManifestPlatformSelectorSelectManifestDigestPlatformIsNoObjectReadsAsNoPlatform`; `OciRegistryClientGetImageConfigurationAsyncWhenIndexEntryIsNoObjectSkipsItAsync` | `ManifestPlatformSelectorTests.cs`; `OciRegistryClientTests.cs` |

Client tests take at least `[]`, `"x"`, `7` and `null` as rows; AC1 covers every kind. Samples the tests read:
`NginxTagRecordJson` (real Docker Hub tag record) as the readable item of AC6's tag page; `BuildKitIndex` (real
`ghcr.io` index) with a non-object entry inserted for AC7; `OciExampleConfiguration` for the blobs; a new
`ImageManifestSamples.OciExampleManifest`, the OCI image-spec v1.1.0 `manifest.md` example (no private values) with
the placeholder `CONFIG` for the `config` value, for AC5. No real repository listing sample exists; the repository
reader is unchanged and only the item kind is new, so AC6's readable repository item stays the minimal object of the
existing pagination tests. The non-object kinds come from the JSON grammar (RFC 8259 §3), not from a sample. AC7's
`platform` test asserts the digest of an entry with a non-object `platform` before a `windows` entry, which a skip would
not return.

## Approach

1. `RemoteJsonDocument.ParseObjectAsync` calls `ParseAsync`; when the root's kind is not `Object` it disposes the
   document and throws `new JsonException(NotAnObjectMessage)` (private constant, the AC1 text). The wrappers already
   answer it as `invalid response` and log it, so no client code maps anything.
2. The 14 registry parses (*Problem*) call `ParseObjectAsync`; `DockerInstanceClient` keeps `ParseAsync`.
3. `config`: the OCI manifest reads the digest only when `config` is an object (`OciRegistryClient.cs:800`); the
   Docker Hub image and platform manifest sites share one new private static `ReadConfigDigest(JsonElement root)` in
   `DockerHubClient` with the same check.
4. `AppendTagPage` and `AppendRepositoryPage` `continue` on an item that is not an object, before parsing it.
5. `ManifestPlatformSelector`: an entry that is not an object is skipped before its digest is read; `ReadPlatform`
   answers `(null, null)` when `platform` is not an object.

No new log entry, message text or failure reason. The now redundant root checks (`OciRegistryClient.cs:415`,
`DockerHubClient.cs:230`) stay.

Early draft PR: no

## Options considered

The record's options:
[0073](../../docs/decisions/0073-a-registry-answer-that-is-not-a-json-object-is-an-invalid-response-and-an-entry-that-is-not-one-is-left-out.md).
In short: a check at each of the 14 sites (lost: duplication, no shared refusal); a non-object root read as empty
(0029 option 4: an empty success); mapping `InvalidOperationException` (0019/0029: also runtime misuse); a new failure
reason (no gain over `invalid response`); `config`/`platform` failing instead of absent (a second rule for a mistyped
field); failing at a non-object item or keeping 0062's index rule (discards readable items, two rules in one answer);
the check in `ParseAsync` for every body (the Engine's arrays).

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Infrastructure/RemoteJsonDocument.cs` | `ParseObjectAsync` |
| DockerUpdateGuard | `Images/OciRegistryClient.cs` | 4 parses, `config` check |
| DockerUpdateGuard | `DockerHub/DockerHubClient.cs` | 10 parses, `ReadConfigDigest`, item skips |
| DockerUpdateGuard | `Images/Helper/ManifestPlatformSelector.cs` | entry and `platform` checks |

## Signatures (for the Dev's skeleton)

- `public static async Task<JsonDocument> ParseObjectAsync(Stream stream, CancellationToken cancellationToken)` on
  `internal static class RemoteJsonDocument`, region `Static methods`.

The private `ReadConfigDigest` is described in *Approach*. Nothing else changes signature.

## Test files

`RemoteJsonDocumentTests.cs`, `OciRegistryClientTests.cs`, `OciRegistryClientPublicationTimeTests.cs`,
`DockerHubClientTests.cs`, `ManifestPlatformSelectorTests.cs` under `src/Tests/DockerUpdateGuard.Tests/`, and the new
sample `src/Tests/DockerUpdateGuard.Tests/Data/ImageManifestSamples.cs` (Tester).

Existing tests: `DockerHubClientGetTagsAsyncArrayBodyReturnsUnexpectedErrorAsync` becomes AC4's tag page test and
`OciRegistryClientGetImageConfigurationAsyncNullPlatformReturnsFailedAsync` is deleted (its expectation is the
defect; AC7 replaces it) — both Tester. No other test answers a registry request with a non-object root (grep of the
two clients' test files); one that step 6 finds is adapted by the Tester. No changed signature has call sites.

Files no unit test can cover: none.

## Areas

- `docs/areas/registries.md` (+120 words; 4465 now): *What can be read* — the publication-time blob list adds "or a
  body that is not a JSON object"; *Image configuration* — a non-object `config` names no configuration blob, a
  non-object index entry is skipped and a non-object `platform` reads as no platform (replacing nothing: 0062's failure
  was never in the area); *Tag listing* and *Docker Hub account discovery* — a non-object Docker Hub item is left out
  without a log entry, and a left-out repository counts as not listed; *Limits and errors* — `invalid response` adds
  "a body whose root is not a JSON object", the `unexpected error` example of a non-object root or list item is
  dropped, and 0073 joins the reasons' links and *Related decisions*.
- `docs/areas/integration-failures.md` (+15 words): *Fixed failure reasons* — `invalid response` also covers a registry
  answer whose root is not a JSON object.
- `docs/areas/telemetry.md` (+20 words): the JSON parse failure entry — the refusal of a registry answer that is not a
  JSON object carries the fixed message `The remote response is not a JSON object` and no inner exception.

## Documentation updates

The three area documents above (Dev, after the code is green, against it). Swept without change: `docs/ARCHITECTURE.md`
(its `ExternalJson`/`RemoteJsonDocument` sentence at 515 stays true; no client table entry changes),
`docs/areas/docker-instances.md` (Engine rules unchanged), `docs/areas/base-images.md:22`, `README.md`,
`.squad/project.md` (`RemoteJsonDocument.cs` is already listed). No changelog file; the release-notes label is the
orchestrator's.

## Architecture check

The guarantee of fixed reasons holds: these answers move from one fixed reason to another, and the new exception's
message is fixed text that reaches only the log. Layering and the integration surface are unchanged.

## Security considerations

- [x] No limits.
- [x] The `JsonException` of `ParseObjectAsync` reaches results only as `invalid response`; its message `The remote
  response is not a JSON object` is logged with the warning. No other exception reaches a message.

## Decision records

- `docs/decisions/0073-a-registry-answer-that-is-not-a-json-object-is-an-invalid-response-and-an-entry-that-is-not-one-is-left-out.md`
  (Proposed; amends released 0029 in part). Unreleased 0062 and 0072 edited in place to point to it.

## Out of scope / follow-ups

- Proposed issue: "[Docker] A Docker Engine stats or inspect body that is not a JSON object reads `unexpected error`" —
  body: `docs/areas/docker-instances.md:167–171` answers such a body `unexpected error` while registries answer
  `invalid response` since #581; decide whether the Engine follows (`RemoteJsonDocument.ParseObjectAsync` exists).

## Challenge notes

### Devil's Advocate, plan mode: `specs/issue-581/plan.md`

The plan holds. I checked its claims in the code and none is refuted:

- **The 14 parses.** All registry answers go through `RemoteJsonDocument.ParseAsync`: `OciRegistryClient.cs` 691, 785, 999, 1292 and `DockerHubClient.cs` 560, 602, 671, 717, 1011, 1100, 1180, 1252, 1343, 1419. The Docker Engine calls in `DockerInstanceClient.cs` stay on `ParseAsync`.
- **Unchecked sites.**
  - The manifest `config` is read without a kind check at `OciRegistryClient.cs:800`, `DockerHubClient.cs:610` and `DockerHubClient.cs:673`.
  - `AppendTagPage:467` and `AppendRepositoryPage:512` read listing items unchecked, as does `ManifestPlatformSelector.cs:41–44, 87–92`.
- **Mapping.** `FailureReason.cs` maps `JsonException` to `invalid response`. A new `JsonException` carries no `ReportableException`, so the message stays fixed.
- **One warning per call.**
  - The OCI wrapper `ExecuteAsync` is called only at 1314, 1352, 1417 and 1434.
  - For Docker Hub, the token, manifest, platform-manifest and blob steps all run inside the single `ExecuteAsync` of `GetImageConfigurationAsync` (lines 1490–1517). A thrown exception adds no other log entry.
- **Absent `config`.** A null `ConfigDigest` gives *not found* and sends no blob request, through `OciRegistryClient.cs:1238–1240`, `ReadConfigurationPublishedAtUtcAsync:1309` and `DockerHubClient.cs:1503–1505`.
- **Tests to change.** Only two existing tests pin the defect: `DockerHubClientTests.cs:3313–3332` and `OciRegistryClientTests.cs:2672–2690`. The plan names both.
- **Sibling paths are already safe.** The other JSON readers check the root kind already: `DockerHubAccessTokenCache.cs:226`, `DockerScoutVulnerabilityProvider.cs:302`, and the token expiry check at `OciRegistryClient.cs:415`. Decision record 0073 is in the index, and 0029 is amended under *Supersedes* without being edited, as the record rules require.

### Objections

1. **minor: AC7 `platform` test (Tester).** In `ManifestPlatformSelectorSelectManifestDigestPlatformIsNoObjectReadsAsNoPlatform`, call `SelectManifestDigest` with no requested platform (`null, null`). Otherwise give the `windows` entry an architecture different from the requested one.
   - Why: if the requested architecture matches the `windows` entry, `architectureDigest` picks the `windows` entry (`ManifestPlatformSelector.cs:57–66`). The test then fails on a correct build and cannot tell skipping from no-platform.
   - With `null, null`, `IsSame` is false for every entry, so the result is `firstDigest`. That is the non-object-`platform` entry when it comes first, and the `windows` entry when it is skipped.

2. **minor: shared sample (Tester).** `BuildKitIndex` is a `private const` of `ManifestPlatformSelectorTests.cs:17`, so `OciRegistryClientTests` cannot read it.
   - Move it into the new `src/Tests/DockerUpdateGuard.Tests/Data/ImageManifestSamples.cs`, keeping its real-sample summary.
   - Have both `ManifestPlatformSelectorTests` and `OciRegistryClientGetImageConfigurationAsyncWhenIndexEntryIsNoObjectSkipsItAsync` use it from there. Do not copy it.
   - Why: the plan's AC7 OCI test needs this sample, and a second copy would drift from the first.
