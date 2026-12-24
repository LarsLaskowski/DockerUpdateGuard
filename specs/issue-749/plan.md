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
| 9 | Every refusal of a version, too old or too new, is a 400 | `api/server/middleware/version.go` at v1.12.6, v17.12.1-ce, v19.03.15, v20.10.0, docker-v29.0.0 (v1.13.1 does not refuse a newer version and answers) | confirmed |
| 10 | `/version` costs more than a list and can hang while the list answers | `fillPlatformVersion` in `daemon/info_unix.go` at docker-v29.0.0 asks containerd and runs `runc` and `docker-init`; the Devil's Advocate measured about 7 ms against 0.6 ms, and no answer in 12 s with containerd paused | confirmed |
| 11 | `DockerInstanceClient.cs` and its two large test files carry no analyzer diagnostic | *Analyzer gate* in a scratch worktree with these files touched: 0 | confirmed |

## Acceptance criteria

- AC1: Against an Engine that answers 400 under `v1.41` and reports `ApiVersion` 1.57 and `MinAPIVersion` 1.44, all five
  operations (discovery with its image inspects, resource sampling with its stats, image inspect, image history, host
  memory) repeat the refused request under `v1.44`, send every later request under it, and succeed.
- AC2: After a 400 the version is the Engine's minimum when that is above 1.41, or its newest version when that is below
  1.41. Versions compare by number, not as text. A missing or unreadable `MinAPIVersion` counts as no minimum.
- AC3: The 400 is the operation's answer, reported as today and not repeated, when 1.41 is in the Engine's range, or when
  `/version` answers non-success, or 200 with a body that is no JSON object or names no readable `ApiVersion`.
- AC4: After a 400, when the Engine's newest version is below 1.24 or its minimum above 1.57, the operation sends no
  request after `/version` and ends *failed* with the operation's existing frame followed by exactly
  `no common API version: the engine's newest is older than 1.24` or
  `no common API version: the engine's oldest is newer than 1.57`; for example
  `Docker container discovery failed for 'Production': no common API version: the engine's oldest is newer than 1.57`.
- AC5: Only a 400 to the operation's first request leads to `/version`, at most once per operation; with any other answer
  the operation sends exactly the requests it sends today. The next operation starts with 1.41 again.
- AC6: A timeout, a transport failure or a cancellation while `/version` is read or the request is repeated ends the
  operation as the same failure of its first request does (same message, log entry, or thrown cancellation).

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `DockerInstanceClientOperationWhenEngineRefusesDefaultVersionUsesEngineMinimumAsync` (a row per operation, `/version` answering the sample) | `DockerInstanceClientApiVersionTests.cs` |
| AC2 | `DockerEngineConnectionGetAsyncWhenDefaultVersionIsRefusedUsesExpectedVersionAsync`, rows newest/minimum → used: 1.57/1.44 → 1.44; 1.57/1.57 → 1.57; 1.40/1.12 → 1.40; 1.24/missing → 1.24; 1.40/`"x"` → 1.40; 1.40/number → 1.40; 1.44/1.50 → 1.44 (contradictory range, no exception) | `DockerEngineConnectionTests.cs` |
| AC3 | `DockerEngineConnectionGetAsyncWhenDefaultVersionIsInRangeReturnsRefusalAsync`, rows 1.57/1.40, 1.57/missing, 1.100/1.9 (fails with a text comparison); `DockerEngineConnectionGetAsyncWhenVersionAnswerIsUnusableReturnsRefusalAsync`, rows: 403, 404, 500, malformed JSON, `[]`, `{}`, `ApiVersion` as number, null, `""`, `"1"`, `"1.44.1"`, `"v1.44"`, `"1.-44"`, `"1.44/../x"`, `"1.99999999999"`. Both assert the 400 with its readable body and no repeated request | `DockerEngineConnectionTests.cs` |
| AC4 | `DockerInstanceClientOperationWhenNoCommonApiVersionExistsReturnsFailedAsync` (each operation × both directions, 1.23/1.12 and 1.60/1.58; asserts the message and that `/version` is the last request) | `DockerInstanceClientApiVersionTests.cs` |
| AC5 | `DockerEngineConnectionGetAsyncWhenFirstAnswerIsNoBadRequestSendsNoVersionRequestAsync` (200, 404, 500; a 400 to a later request too); `DockerInstanceClientDiscoverContainersAsyncReadsEngineVersionOncePerOperationAsync` (list and two inspects; a second discovery whose `/version` answers another minimum uses it); `DockerInstanceClientCollectContainerResourceUsageAsyncReadsEngineVersionOncePerOperationAsync` (two containers: one `/version`, every stats request on the negotiated version) | `DockerEngineConnectionTests.cs`, `DockerInstanceClientApiVersionTests.cs` |
| AC6 | `DockerInstanceClientOperationWhenVersionRequestFailsReportsOperationFailureAsync` (each operation × timeout, transport failure), `DockerInstanceClientDiscoverContainersAsyncWhenCancelledDuringVersionRequestThrowsAsync` | `DockerInstanceClientApiVersionTests.cs` |

The sample goes into the tests as a raw string constant taken verbatim from `engine-version-29.10.2.json` (this folder is
removed before the merge). The variants without `MinAPIVersion` are derived from it by removing the member.

## Approach

A new internal class `DockerEngineConnection` (`Docker/`) wraps the pooled `HttpClient` for **one operation**. Its
`GetAsync` takes the path without version (`containers/json?all=1`) and sends `v{major}.{minor}/{path}`. Operations use it
sequentially, so it needs no lock; it does not own or dispose the client.

- First call: send under 1.41. Any status but 400 settles 1.41 for the operation and is returned. On 400, read
  `/version` and select. No other version selected (1.41 in range, or an unusable answer): 1.41 is settled and the
  original 400 is returned with its body unread, so callers report it as today. Another version: dispose the 400, settle
  the version, send the path once more under it. Later calls send under the settled version and never negotiate.
- `DockerInstanceClient`: each operation creates `new DockerEngineConnection(GetOrCreateHttpClient(…))` where it takes
  the client today; the private methods take the connection in place of `HttpClient httpClient`, the paths lose `v1.41/`.
  Method lengths and parameter counts stay as they are.
- The refused request, `/version` and the repetition run inside one `GetAsync` under the caller's timeout token and
  `catch` blocks, so they share one `RequestTimeoutSeconds` (AC6).
- Reading: relative URI `version`; non-success → unusable, body unread. Otherwise `RemoteJsonDocument.ParseObjectAsync`;
  only its `JsonException` is caught → unusable. Transport errors and cancellations pass through; the 400 is disposed on
  every path that does not return it.
- Parsing: a JSON string that `Version.TryParse` accepts with no third part (`Build == -1`). It also accepts surrounding
  blanks, a leading `+` and leading zeros; that is harmless, because the path is built from the two parsed integers
  (invariant culture), never from the text, and the result always lies within 1.24 to 1.57.
- Selection, in this order: newest < 1.24 → failure; minimum > 1.57 → failure; take 1.41, raise it to the minimum, then
  lower it to the newest.
- Failure: `ReportableException` with the two fixed texts of AC4, no value from the Engine; `FailureReason` passes it on
  and the operations log it as their usual failure (3104, 3107 to 3110).

Early draft PR: no

## Options considered

Reasons in record 0115:

- reading `/version` before every operation (this plan's first version): a costlier call that can hang, in front of
  requests that work;
- the newest common version from `/_ping`: moves every instance to another version and cannot see the minimum;
- keeping the version with the pooled client: stale after an Engine change;
- taking the minimum from the text of the 400: rests on an error text;
- requests without a version: required since API 1.25, unverified answers;
- a higher fixed version: breaks older Engines.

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

No signature a test calls changes, and no existing test needs adapting: requests are the same unless the first is
answered 400, and the error-body tests of `DockerInstanceClientTests` that do answer 400 build it anew for every path, so
`/version` gets a 400 too and their result stays.

Files no unit test can cover: none.

## Areas

- `docs/areas/docker-instances.md (+190 words)`

## Documentation updates

Dev:

- `docs/areas/docker-instances.md`: *Transports* — replace the sentence on the `v1.41` prefix by the negotiation: 1.41
  first, after a 400 the range from `/version`, supported range 1.24 to 1.57, when the 400 stands. The next bullet,
  "Engine requests are not retried", gets this one exception. *Timeouts* — the refused request, `/version` and the
  repetition share one time limit. *Limits and errors* — the two messages of AC4. *Related decisions* — record 0115.
- `docs/ARCHITECTURE.md`: client table row of `DockerInstanceClient` — the API version is negotiated when 1.41 is refused.

Checked, no change: `integration-failures.md` (fixed texts already covered), `telemetry.md`, `README.md`, `INSTALL.md`,
`.squad/project.md` (*Docker Engine access* names the client and links the area).

## Architecture check

Failures stay outcomes with fixed reasons (record 0009); layering and `IDockerInstanceClient` are unchanged.

## Security considerations

- [x] Byte or length limits: none added; `/version` is read whole like every Engine answer, bounded by the timeout.
- [x] Exceptions reaching a user-visible reason: the two `ReportableException` texts of AC4; every other one is mapped by
  `FailureReason` as today.
- `/version` and the repeated request are read-only requests to the configured Engine over the same client, so TLS
  options, certificate and proxy behavior are the same. A hostile answer can only choose a version between 1.24 and 1.57 or fail the operation.

## Decision records

- `docs/decisions/0115-docker-engine-operations-negotiate-the-api-version-and-keep-1-41-where-the-engine-supports-it.md`
  (Proposed)

## Challenge

1. **Major — `/version` before every operation puts a costlier, less reliable call in front of requests that work:**
   accepted. The operation now starts under 1.41 and reads `/version` only after a 400 (AC1 to AC6, *Approach*, facts 9
   and 10); record 0115 lists the former design as rejected and states the cost. An Engine that refuses 1.41 pays two
   more requests per operation and depends on `/version`; today such an instance fails altogether.
2. **Minor — AC5 tested for discovery only:** accepted. A resource-sampling test with two containers is added.

## Out of scope / follow-ups

- The agent of #746 reuses the negotiation when it is built; nothing is prepared for it here.
- Portainer requests carry no Engine API version and are not affected.
