# Plan: Negotiate the Docker Engine API version

Source: Issue #749
Tier: standard — the version prefix of every Engine request changes behavior, but no security control does.
Security areas touched: Docker Engine access; Failure messages and remote text

## Problem / root cause

`DockerInstanceClient` writes `v1.41` into all six request paths (`ReadImageInspectAsync`, `ReadImageHistoryAsync`,
`TryReadContainerSampleAsync`, `DiscoverContainersAsync`, `CollectContainerResourceUsageAsync`,
`GetHostMemoryTotalAsync`). An Engine whose supported range excludes 1.41 answers each with 400.

## Verified facts

The Lead ran the session's Docker Engine 29.10.2 on a scratch socket, once with `DOCKER_MIN_API_VERSION=1.44`, once with
its defaults, and read the Moby sources and API change log.

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | All six Engine paths carry `v1.41`, nothing else in `src/` does outside tests | `grep -rn "v1\.41"` | confirmed |
| 2 | An Engine with minimum 1.44 refuses 1.41 | `/v1.41/containers/json` and `/v1.41/version`: 400, `client version 1.41 is too old. Minimum supported API version is 1.44, …`; reproduces the issue | confirmed |
| 3 | 29.0 to 29.2 default to minimum 1.44, 29.3 to 1.40 | `defaultMinAPIVersion` in `daemon/config/config.go` at `docker-v29.0.0`, `v29.2.1`, `v29.3.0` | confirmed |
| 4 | `/version` without prefix answers whatever the minimum is, with `ApiVersion` and `MinAPIVersion` | 200 on that Engine; body in `engine-version-29.10.2.json` (kernel version replaced) | confirmed |
| 5 | `/_ping` names only the newest version | its headers: `Api-Version: 1.57`, no minimum | confirmed |
| 6 | `MinAPIVersion` is missing before API 1.25 | Moby `api/docs/CHANGELOG.md`, v1.25 | confirmed |
| 7 | The fields the client reads exist from 1.24 to 1.57 | change log 1.24 to 1.57; list, inspect, history, stats and info compared at 1.41, 1.44 and 1.57 on that Engine with one running container: same fields (1.24 to 1.40 by reading only) | confirmed |
| 8 | An older Engine refuses a version that is too new | `/v1.99/containers/json`: 400, `client version 1.99 is too new. …` | confirmed |
| 9 | The three existing files the change edits most (client, its two large test files) carry no analyzer diagnostic | *Analyzer gate* in a scratch worktree with these files touched: 0 | confirmed |

## Acceptance criteria

- AC1: Against an Engine reporting `ApiVersion` 1.57 and `MinAPIVersion` 1.44, all five operations (discovery with its
  image inspects, resource sampling with its stats, image inspect, image history, host memory) send their requests under
  `v1.44` and succeed.
- AC2: The version is 1.41 when the Engine's range contains it; otherwise the Engine's minimum when that is higher, or
  its newest version when that is lower. Versions compare by number, not as text. A missing or unreadable
  `MinAPIVersion` counts as no minimum.
- AC3: When `/version` answers non-success, or 200 with a body that is no JSON object or names no readable `ApiVersion`,
  the operation goes on with `v1.41`.
- AC4: When the Engine's newest version is below 1.24 or its minimum above 1.57, the operation sends no further request
  and ends *failed* with the operation's existing frame followed by exactly
  `no common API version: the engine's newest is older than 1.24` or
  `no common API version: the engine's oldest is newer than 1.57`; for example
  `Docker container discovery failed for 'Production': no common API version: the engine's oldest is newer than 1.57`.
- AC5: Each operation reads `/version` exactly once, before its first request, and again in the next operation, so a
  changed Engine is picked up.
- AC6: A timeout, a transport failure or a cancellation while `/version` is read ends the operation exactly as the same
  failure of its first request does today (same message, log entry, or thrown cancellation).

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `DockerInstanceClientOperationWhenEngineMinimumIsHigherUsesThatVersionAsync` (a row per operation, `/version` answering the sample) | `DockerInstanceClientApiVersionTests.cs` |
| AC2 | `DockerEngineConnectionGetAsyncWhenEngineReportsRangeUsesExpectedVersionAsync`, rows newest/minimum → used: 1.57/1.40 → 1.41; 1.57/1.44 → 1.44; 1.57/1.57 → 1.57; 1.40/1.12 → 1.40; 1.24/missing → 1.24; 1.57/`"x"` → 1.41; 1.57/number → 1.41; 1.100/1.9 → 1.41 (fails with a text comparison); 1.44/1.50 → 1.44 (contradictory range, no exception) | `DockerEngineConnectionTests.cs` |
| AC3 | `DockerEngineConnectionGetAsyncWhenVersionAnswerIsUnusableUsesDefaultVersionAsync`, rows: 403, 404, 500, malformed JSON, `[]`, `{}`, `ApiVersion` as number, null, `""`, `"1"`, `"1.44.1"`, `"v1.44"`, `"1.-44"`, `"1.44/../x"`, `"1.99999999999"` | `DockerEngineConnectionTests.cs` |
| AC4 | `DockerInstanceClientOperationWhenNoCommonApiVersionExistsReturnsFailedAsync` (each operation × both directions, 1.23/1.12 and 1.60/1.58; asserts the message and that only `/version` was requested) | `DockerInstanceClientApiVersionTests.cs` |
| AC5 | `DockerInstanceClientDiscoverContainersAsyncReadsEngineVersionOncePerOperationAsync` (list and two inspects, one `/version`; a second discovery whose `/version` answers another minimum uses it) | `DockerInstanceClientApiVersionTests.cs` |
| AC6 | existing `DockerInstanceClientCallsWhenRequestTimesOutReturnFailedAsync` and `DockerInstanceClientOperationWhenTransportFailsReportsConnectionFailedAsync` (they now hit `/version` first, unchanged); new `DockerInstanceClientDiscoverContainersAsyncWhenCancelledDuringVersionRequestThrowsAsync` | `DockerInstanceClientTests.cs`; new one in `DockerInstanceClientApiVersionTests.cs` |

The sample goes into the tests as a raw string constant taken verbatim from `engine-version-29.10.2.json` (this folder is
removed before the merge). The variants without `MinAPIVersion` are derived from it by removing the member.

## Approach

A new internal class `DockerEngineConnection` (`Docker/`) wraps the pooled `HttpClient` for **one operation**. Its
`GetAsync` takes the path without version (`containers/json?all=1`), determines the version on the first call, keeps it in
a field, and sends `v{major}.{minor}/{path}`. Operations use it sequentially, so it needs no lock; it does not own or
dispose the client.

- `DockerInstanceClient`: each operation creates `new DockerEngineConnection(GetOrCreateHttpClient(…))` where it takes
  the client today; the private methods take the connection in place of `HttpClient httpClient`, the paths lose `v1.41/`.
  Method lengths and parameter counts stay as they are.
- Because the negotiation runs inside the operation's first `GetAsync`, it uses that request's timeout token and the
  existing `catch` blocks: `/version` and the first request share one `RequestTimeoutSeconds` (AC6).
- Reading: relative URI `version`; non-success → 1.41, body unread. Otherwise `RemoteJsonDocument.ParseObjectAsync`;
  only its `JsonException` is caught → 1.41. Transport errors and cancellations pass through.
- Parsing: a JSON string that `Version.TryParse` accepts with no third part (`Build == -1`). It also accepts surrounding
  blanks, a leading `+` and leading zeros; that is harmless, because the path is built from the two parsed integers
  (invariant culture), never from the text, and the result always lies within 1.24 to 1.57.
- Selection, in this order: newest < 1.24 → failure; minimum > 1.57 → failure; take 1.41, raise it to the minimum, then
  lower it to the newest.
- Failure: `ReportableException` with the two fixed texts of AC4, no value from the Engine; `FailureReason` passes it on
  and the operations log it as their usual failure (3104, 3107 to 3110).
- The fallback to 1.41 is not logged: behind a filtering proxy it would repeat for every operation, and if 1.41 is
  refused, the Engine's own answer is in the failure message.

Early draft PR: no

## Options considered

Reasons in record 0115:

- the newest common version from `/_ping`: moves every instance to another version and cannot see the minimum;
- keeping the version with the pooled client: stale after an Engine upgrade;
- retrying on the 400: rests on an error text;
- requests without a version: required since API 1.25, unverified answers;
- a higher fixed version: breaks older Engines;
- failing when `/version` is refused: breaks instances behind path-filtering proxies.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| `DockerUpdateGuard` | `Docker/DockerEngineConnection.cs` | new |
| `DockerUpdateGuard` | `Docker/DockerInstanceClient.cs` | uses it in all operations |
| `DockerUpdateGuard.Tests` | see *Test files* | new and adapted tests |

## Signatures (for the Dev's skeleton)

In `DockerEngineConnection` (`internal sealed class`, namespace `DockerUpdateGuard.Docker`):

- `public DockerEngineConnection(HttpClient httpClient)`
- `public async Task<HttpResponseMessage> GetAsync(string path, CancellationToken cancellationToken)`

The skeleton leaves `DockerInstanceClient` unchanged.

## Test files

New: `DockerEngineConnectionTests.cs`, `DockerInstanceClientApiVersionTests.cs`, both in
`src/Tests/DockerUpdateGuard.Tests/`. No new test double.

No signature a test calls changes. An unanswered `/version` is 404 in `SequenceHttpMessageHandler` and in the
resource-sampling handlers, so most tests keep running on 1.41. The Tester adapts:

- `DockerInstanceClientListItemsTests.DockerInstanceClientDiscoverContainersAsyncWhenListBodyIsNoArrayReturnsInvalidResponseAsync`:
  asserts one request; becomes `/version` and the list.
- `DockerInstanceClientTests.DiscoverWithFailingInspectAsync`: its handler gives every other path the injected failure;
  `/version` must answer 404.
- `DockerInstanceClientTests.DockerInstanceClientDiscoverContainersAsyncWhenCancelledDuringImageInspectThrowsAsync`: its
  handler cancels on every other path, so it would no longer reach the inspect; `/version` must answer 404.

Files no unit test can cover: none.

## Areas

- `docs/areas/docker-instances.md (+170 words)`

## Documentation updates

Dev:

- `docs/areas/docker-instances.md`: *Transports* — replace the sentence on the `v1.41` prefix by the negotiation: read
  per operation from `/version`, 1.41 preferred, supported range 1.24 to 1.57, the fallback. *Timeouts* — the version
  request shares the time limit of the operation's first request. *Limits and errors* — the two messages of AC4.
  *Related decisions* — record 0115.
- `docs/ARCHITECTURE.md`: client table row of `DockerInstanceClient` — the API version is negotiated per operation.

Checked, no change: `integration-failures.md` (fixed texts already covered), `telemetry.md`, `README.md`, `INSTALL.md`,
`.squad/project.md` (*Docker Engine access* names the client and links the area).

## Architecture check

Failures stay outcomes with fixed reasons (record 0009); layering and `IDockerInstanceClient` are unchanged.

## Security considerations

- [x] Byte or length limits: none added; `/version` is read whole like every Engine answer, bounded by the timeout.
- [x] Exceptions reaching a user-visible reason: the two `ReportableException` texts of AC4; every other one is mapped by
  `FailureReason` as today.
- `/version` is a read-only request to the configured Engine over the same client, so TLS options, certificate and
  proxy behavior are the same. A hostile answer can only choose a version between 1.24 and 1.57 or fail the operation.

## Decision records

- `docs/decisions/0115-docker-engine-operations-negotiate-the-api-version-and-keep-1-41-where-the-engine-supports-it.md`
  (Proposed)

## Out of scope / follow-ups

- The agent of #746 reuses the negotiation when it is built; nothing is prepared for it here.
- Portainer requests carry no Engine API version and are not affected.
