# Plan: A Docker Engine container list or image history body that is not a JSON array reads `unexpected error`

Source: Issue #585
Tier: standard — the fixed failure reason of three Engine calls changes for a malformed body (a behavior change), and no security control is created, changed or removed: a parser's root-kind check is input handling.
Security areas touched: Docker Engine access (`Docker/DockerInstanceClient.cs`: how the Engine's container list and image history answers are parsed); Registry and Docker Scout calls (`Infrastructure/RemoteJsonDocument.cs`, the shared remote JSON parser, gains a method; its existing methods keep their behavior)

## Problem / root cause

`DockerInstanceClient` parses three array answers with `RemoteJsonDocument.ParseAsync`, which accepts any root, and
then calls `JsonElement.EnumerateArray()` on the root:

- discovery: `DiscoverContainersAsync` parses at `DockerInstanceClient.cs:1218`, `ParseContainers` enumerates at `:958`;
- resource sampling: `CollectContainerResourceUsageAsync` parses at `:1285`, `ReadContainerSamplesAsync` enumerates at `:1137`;
- image history: `ReadImageHistoryAsync` parses at `:922` and enumerates at `:926`.

For a root that is not an array `EnumerateArray` throws `InvalidOperationException`; the call's catch-all
(`:1242`, `:1302`, `:1380`) turns it into *failed* with `FailureReason.FromException`, which maps only `JsonException`
to `invalid response` and everything else to `unexpected error` (`Infrastructure/FailureReason.cs:78-83`). Since #583
the stats body and the image inspect answer are parsed with `ParseObjectAsync` (`:499`, `:869`) and read
`invalid response` for the wrong root kind; the array answers have no counterpart.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The three array answers are parsed with `ParseAsync` and enumerated without a kind check | `DockerInstanceClient.cs:1218`/`:958`, `:1285`/`:1137`, `:922`/`:926` | confirmed |
| 2 | A root that is not an array reads `unexpected error` today | `JsonElement.EnumerateArray` throws `InvalidOperationException` for another `ValueKind` (.NET API reference); `DockerInstanceClientGetImageHistoryAsyncWhenBodyIsNoArrayReturnsUnexpectedErrorAsync` (`DockerInstanceClientListItemsTests.cs:536`) pins it for the history with `{}`, `"text"`, `7` | confirmed |
| 3 | `FailureReason.FromException` maps `JsonException` to `invalid response`, any other exception (after cancellation, timeout, transport) to `unexpected error` | `Infrastructure/FailureReason.cs:78-83` | confirmed |
| 4 | A `JsonException` thrown by the parse reaches the call's catch-all in all three calls: `ReadImageHistoryAsync` catches only `OperationCanceledException` (`:939-946`), the outer `GetImageHistoryAsync` catches `Exception` (`:1380`); discovery and sampling parse inside their own `try` (`:1196-1247`, `:1265-1307`) | code | confirmed |
| 5 | The failures are logged as warnings 3104, 3107 and 3109 with the exception; their message templates carry no reason | `DockerInstanceClientLogging.cs:65-68`, `:101-104`, `:127-130` | confirmed |
| 6 | The failure messages are `Docker container discovery failed for '<name>': <reason>`, `Docker container resource sampling failed for '<name>': <reason>`, `Docker image history failed for '<name>': <reason>` | `DockerInstanceClient.cs:1246`, `:1306`, `:1384` | confirmed |
| 7 | The object rule sits in one place: `RemoteJsonDocument.ParseObjectAsync` runs `ParseAsync`, disposes the document and throws `JsonException("The remote response is not a JSON object")` without inner exception for another root | `Infrastructure/RemoteJsonDocument.cs:56-68`; `RemoteJsonDocumentTests.cs:166-176` | confirmed |
| 8 | After the change `ParseAsync` is called in production only by the host info (`:1423`), whose non-object root reads as no total memory (0068) | `grep RemoteJsonDocument.ParseAsync src/DockerUpdateGuard` | confirmed |
| 9 | The Engine answers `GET /containers/json` and `GET /images/{name}/history` with a JSON array | Docker Engine API v1.41 reference (ContainerList, ImageHistory); record 0069, *Context*; every list fixture of `DockerInstanceClientTests.cs` | confirmed |
| 10 | Records 0069 and 0074 are unreleased, so they are edited in place | `git ls-remote --tags origin` lists `v1.3.0`–`v1.3.10`; `git ls-tree -r <tag> docs/decisions` holds neither file in any of them | confirmed |
| 11 | No architecture or project text names the root rules | `docs/ARCHITECTURE.md:515` and `.squad/project.md:106` name `RemoteJsonDocument` only as "where strings must decode" | confirmed |

## Acceptance criteria

- AC1: `RemoteJsonDocument.ParseArrayAsync` returns the parsed document for a body whose root is a JSON array (`[]`,
  `[ 1, "x", null ]`, `[ {} ]`); for every other root (`{}`, `{ "a": [] }`, `"x"`, `7`, `1.5`, `true`, `false`,
  `null`) it throws exactly `JsonException` with the message `The remote response is not a JSON array` and no inner
  exception; for an array body with a string that does not decode it throws exactly `JsonException` whose inner
  exception is the `InvalidOperationException` of the decoding check, as `ParseAsync` does.
- AC2: A discovery whose container list body is `{}`, `"text"`, `7`, `true` or `null` answers *failed* with the message
  `Docker container discovery failed for 'Production': invalid response`, logs warning 3104 once with a
  `JsonException`, and sends no request after the list request (no image inspect).
- AC3: A resource collection whose container list body is `{}`, `"text"`, `7`, `true` or `null` answers *failed* with
  the message `Docker container resource sampling failed for 'Production': invalid response` and sends no stats
  request.
- AC4: An image history whose body is `{}`, `"text"`, `7`, `true` or `null` answers *failed* with the message
  `Docker image history failed for 'Production': invalid response`.

The reason text comes from `FailureReason.FromException` (fact 3) on the `JsonException` the parse throws; the message
prefixes are the ones of fact 6.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `RemoteJsonDocumentParseArrayAsyncWhenRootIsAnArrayReturnsDocumentAsync`, `RemoteJsonDocumentParseArrayAsyncWhenRootIsNoArrayThrowsJsonExceptionAsync`, `RemoteJsonDocumentParseArrayAsyncWhenAStringDoesNotDecodeThrowsJsonExceptionAsync` | `src/Tests/DockerUpdateGuard.Tests/RemoteJsonDocumentTests.cs` |
| AC2 | `DockerInstanceClientDiscoverContainersAsyncWhenListBodyIsNoArrayReturnsInvalidResponseAsync` | `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientListItemsTests.cs` |
| AC3 | `DockerInstanceClientCollectContainerResourceUsageAsyncWhenListBodyIsNoArrayReturnsInvalidResponseAsync` | `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientListItemsTests.cs` |
| AC4 | `DockerInstanceClientGetImageHistoryAsyncWhenBodyIsNoArrayReturnsInvalidResponseAsync` (the existing `…ReturnsUnexpectedErrorAsync` at `:536`, renamed, its category set to `AC4`, rows `true` and `null` added and its expectation changed) | `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientListItemsTests.cs` |

The AC1 undecodable case reuses `GetUndecodableBodies` only for its array bodies, or wraps each body in an array; the
backslash guard of the existing undecodable tests (`Assert.Contains((byte)Backslash, …)` for an escape case) stays in
front, so a case that lost its backslash fails. AC2 and AC3 read the request count from
`SequenceHttpMessageHandler.Requests` (one request each).

## Approach

1. `RemoteJsonDocument` gets `ParseArrayAsync`, the array counterpart of `ParseObjectAsync`, with the constant
   `NotAnArrayMessage = "The remote response is not a JSON array"` beside `NotAnObjectMessage`. Both public methods
   delegate to one private static helper, `ParseRootAsync(Stream stream, JsonValueKind rootKind, string refusalMessage,
   CancellationToken cancellationToken)`, which runs `ParseAsync`, and when the root's `ValueKind` is not `rootKind`
   disposes the document and throws `new JsonException(refusalMessage)` — no inner exception, no remote text. The
   string check runs first, as in `ParseObjectAsync` today, so an undecodable string of a body with the wrong root
   reads the undecodable refusal; both read `invalid response`. `ParseObjectAsync`'s behavior is unchanged (its
   tests stay as they are).
2. `DockerInstanceClient`: the three parses of fact 1 call `ParseArrayAsync` instead of `ParseAsync`. No catch block,
   log event or message changes: the `JsonException` takes the existing path to `invalid response` (fact 4). The host
   info keeps `ParseAsync` (0068).
3. The class summary of `RemoteJsonDocument` names the root checks ("…and refuses a body whose strings do not decode
   or, where asked, whose root is not of the expected kind…" — wording free for the Dev).

No new user-visible output beyond the reason text; no resource bound changes.

Early draft PR: no

## Options considered

1. **`RemoteJsonDocument.ParseArrayAsync` at the three call sites (chosen)** — the object rule of 0073/0074 for the
   other root kind, in the one place every remote parse passes.
2. **Keep `unexpected error`** — lost: one malformed Engine answer would read two ways by its root kind (0075, option 2).
3. **Read a non-array root as an empty list (0069's rule for items)** — lost: discovery would succeed without
   containers and a history without entries, so a malformed answer would read as an empty Engine (0075, option 3).
4. **A kind check at each call site** — lost: three copies of one check and message (0075, option 4).
5. **Map `InvalidOperationException` to `invalid response` in `FailureReason`** — lost: rejected by 0019 and 0029.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Infrastructure/RemoteJsonDocument.cs` | `ParseArrayAsync`, `NotAnArrayMessage`, private `ParseRootAsync` shared with `ParseObjectAsync`; summary |
| DockerUpdateGuard | `Docker/DockerInstanceClient.cs` | three `ParseAsync` calls become `ParseArrayAsync` (`:922`, `:1218`, `:1285`) |
| DockerUpdateGuard.Tests | `RemoteJsonDocumentTests.cs`, `DockerInstanceClientListItemsTests.cs` | tests of *Tests per criterion* |

## Signatures (for the Dev's skeleton)

In `internal static class RemoteJsonDocument` (`Infrastructure/RemoteJsonDocument.cs`), region *Static methods*,
after `ParseObjectAsync`:

- `public static async Task<JsonDocument> ParseArrayAsync(Stream stream, CancellationToken cancellationToken)`

The skeleton's body returns `await ParseAsync(stream, cancellationToken).ConfigureAwait(false)` (no root check), so
AC1's refusal tests fail and its accepting test passes; the private helper and the constant are the implementation's.
Name and parameters follow `ParseObjectAsync`, which passes the *Analyzer gate*. `RemoteJsonDocument.cs` and
`DockerInstanceClient.cs` were read; no other file needs rewriting for the skeleton. The three call-site swaps are the
implementation (step 6), not the skeleton, so AC2–AC4 fail on the skeleton.

## Test files

- `src/Tests/DockerUpdateGuard.Tests/RemoteJsonDocumentTests.cs` (AC1)
- `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientListItemsTests.cs` (AC2–AC4)

Existing test code that calls a changed signature: none (`ParseAsync` and `ParseObjectAsync` keep theirs). Existing
tests with an input a criterion handles differently: only
`DockerInstanceClientGetImageHistoryAsyncWhenBodyIsNoArrayReturnsUnexpectedErrorAsync` (`:536`), adapted by the
Tester in step 5 (AC4). Every other list fixture of the Docker Engine tests has an array root and stays unchanged.

Files of the change no unit test can cover: none.

## Areas

- `docs/areas/docker-instances.md` (3381 words now, +70 words): *Container discovery*, first bullet — a container list
  whose root is not a JSON array fails discovery with `invalid response`; *Image inspection and history*, first
  bullet — a history whose root is not a JSON array answers *failed* with `invalid response`; the resource-collection
  failure bullet (`A resource collection fails for an instance when the list request fails or times out, …`) — also
  when the list's root is not a JSON array (`invalid response`); *Related decisions* — the 0075 entry.
- `docs/areas/integration-failures.md` (2467 words now, +15 words): *Fixed failure reasons*, the `invalid response`
  bullet — add a Docker Engine container list or image history whose root is not a JSON array.
- `docs/areas/telemetry.md` (1639 words now, +30 words): *Credentials and external data*, the JSON parse failure
  bullet — the refusal of a Docker Engine container list or image history whose root is not a JSON array carries the
  fixed message `The remote response is not a JSON array` and no inner exception.

## Documentation updates

All by the Dev, once the code is green, against that code:

- `docs/areas/docker-instances.md`, `docs/areas/integration-failures.md`, `docs/areas/telemetry.md`: as *Areas*.
- `docs/ARCHITECTURE.md`, `README.md`, `.squad/project.md`: none (fact 11); no changelog file exists, and the PR
  template asks for none beyond the area documents and the record.

Sweep: the hits for "not a JSON object", "JSON array", "unexpected error" and `RemoteJsonDocument` in `docs/areas/`
and `docs/ARCHITECTURE.md` are the three areas above (`docker-instances.md:95`, `:123`, `:166-167`, `:230`,
`:254-259`; `integration-failures.md:34`; `telemetry.md:125`), `ARCHITECTURE.md:515` (no change) and
`scan-engine.md:89`, `:202-203` (about unexpected errors of a run, no change).

## Architecture check

The fixed-reason guarantee (0009, `docs/ARCHITECTURE.md` *Security posture*) holds: the reason stays one of the fixed
set, the new exception message is fixed text without remote content, and the parse still goes through `ExternalJson`
(0045). Error isolation is unchanged: the calls fail as before, only their reason changes.

## Security considerations

- [x] No limits: no byte or length bound is added or changed.
- [x] The new `JsonException("The remote response is not a JSON array")` reaches the user only as `invalid response`
  through `FailureReason.FromException`, in the three messages of AC2–AC4; its own message reaches only the log
  entries 3104, 3107, 3109 as their exception. The `InvalidOperationException` of the runtime no longer reaches these
  calls for a wrong root.

## Decision records

- `docs/decisions/0075-a-docker-engine-container-list-or-image-history-that-is-not-a-json-array-is-an-invalid-response.md`
  (Proposed, indexed).
- Edited in place (unreleased, fact 10): 0069 *Consequences* (a non-array root fails with `invalid response`, linking
  0075, as the issue asks); 0074 option 4 and its second consequence now point to 0075.

## Out of scope / follow-ups

- The host info's non-object root stays read as no total memory (0068).
- Record 0071 still says a history that is not a JSON array keeps failing the call, which stays true; no edit.
- `DotNetReleaseMetadataService.cs` reads a release index whose root is not an object as `unexpected error`; a different client, tracked in #587.

## Challenge notes

The plan holds up. I found two minor objections and nothing that needs a plan change before the build.

**Claims I checked against the code**
- All three array parses still use `RemoteJsonDocument.ParseAsync`:
  - history at `src/DockerUpdateGuard/Docker/DockerInstanceClient.cs:922`, enumerated at `:926`
  - discovery at `:1218`, enumerated in `ParseContainers` at `:958`
  - sampling at `:1285`, enumerated in `ReadContainerSamplesAsync` at `:1137`
- Each call has a catch-all (`:1242`, `:1302`, `:1380`) that logs the exception and returns `FailureReason.FromException`, so a `JsonException` takes the existing path to `invalid response`.
- `ParseObjectAsync` (`src/DockerUpdateGuard/Infrastructure/RemoteJsonDocument.cs:56-68`) is the pattern the new method copies. It runs the string check first and then throws a `JsonException` with no inner exception.
- After the swap, the only production `ParseAsync` caller left is the host info at `:1423`, as fact 8 says.
- **Sibling paths:** every other `EnumerateArray` in production code checks the kind first or is only called after its caller checked:
  - `DockerInstanceClient.cs:530-532`
  - `DockerHubClient.cs:237/467/517`, and `:656` before `ManifestPlatformSelector`
  - `OciRegistryClient.cs:826-832`
  - `JsonStringListReader.cs:21-26`
- **Request counts in AC2/AC3:** with `ParseArrayAsync` the throw comes before `PopulateRepositoryDigestsAsync` and before any stats request, so one request is right. `SequenceHttpMessageHandler.Requests` exists, and `TestLogger` records the exception, so "3104 once with a `JsonException`" can be asserted.
- The only existing test whose input changes meaning is the one at `src/Tests/DockerUpdateGuard.Tests/DockerInstanceClientListItemsTests.cs:536`, as the plan says.
- Need, alternatives and tier: option 1 is the least invasive choice, and 0075's options cover the alternatives. Standard tier fits.

**Objections**

1. `minor` — The AC1 undecodable test has no array bodies to reuse. All ten rows of `GetUndecodableBodies` (`src/Tests/DockerUpdateGuard.Tests/RemoteJsonDocumentTests.cs:224-234`) have an object root, so "only for its array bodies" gives an empty data source. Instruction for the Tester:
   - Wrap each body of `GetUndecodableBodies` in `[` … `]` (for example a `GetUndecodableArrayBodies` source built from it), keeping the backslash guard in front.
   - Also pin the order the plan states in Approach step 1: an undecodable body with an object root passed to `ParseArrayAsync` throws a `JsonException` whose inner exception is the `InvalidOperationException`, not the root refusal.

2. `minor` — The same defect remains outside the Docker Engine, and the plan does not mention it. `src/DockerUpdateGuard/Images/DotNetReleaseMetadataService.cs:155-158` parses the .NET release index with `ExternalJson.ParseAsync` and calls `RootElement.TryGetProperty` with no root-kind check. A root that is not an object throws `InvalidOperationException`, and the catch at `:193-197` reports `unexpected error`. Instruction for the Lead or orchestrator: add it under *Out of scope / follow-ups* and open a linked issue. Do not widen this change: it is a different client, and `docs/areas/integration-failures.md:37` already documents `unexpected error` for the release feeds' undecodable strings.
