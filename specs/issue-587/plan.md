# Plan: A .NET release index whose root is not a JSON object reads `invalid response`

Source: Issue #587
Tier: standard — the .NET release feed answers a different fixed reason for malformed bodies and skips malformed index entries (a behavior change of input handling, no security control created, changed or removed).
Security areas touched: Failure messages and remote text (the fixed reason the .NET release feed's result carries and the exception its load-failure warning 2101 logs; no file listed for the area changes); Logging and telemetry of external data (the exception warning 2101 logs for the .NET release index; no log call changes)

## Problem / root cause

`DotNetReleaseMetadataService.LoadIndexAsync` (`src/DockerUpdateGuard/Images/DotNetReleaseMetadataService.cs`) parses
the index with `ExternalJson.ParseAsync` (line 155) and calls `RootElement.TryGetProperty` (line 158) without checking
the root's kind. `JsonElement.TryGetProperty` throws `InvalidOperationException` on any element that is not an object,
so a root that is an array, string, number, `true`, `false` or `null` reaches the catch at lines 193-197, and
`FailureReason.FromException` maps it to `unexpected error` (only `JsonException` maps to `invalid response`). The
Docker Hub, OCI and Docker Engine clients answer `invalid response` for the same body because they parse with
`RemoteJsonDocument.ParseObjectAsync` (records 0073, 0074).

Two related defects on the same path, found while planning:

- **An entry of `releases-index` that is not a JSON object** (line 164-167: `TryGetString(releaseElement, …)` calls
  `TryGetProperty` on it) throws the same `InvalidOperationException`, so one such entry fails the whole index with
  `unexpected error`. Every other client leaves such an entry out (records 0069, 0073).
- **A JSON string that does not decode** (a lone surrogate escape `\ud800`) in a field the service reads throws
  `InvalidOperationException` from `GetString()` (record 0019) and also reads `unexpected error`; record 0019 left the
  release feeds out on purpose ("their text reaches no message").

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The index is parsed with `ExternalJson.ParseAsync` and `TryGetProperty` is called on the root without a kind check | `DotNetReleaseMetadataService.cs` lines 155-159 | confirmed |
| 2 | `JsonElement.TryGetProperty` and `GetString()` throw `InvalidOperationException` on a non-object element and on an undecodable string | .NET API documentation of `JsonElement.TryGetProperty` (throws when `ValueKind` is not `Object`); records 0019 (measured for `GetString()`), 0074 and 0075 (same throw on Engine roots) | confirmed |
| 3 | The catch maps every exception through `FailureReason.FromException`; only `JsonException` gives `invalid response`, an `InvalidOperationException` gives `unexpected error` | `DotNetReleaseMetadataService.cs` lines 193-197; `Infrastructure/FailureReason.cs` lines 78-83 | confirmed |
| 4 | The Docker Hub, OCI and Docker Engine clients answer `invalid response` for a non-object root | `RemoteJsonDocument.ParseObjectAsync` throws `JsonException("The remote response is not a JSON object")` (`RemoteJsonDocument.cs` lines 61-97), used in `DockerHubClient.cs`, `OciRegistryClient.cs`, `DockerInstanceClient.cs` (lines 499, 869) | confirmed |
| 5 | `RemoteJsonDocument.ParseObjectAsync` keeps the fixed parse-failure message of `ExternalJson` for malformed JSON | it calls `ParseAsync`, which calls `ExternalJson.ParseAsync` (`RemoteJsonDocument.cs` lines 37-53, 87) | confirmed |
| 6 | A non-object entry of `releases-index` throws as well | lines 164-167: `TryGetString` → `TryGetProperty` on the entry | confirmed |
| 7 | The failure message reaches no page or scan run: both orchestrators only test the status and return | `ImageScanOrchestrator.cs` lines 387-393 (the runtime orchestrator likewise); the exception is logged by warning 2101 (`ImageHostLoggingExtensions.cs` line 781) | confirmed |
| 8 | The nginx feed parses no JSON (it reads the `download/` page as text), so "the release feeds" in record 0019 and the area document mean the .NET feed only | `NginxReleaseMetadataService.cs` line 130 (`ReadAsStringAsync`), no JSON call in the file | confirmed |
| 9 | Record 0019 is released, so it is amended by a new record, not edited | its commit is in `v1.3.10` (`git tag --contains`) | confirmed |

## Acceptance criteria

- AC1: An index whose root is a JSON array, string, number, `true`, `false` or `null` makes `GetChannelReleaseAsync`
  answer *failed* with the message `Loading .NET release metadata failed: invalid response` (decided by
  `FailureReason.FromException` on the `JsonException` of `RemoteJsonDocument.ParseObjectAsync`), and warning 2101 logs
  a `JsonException` with the message `The remote response is not a JSON object` and no inner exception.
- AC2: An index with a JSON string that does not decode (the escape `\ud800` written in the JSON text) — in a field the
  service reads (`channel-version`) and in one it does not read — answers *failed* with
  `Loading .NET release metadata failed: invalid response`. The test asserts that its input still contains the
  backslash of the escape (`.squad/team.md`, *Escapes in files*).
- AC3: An entry of `releases-index` that is not a JSON object (a number, a string, an array, `null`, `true`) is left
  out, and a valid entry beside it is still returned: the lookup of its channel *succeeded* with its latest runtime.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenIndexRootIsNotAnObjectReportsInvalidResponseAsync` (one `DataRow` per kind: `[]`, `"text"`, `42`, `true`, `false`, `null`); `DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenIndexRootIsNotAnObjectLogsFixedRefusalAsync` | `src/Tests/DockerUpdateGuard.Tests/DotNetReleaseMetadataServiceTests.cs` |
| AC2 | `DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenIndexStringDoesNotDecodeReportsInvalidResponseAsync` (`DataRow` for the read and the unread field) | `src/Tests/DockerUpdateGuard.Tests/DotNetReleaseMetadataServiceTests.cs` |
| AC3 | `DotNetReleaseMetadataServiceGetChannelReleaseAsyncWhenIndexEntryIsNotAnObjectLeavesItOutAsync` (one `DataRow` per kind, the entry placed before a valid `9.0` entry) | `src/Tests/DockerUpdateGuard.Tests/DotNetReleaseMetadataServiceTests.cs` |

## Approach

In `LoadIndexAsync`:

1. Replace `ExternalJson.ParseAsync(responseStream, cancellationToken)` (line 155) by
   `RemoteJsonDocument.ParseObjectAsync(responseStream, cancellationToken)`. A non-object root and an undecodable
   string then raise `JsonException`, which the existing catch maps to `invalid response`; malformed JSON keeps its
   fixed message. The check for the `releases-index` array (lines 158-162) and its message stay as they are.
2. In the loop, leave out an entry whose `ValueKind` is not `JsonValueKind.Object` (`continue`), before any property
   is read — as one more condition of the existing skip at line 169, or a guard of its own above it.

No new message, no new log event, no new type or member.

Early draft PR: no — every criterion is a unit test

## Options considered

1. **Parse with `RemoteJsonDocument.ParseObjectAsync` and leave out non-object entries (chosen)** — the rule of
   records 0073-0075 for the same kind of answer, through the one helper that already holds it; malformed roots and
   undecodable strings read `invalid response` as in every other `JsonDocument` client.
2. **Check the root kind after `ExternalJson.ParseAsync` and answer the existing message `The .NET release index does
   not contain a valid releases-index array`** — literally true for a non-object root, but that message describes a
   well-formed index without the field, it differs from the reason the other clients give for the same body, and it
   leaves undecodable strings at `unexpected error`.
3. **A root check of its own that throws `JsonException`, without the string decoding** — keeps today's tolerance of an
   undecodable string in a field the service never reads, but leaves `unexpected error` for one it reads and copies
   the check `RemoteJsonDocument` holds once (record 0075, option 4).
4. **Keep `unexpected error`** — two reasons for one malformed body, depending on which integration received it; the
   reason reads like an error of the application (record 0074, option 2).
5. **Map `InvalidOperationException` to `invalid response` in `FailureReason`** — rejected by records 0019 and 0029:
   the runtime raises it for unrelated misuse too.
6. **Refuse the whole index for a non-object entry** — the other entries still carry data; every other client leaves
   such an entry out (records 0069, 0073).

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| `DockerUpdateGuard` | `Images/DotNetReleaseMetadataService.cs` | parse call and entry guard in `LoadIndexAsync` |
| `DockerUpdateGuard.Tests` | `DotNetReleaseMetadataServiceTests.cs` | the tests of *Tests per criterion* |

## Signatures (for the Dev's skeleton)

None: no API member is added or changed, so step 4 is skipped. `DotNetReleaseMetadataService.cs` is the only
production file the fix rewrites.

## Test files

`src/Tests/DockerUpdateGuard.Tests/DotNetReleaseMetadataServiceTests.cs` (new tests in the existing class).

Existing test code that calls a changed signature: none. The existing tests of the class stay unchanged: none has an
input the criteria handle differently (malformed JSON, `{}` and `{"releases-index": []}` are object roots or parse
failures and keep their messages; their entries are objects).

Files of the change no unit test can cover: none.

## Areas

- `docs/areas/integration-failures.md` (+20 words): *Fixed failure reasons* — the .NET release index joins the list of
  answers whose root is not a JSON object; "the release feeds report it as `unexpected error`" becomes that the .NET
  release feed refuses the whole index as well; *Related decisions* gains 0076.
- `docs/areas/base-images.md` (+45 words): *Release feeds and runtime findings*, the .NET bullet — an entry of
  `releases-index` that is not a JSON object is left out; *Limits and errors* — "unreadable content" names malformed
  JSON, a string that does not decode and a root that is not a JSON object; *Related decisions* gains 0076.
- `docs/areas/telemetry.md` (+5 words): *Credentials and external data* — the refusal with `The remote response is not
  a JSON object` also covers the .NET release index.

## Documentation updates

The three area documents above, by the Dev, against the code as built. `docs/ARCHITECTURE.md`, `README.md` and
`.squad/project.md` need no change: the `ExternalJson`/`RemoteJsonDocument` sentences stay true, no setting changes.
No changelog file exists; the release-notes label is the orchestrator's (step 10).

## Architecture check

The guarantee of fixed failure reasons (record 0009, ARCHITECTURE.md *Integration failures*) is kept: the message
still carries only a fixed reason, now the more precise one. External JSON still passes `ExternalJson`, beneath
`RemoteJsonDocument`. No guarantee of `.squad/project.md` is weakened.

## Security considerations

- [x] No limits: the index is read whole as before.
- [x] Exceptions that reach a failure reason: `JsonException` (malformed JSON, undecodable string, non-object root) →
  `invalid response`; every other exception as before. Warning 2101 logs the refusal's fixed message
  (`The remote response is not a JSON object`, or the undecodable-string message with its decoding error), never
  remote text.

## Decision records

- `docs/decisions/0076-the-dotnet-release-index-is-parsed-as-a-remote-json-object-and-an-entry-that-is-not-one-is-left-out.md`
  (Proposed) — amends 0019's consequence that the release feeds keep `unexpected error`.

## Out of scope / follow-ups

- The nginx feed (HTML text, no JSON) is unaffected.

## Security notes

Security plan review: specs/issue-587 (`/home/user/DockerUpdateGuard/specs/issue-587/plan.md`, `/home/user/DockerUpdateGuard/docs/decisions/0076-the-dotnet-release-index-is-parsed-as-a-remote-json-object-and-an-entry-that-is-not-one-is-left-out.md`)

The plan is approved. I found no blocking issues and one non-blocking one.

**Tier is right at `standard`.** The change swaps `ExternalJson.ParseAsync` for `RemoteJsonDocument.ParseObjectAsync` and skips entries of `releases-index` that are not JSON objects. That is a parser's validation that only keeps malformed input from breaking the program, which the `security` row of *Tiers* (`.squad/routing.md` line 100) classes as input handling. It is not a guard that limits what an attacker can reach. It adds no new path, URL, credential or listener. The `releases.json` URL taken from each entry is read the same way as before.

**What I checked by reading the code**
- `RemoteJsonDocument.ParseRootAsync` (`src/DockerUpdateGuard/Infrastructure/RemoteJsonDocument.cs` lines 85-97) throws `JsonException("The remote response is not a JSON object")` with no inner exception, and disposes the document first. `RemoteJsonDocumentTests.cs` lines 174-175 already test this.
- For malformed JSON, the fixed `ExternalJson` message is kept (lines 37-53).
- `EnsureStringsDecode` recursion is limited by the default `JsonDocument` maximum depth of 64, because the parse fails before the walk on anything deeper. It allocates nothing that is kept, since each decoded string is thrown away. "No limits" is therefore accurate: the index is held whole as before.
- Every exception still goes through the existing catch at `DotNetReleaseMetadataService.cs` lines 193-197. The result carries only the fixed reason. Warning 2101 (`ImageHostLoggingExtensions.cs`) has no message parameters, only the exception.
- The entry guard (`ValueKind != Object` → `continue`, placed before any property is read) closes every remaining path to `InvalidOperationException` from `TryGetProperty`. That leaves the root, the entries, and `GetString` on strings that are already decoded.

**Measurement.** The security consideration says the logged decoding error carries no remote text. That rests on library behavior, and the change now also logs it for strings in fields the service never reads. So I measured it on .NET SDK 11.0.100 with a file-based program in `/tmp/claude-0/-home-user-DockerUpdateGuard/706e9084-0cbd-583b-a79c-d9b87f2dff75/scratchpad/m/m.cs`, run as `dotnet run m.cs`. It calls `JsonDocument.Parse`, then `GetString()` on `"SECRETTEXT\ud800SECRET"` and `"abc\udc00def"`. Output:
```
InvalidOperationException: Cannot read incomplete UTF-16 JSON text as string with missing low surrogate. | inner: :
InvalidOperationException: Cannot read invalid UTF-16 JSON text as string. Invalid surrogate value: '0xDC00'. | inner: :
```
Neither message contains the surrounding remote text: at most the surrogate's code-unit value, and no inner exception. So the claim holds, and so does the matching sentence in `docs/areas/telemetry.md` line 125.

**Findings**

1. [NON-BLOCKING] *Security areas touched* is missing an area. The plan lists only "Failure messages and remote text". But it changes which exception warning 2101 logs: the new "not a JSON object" refusal, plus the decoding error now raised for fields the service doesn't read. It also edits `docs/areas/telemetry.md` *Credentials and external data*, the area document of "Logging and telemetry of external data" (`.squad/project.md`, *Security areas*). Smallest fix: add that area to the line, for example `Security areas touched: Failure messages and remote text (…); Logging and telemetry of external data (the exception warning 2101 logs for the .NET release index; no log call changes)`. Recommendation: fix now

## Security review

- Finding 1 (non-blocking, *Security areas touched* lacks "Logging and telemetry of external data"): accepted. The
  area now stands on the *Security areas touched* line with the wording Security proposed. The orchestrator wrote it
  and I confirm it unchanged: the change alters which exception warning 2101 logs and edits
  `docs/areas/telemetry.md`, the area document of that security area. No log call, message parameter or other part of
  the plan changes. Security measured the claim that the decoding error carries no remote text, so it stays in
  *Security considerations* as fact.
