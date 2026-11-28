# Plan: A Docker Engine stats or image inspect body that is not a JSON object reads `invalid response`

Source: Issue #583
Tier: standard — the fixed failure reason of two Engine answers changes (a behavior change in logs and results), and no security control is created, changed or removed.
Security areas touched: none

## Problem / root cause

`DockerInstanceClient` parses the stats body (`ReadResourceSampleAsync`, `src/DockerUpdateGuard/Docker/DockerInstanceClient.cs:499`)
and the image inspect answer (`ReadImageInspectAsync`, line 869) with `RemoteJsonDocument.ParseAsync`, which accepts
any JSON root. A root that is not an object reaches `JsonElement.TryGetProperty` (`TryGetString` in
`ParseResourceSample`, line 476; `ParseImageInspect`, line 770), which throws `InvalidOperationException`;
`FailureReason.FromException` maps that to `unexpected error`. The registry clients use
`RemoteJsonDocument.ParseObjectAsync` since #584, which throws `JsonException` for such a root, mapped to
`invalid response`. The Docker Engine client follows for these two object answers
([0074](../../docs/decisions/0074-a-docker-engine-stats-or-image-inspect-answer-that-is-not-a-json-object-is-an-invalid-response.md)).

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The area document answers a non-object stats body with `unexpected error` | `docs/areas/docker-instances.md:170-171` | confirmed |
| 2 | `RemoteJsonDocument.ParseObjectAsync` exists, calls `ParseAsync` and throws `JsonException("The remote response is not a JSON object")` for any other root kind | `src/DockerUpdateGuard/Infrastructure/RemoteJsonDocument.cs:56-68`; `RemoteJsonDocumentTests.cs:166` covers `[]`, `["x"]`, `"x"`, `7`, `1.5`, `true`, `false`, `null` | confirmed |
| 3 | `FailureReason.FromException` maps `JsonException` to `invalid response` and anything not listed (so `InvalidOperationException`) to `unexpected error` | `Infrastructure/FailureReason.cs`, `FromException` | confirmed |
| 4 | A non-object stats root throws `InvalidOperationException` in `ParseResourceSample`: `TryGetString(statsElement, "read")` guards only `Undefined`, then calls `TryGetProperty` | `DockerInstanceClient.cs:474-476`, `TryGetString` at 552-565 | confirmed |
| 5 | A non-object inspect root throws in `ParseImageInspect` (`element.TryGetProperty("Config", …)` unguarded) | `DockerInstanceClient.cs:765-770` | confirmed |
| 6 | The stats failure is caught per container in `TryReadContainerSampleAsync` and logged as warning 3111 with `FailureReason.FromException(...)` and the exception; the container is left out | `DockerInstanceClient.cs:1105-1117` | confirmed |
| 7 | The inspect failure escapes `ReadImageInspectAsync` (it catches only `OperationCanceledException`) and is caught by `InspectImageAsync` (result `Docker image inspect failed for '<instance>': <reason>`, line 1341-1346) and by `GetRepositoryDigestsAsync` in discovery (warning 3112 with the reason, line 1052-1060) | `DockerInstanceClient.cs` | confirmed |
| 8 | The only production caller of `InspectImageAsync` outside the client drops the message and uses only the status | `Images/RuntimeContainerScanOrchestrator.cs:1516-1523` | confirmed |
| 9 | The host info (`GetHostMemoryTotalAsync`, line 1423) reads a non-object root as `MemTotal` 0, succeeded, through `FindNestedProperty`'s object guard; record 0068 (option 4) rejected failing it | `DockerInstanceClient.cs:745-756`; `DockerInstanceClientStatsValuesTests.cs:235` (`[]`, `"x"`) | confirmed |
| 10 | The container list (lines 1218, 1285) and the image history (line 922) are arrays: `EnumerateArray` on another root throws `InvalidOperationException`, `unexpected error`; 0069 keeps that ("A root that is not a JSON array keeps failing the call") | `DockerInstanceClient.cs:954-958, 926, 1137`; `DockerInstanceClientListItemsTests.cs:495` | confirmed |
| 11 | Records 0068, 0069, 0073 are unreleased, 0026 is released (v1.3.9) | `git ls-remote --tags origin` (latest v1.3.10); `git tag --contains` of each record's adding commit | confirmed |
| 12 | The `JsonException` of `ParseObjectAsync` carries a fixed message and no remote text, so the logged exception of warnings 3111/3112 holds no Engine content (as the `InvalidOperationException` before) | `RemoteJsonDocument.cs:20` | confirmed |

Related defect found on the way: fact 10 — a container list or image history root that is not an array reads
`unexpected error` too. Out of scope (issue text, 0069); proposed as a follow-up below.

## Acceptance criteria

- AC1: A stats body that is valid JSON whose root is not an object (`[]`, `"text"`, `7`, `true`, `null`) leaves only
  that container out of the round; warning 3111 is logged once for it with the reason `invalid response` and the
  exception (`Docker container web-2 (c2) of Production was left out of resource sampling: invalid response`), and
  the other containers are still sampled. The decision path is `TryReadContainerSampleAsync`'s `catch (Exception)`
  → `FailureReason.FromException`.
- AC2: `InspectImageAsync` with an inspect answer whose root is not an object (`[]`, `"text"`, `7`, `true`, `null`)
  returns *failed* with the message exactly `Docker image inspect failed for 'Production': invalid response`
  (path: `InspectImageAsync`'s `catch (Exception)`).
- AC3: In discovery, an image inspect answer whose root is not an object leaves discovery *succeeded*, logs warning
  3112 once with the reason `invalid response` and the exception
  (`Docker image sha256:bad of Production could not be inspected; its containers are discovered without a digest: invalid response`),
  and logs no discovery failure (3104) (path: `GetRepositoryDigestsAsync`'s `catch (Exception)`).
- AC4: Unchanged: a host info answer whose root is not an object still succeeds with 0 and logs no failure; an image
  history whose root is not an array still fails with `Docker image history failed for 'Production': unexpected error`.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `DockerInstanceClientCollectContainerResourceUsageAsyncWhenStatsBodyIsNoObjectLogsInvalidResponseAsync` (new; DataRows `[]`, `"text"`, `7`, `true`, `null`; asserts the 3111 message, its exception, and that `c1` and `c3` are sampled); adapted: DataRow `WrongShape` of `DockerInstanceClientCollectContainerResourceUsageAsyncWhenOneStatsRequestFailsLogsSkippedContainerAsync` expects `invalid response` | `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientListItemsTests.cs`; `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientTests.cs` |
| AC2 | `DockerInstanceClientInspectImageAsyncWhenBodyIsNoObjectReturnsInvalidResponseAsync` (renamed from `…ReturnsUnexpectedErrorAsync`, DataRows `true` and `null` added, expected message `… invalid response`, category `AC2`) | `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientListItemsTests.cs` |
| AC3 | adapted: DataRow `RootNotObject` of `DockerInstanceClientDiscoverContainersAsyncWhenImageInspectThrowsLogsSkippedImageAsync` expects `invalid response` | `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientTests.cs` |
| AC4 | existing, unchanged: `DockerInstanceClientGetHostMemoryTotalAsyncWhenMemTotalIsUnreadableReturnsZeroAsync` (`[]`, `"x"`), `DockerInstanceClientGetImageHistoryAsyncWhenBodyIsNoArrayReturnsUnexpectedErrorAsync` | `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientStatsValuesTests.cs`; `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientListItemsTests.cs` |

The AC1 test needs a stats answer per body: the Tester builds it with `DelegateHttpMessageHandler` (container list
of three containers, `c2`'s stats answer the DataRow body) or adds an optional body parameter to
`ResourceSamplingEngineHandlerFactory`; either is the Tester's choice. The AC1 and AC3 tests and the adapted AC2 test
fail on the unfixed head (they read `unexpected error` today).

## Approach

Two call sites in `DockerInstanceClient.cs`, nothing else in production code:

1. `ReadResourceSampleAsync` (line 499): `RemoteJsonDocument.ParseAsync` → `RemoteJsonDocument.ParseObjectAsync`.
2. `ReadImageInspectAsync` (line 869): the same replacement.

The existing handlers then answer `invalid response` (facts 6, 7). The container list (lines 1218, 1285), the image
history (line 922) and the host info (line 1423) keep `ParseAsync` (facts 9, 10). No new output and no new layout:
the warning and result texts are the existing ones with a different fixed reason. No resource bound changes.

Early draft PR: no

## Options considered

1. **`ParseObjectAsync` at the stats and inspect call sites (chosen)** — the rule and the helper of 0073; one line per site.
2. **Keep `unexpected error`** (the issue's "decide whether") — two reasons for one malformed answer depending on the server kind.
3. **Also the host info** — rejected by 0068, option 4: the collector takes a failed and a zero host memory alike.
4. **Also refuse a non-array container list or history root (a new `ParseArrayAsync`)** — the issue keeps arrays on `ParseAsync`; the same defect for arrays is a follow-up (below), not this change.
5. **Map `InvalidOperationException` to `invalid response`** — rejected by 0019 and 0029: the runtime reports misuse with the same type.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Docker/DockerInstanceClient.cs` | two parse calls use `ParseObjectAsync`; XML doc of `ReadImageInspectAsync`/`ReadResourceSampleAsync` unchanged |
| DockerUpdateGuard.Tests | `DockerInstanceClientListItemsTests.cs`, `DockerInstanceClientTests.cs` | see *Tests per criterion* |

## Signatures (for the Dev's skeleton)

None: no new or changed member. No skeleton is needed beyond the two-line production change.

## Test files

- `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientListItemsTests.cs` (one new test, one renamed and adapted) — Tester
- `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientTests.cs` (two DataRows adapted) — Tester

Existing test code that calls a changed signature: none. The doc comment of `ResourceSamplingEngineHandlerFactory`'s
`WrongShape` kind stays true. Files no unit test can cover: none.

## Areas

- `docs/areas/docker-instances.md (+15 words)` — 3367 words now. *Resource statistics* (lines 170-171): the reason
  list reads `invalid response` for a body that is not valid JSON, has a string that does not decode or is not a JSON
  object, and drops the `unexpected error` clause. *Container discovery* (lines 108-112) already lists a non-object
  inspect body among failed inspects; its reason list stays (other errors still read `unexpected error`). *Related
  decisions*: add 0074 after 0070.
- `docs/areas/integration-failures.md (+6 words)` — 2458 words now. *Fixed failure reasons* (line 34): `invalid
  response` covers "a registry answer, or a Docker Engine stats or image inspect answer, whose root is not a JSON object".

## Documentation updates

Dev, once the code is green, against it:

- `docs/areas/docker-instances.md` and `docs/areas/integration-failures.md` as *Areas* says.
- Sweep done: `docs/ARCHITECTURE.md` and `README.md` name no failure reason of these answers; the other area hits
  for `unexpected error` (`base-images.md`, `scan-engine.md`, `container-actions.md`, `registries.md`) are not about
  the Engine's stats or inspect bodies. No changelog file exists; the PR carries the `bug` release-notes label
  (`docs/CONTRIBUTING.md`).

## Architecture check

No guarantee of `docs/ARCHITECTURE.md` or `.squad/project.md` is touched: failure reasons stay fixed texts
(0009), a failed stats request still drops only its container (0026), a failed inspect still only empties that
image's digest. No flow changes, so no `ARCHITECTURE.md` update.

## Security considerations

- [x] No limits: parsing and its size bound are unchanged.
- [x] Exceptions that can reach a user-visible reason: `JsonException` from `ParseObjectAsync` → `invalid response`
  (warnings 3111, 3112, the inspect result); its logged message is the fixed `The remote response is not a JSON object`.

## Decision records

- `docs/decisions/0074-a-docker-engine-stats-or-image-inspect-answer-that-is-not-a-json-object-is-an-invalid-response.md` (Proposed), with its index row.
- `docs/decisions/0073-…` (unreleased, edited in place): option 8 and the last consequence point to 0074.

## Out of scope / follow-ups

Proposed follow-up issue for the orchestrator:

- Title: `[Docker] A Docker Engine container list or image history body that is not a JSON array reads `unexpected error``
- Body: "Discovery, resource sampling and the image history call `EnumerateArray` on the Engine's answer
  (`DockerInstanceClient.cs`, `ParseContainers`, `ReadContainerSamplesAsync`, `ReadImageHistoryAsync`); a root that
  is not an array throws `InvalidOperationException` and the call fails with `unexpected error`, while a non-object
  stats or inspect body reads `invalid response` since #583. Decide whether array roots follow (a
  `RemoteJsonDocument.ParseArrayAsync`), and amend 0069's consequence. Found while planning #583."