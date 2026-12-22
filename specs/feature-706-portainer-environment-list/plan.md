# Plan: An unknown Portainer environment lists the available ones

Source: Issue #706 | [spec.md](spec.md)
Tier: standard — a behavior change of an error path that adds a read request and creates, changes or removes no security control
Security areas touched: Failure messages and remote text; Container actions; Logging and telemetry of external data

## Problem / root cause

See [spec.md](spec.md): an unknown configured `EndpointId` names no alternative.

## Verified facts

Paths are under `src/DockerUpdateGuard/` unless they say otherwise.

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | A 404 or a non-digit ID returns the fixed message, without a list request | `Portainer/PortainerClient.cs` 326-339 | confirmed |
| 2 | Capability check and action share this path | `ProbeEnvironmentAsync`, called at 743 and 786 | confirmed |
| 3 | An environment resolved from the list reaches the same not-found branch (E5) | `PortainerClient.cs` 495-503 | confirmed |
| 4 | The ambiguous message holds entry formatting, limit and `, …` rule in one method | `PortainerClient.cs` 190-222 | confirmed |
| 5 | `TryReadTotalCount` leaves the count null when it returns false | `PortainerClient.cs` 123-142 | confirmed |
| 6 | An invalid character set raises `InvalidOperationException`, invalid JSON `JsonException` | `Infrastructure/ExternalJson.cs`, `ReadFromJsonAsync` | confirmed |
| 7 | `RunAsync` starts one timer per call and links the caller's token | `Portainer/PortainerRequestBounds.cs` | confirmed |
| 8 | Both callers' outer catch maps a cancelled caller token to `cancelled` | `PortainerClient.cs` 745-750, 803-808; `Infrastructure/FailureReason.cs` | confirmed |
| 9 | EventId 3313 logs a non-success list answer with instance name and status only; 3314 is unused | `Portainer/PortainerClientLogging.cs`; search for `EventId = 33` | confirmed |
| 10 | The run's error message has no length limit | `src/DockerUpdateGuard.Data/Configurations/ContainerActionRunConfiguration.cs` 43-44 | confirmed |
| 11 | Record 0010 is released | the file exists in tags v1.3.9 and v1.4.0 | confirmed |
| 12 | The five C# files the change edits carry no analyzer diagnostic today | *Analyzer gate* on a scratch copy with a comment edit in each: 0 diagnostics | confirmed |
| 13 | Portainer shows the environment ID in the address bar | Product Manager, 2026-12-22 (spec, Q1) | confirmed |
| 14 | `SequenceHttpMessageHandler` rewrites every body as UTF-8 and answers 404 for a URL without a response | `src/Tests/DockerUpdateGuard.Tests/Helper/SequenceHttpMessageHandler.cs` | confirmed |

## Tests per criterion

"Deferred": passes on today's code, so it is written in step 6. All names in `PortainerClientTests.cs` start with
`PortainerClient`; every client test of a failing list also asserts that the list was requested exactly once, so it
fails first.

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `PortainerClientCheckCapabilityAsyncWithUnknownEndpointIdListsAvailableEnvironmentsAsync` (several environments; one environment, not used) | `PortainerClientTests.cs` |
| AC2 | `PortainerClientCheckCapabilityAsyncWithUnknownEndpointIdListsSameEntriesAsAmbiguousMessageAsync` (12 environments; 2 listed with a total of 5; an invalid total; names to clean, to cut, and empty) — each row asserts the literal entries and compares them with those of the ambiguous message for the same list | `PortainerClientTests.cs` |
| AC3 | `PortainerClientCheckCapabilityAsyncWhenEnvironmentListIsUnusableKeepsNotFoundMessageAsync` (HTTP 500, invalid JSON, invalid character set, `null`, `[]`, `[]` with a total of 5, `[null]`), `PortainerClientCheckCapabilityAsyncWhenEnvironmentListConnectionFailsKeepsNotFoundMessageAsync` | `PortainerClientTests.cs` |
| AC4 | `PortainerClientCheckCapabilityAsyncWithNonDigitEndpointIdListsEnvironmentsWithoutEnvironmentCheckAsync` (`docker-host`, `1/../../users`) | `PortainerClientTests.cs` |
| AC5 | `PortainerClientCheckCapabilityAsyncWithResolvedEnvironmentUnknownRequestsListOnceAsync` (deferred); existing, extended by "no list request": `PortainerClientCheckCapabilityAsyncWhenEnvironmentCheckFailsReportsCheckFailedWithStatusAsync`, `PortainerClientCheckCapabilityAsyncWhenStatusRequestFailsReturnsUnsupportedAndLogsWarningAsync`; existing, unchanged: `PortainerClientCheckCapabilityAsyncWithEndpointIdDoesNotRequestEnvironmentListAsync`, `PortainerClientExecuteContainerActionAsyncWithEndpointIdDoesNotRequestEnvironmentListAsync`; the single list request of AC1 and AC4 is asserted in their tests | `PortainerClientTests.cs` |
| AC6 | `PortainerClientCheckCapabilityAsyncWithUnknownEndpointIdKeepsUrlsAndCredentialsOutOfMessageAndLogAsync` (list entries with `URL` and `PublicURL`), `PortainerClientCheckCapabilityAsyncWhenEnvironmentListFailsLogsFixedReasonAsync` (HTTP 500 gives 3313; invalid JSON and a transport error with a secret in its text give 3314 with the fixed reason and no exception) | `PortainerClientTests.cs` |
| AC7 | `ContainerActionServiceGetAvailabilityAsyncWhenCapabilityUnsupportedShowsItsMessageWithoutActionsAsync`, `ContainerActionServiceExecuteAsyncWhenEnvironmentUnknownRecordsFailedWithoutActionRequestAsync` (both adapted to the extended message); `RuntimeContainerDetailRendersOfferedActionsOrAvailabilityMessageAsync` (row `Unsupported` adapted, a pin) | `ContainerActionServiceTests.cs`, `RuntimeContainerDetailTests.cs` |
| AC8 | `PortainerClientCheckCapabilityAsyncWithUnknownEndpointIdListsUnderBoundAndLoginOfTheCheckAsync` (404: no further bound starts between check and list; non-digit: the list starts one of 20 seconds; one login, the list carries its bearer token), `PortainerClientCheckCapabilityAsyncWhenEnvironmentListTimesOutKeepsNotFoundMessageAsync` | `PortainerClientTests.cs` |
| AC9 | `PortainerClientCheckCapabilityAsyncWhenCallerCancelsDuringEnvironmentListReportsCancelledAsync`, `PortainerClientExecuteContainerActionAsyncWhenCallerCancelsDuringEnvironmentListReportsCancelledAsync` | `PortainerClientTests.cs` |
| AC10 | check: Reviewer compares the README row of `EndpointId` with N6 and confirms that the diff adds no configuration key | — |

## Approach

All in `PortainerClient`, private unless *Signatures* lists it:

- **One formatter.** The entry part of `FormatAmbiguousEnvironmentsMessage` (order, limit, names, `, …`) moves to
  `FormatEnvironmentList(endpoints, environmentCount)`, which returns the joined entries, empty for none. The ambiguous
  message keeps its text byte for byte. The two constants' summaries no longer say "ambiguity message".
- **One reader.** `ReadEnvironmentListAsync(response, token)` returns the entries, the environment count (null when
  unknown) and the valid reported total, moved out of `ResolveListedEndpointAsync`, which uses it with unchanged results
  and log values (fact 5).
- **One bound.** `CheckEnvironmentAsync` becomes an instance method. Its whole body, the environment check and the list
  request, runs in one `bounds.RunAsync(bounds.RequestTimeout, …)`; no remaining time is computed and there is no second
  `RunAsync`, so a zero, negative or infinite remainder cannot occur. For a non-digit value the bound starts with the
  list request.
- **Not found.** For a 404 or a non-digit value the method returns today's message when `EndpointId` is empty (E5);
  otherwise it appends the result of `DescribeAvailableEnvironmentsAsync`: `. Available environments: <entries>`, or an
  empty string.
- **Fallback.** `DescribeAvailableEnvironmentsAsync` gets the bound's token and the caller's token. Request, reading and
  formatting lie inside one `try`, so a null entry is covered. A non-success answer logs 3313. `catch (Exception ex) when
  (callerToken.IsCancellationRequested == false)` logs 3314 with `FailureReason.FromException` and returns the empty
  string; the exception object is not logged. When the caller cancelled, the exception leaves the method and the
  existing outer catch answers `cancelled` (fact 8). An empty list logs nothing.
- **Bound test seam.** The tests observe the bound through the injected `TimeProvider`: `WaitRecordingTimeProvider`
  counts the timers started when each request arrives.

Layout of the message: one sentence appended to today's message, as AC1 words it; no other output changes.

Early draft PR: no

## Options considered

- **List after the not-found answer, both under one bound** — chosen.
- **A computed remainder, or a full second bound, for the list request** — the remainder needs a guard against zero and
  negative values; a second bound doubles the wait, which the issue excludes.
- **List first and look the ID up in it** — changes the requests of every successful check, which AC5 excludes.
- **Name the list failure in the message** — the issue excludes a second error; it is logged.

Reasoning: record 0103.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `src/DockerUpdateGuard/Portainer/PortainerClient.cs` | *Approach* |
| DockerUpdateGuard | `src/DockerUpdateGuard/Portainer/PortainerClientLogging.cs` | EventId 3314 |
| DockerUpdateGuard.Tests | the three files of *Test files* | new and adapted tests |

## Signatures (for the Dev's skeleton)

In `PortainerClientLogging`, a warning with EventId 3314 and the message `Portainer environment list could not be read
for Docker instance {DockerInstanceName}: {Reason}`:

- `public static partial void PortainerEnvironmentListUnreadable(this ILogger logger, string dockerInstanceName, string reason)`

The logging generator writes its body, so the skeleton already holds it for real; no planned test is deferred for it.

## Test files

All under `src/Tests/DockerUpdateGuard.Tests/`, all by the Tester:

- `PortainerClientTests.cs` — new tests as above. Adapted:
  `PortainerClientCheckCapabilityAsyncWithUnknownEndpointIdReportsEnvironmentNotFoundAsync` counts every request besides
  the status request; it now counts only requests below `/api/endpoints/`. Its message stays, since its list request is
  answered 404 (fact 14). The invalid character set needs `DelegateHttpMessageHandler`, since the
  sequence handler rewrites the body as UTF-8.
- `ContainerActionServiceTests.cs` — `AnswerPortainerAsync` answers `GET /api/endpoints` with a list; the two tests of
  AC7 expect the extended message. Every other test there configures environment 7 and sends no list request.
- `RuntimeContainerDetailTests.cs` — the `Unsupported` row and `CreateAvailability` carry the extended message.

Call sites of a changed signature: none (only private members change). Files no unit test can cover: none.

## Areas

- `docs/areas/container-actions.md (+170 words)`

## Documentation updates

Owner: Dev, after the code is green.

- `docs/areas/container-actions.md`:
  - *Configuration and mapping*: the entry rules (limit, order, `, …`, names, no URLs, only what the user may see) apply
    to both messages; "any other value counts as an unknown environment" stays.
  - *Capability check*: the not-found item gets the extended message, when the list is requested (once, only for a
    configured `EndpointId`), the unchanged message when the list is unusable or empty, and "sends no environment
    request" becomes "no request for a single environment".
  - *Actions*: in the `RequestTimeoutSeconds` item, the list after an unknown environment shares the bound of the
    environment check.
  - *Limits and errors*: the run can hold environment names in this case too; "Two warnings" becomes three, with 3314
    (instance name and fixed reason) and 3313 for both list requests.
  - *Related decisions*: 0103.
- `docs/ARCHITECTURE.md`, client table, row `PortainerClient`: "each request runs under its own deadline" gets the
  exception of the environment list after an unknown environment, with a link to 0103.
- `README.md`, row `EndpointId`: an unknown ID disables the actions and the message lists the available environments;
  the ID is read from the browser's address bar with the environment open in Portainer (N6: no label, pattern or link).
- `INSTALL.md`, `DOCKER.md`: none, they quote neither key nor message. No changelog file exists; the pull request
  carries its release-notes label.

## Architecture check

"Expected failures carry a fixed reason, never an error's own text" holds: the message gains only cleaned names, the
log only the fixed reason. No sign-in, layering or data model change.

## Security considerations

- [x] Limits on parsed input: names are cut to 64 UTF-16 units after decoding and 10 entries are shown, as in the
  ambiguous message; the response body has no size limit, as for the existing list request.
- [x] Exceptions that reach a user-visible message: none new. Every failure of the list yields today's message; the
  caller's cancellation yields the fixed `cancelled`.
- The configured value still reaches a URL path only when it is all ASCII digits; the list path is constant.
- The message is rendered HTML-encoded, as before.

## Decision records

- `docs/decisions/0103-an-unknown-portainer-environment-lists-the-available-ones.md` (Proposed), amends the released
  0010, which stays unedited

## Out of scope / follow-ups

As in the spec; no follow-up issue.

## Security notes

Security plan review, #706, head cd82c35 (spec.md and plan.md, checked against the code, the area documents and records 0010 and 0103).

**Result:** no blocking findings, one non-blocking.

**Tier `standard`: correct.** No security control is created, changed or removed:
- The ASCII-digit guard for the request path stays, and the list path is a constant.
- TLS, authentication and login handling are untouched.
- A listed environment is never used in place of the configured one.

The three security areas listed are the ones touched.

**Checked by reading**
- **Remote text in the message:** only IDs (`int`) and names reach it. Names go through the existing `FormatEnvironmentName`, which replaces control, format, line-separator and paragraph-separator characters and cuts at 64 units. At most 10 entries are shown. `PortainerEndpointItem` reads only `Id` and `Name`, so no URL can leak.
- **Where the message goes:**
  - `RuntimeContainerDetail.razor` renders it as normal encoded Razor text; there is no `MarkupString` in the project.
  - It is stored in the run's `ErrorMessage`.
  - `ContainerActionService` neither logs it nor puts it into a span tag.
- **Logging:** 3313 carries the instance name and the status. 3314 carries the instance name and a fixed `FailureReason`. No exception raised on the list path is a `ReportableException`, so no error text can pass through.
- **Who sees the names:** the same UI audience as the ambiguous-environment message. The plan updates the area document for the names now stored in runs in this case too.
- **Exceptions:** a failure or timeout of the environment check itself stays outside the new `try`, so it is reported as today. Only the list part falls back.
- **Response size:** the list body has no size limit, as for the existing list request. It comes from the same configured server and is bounded by time, so it is no new defect.

**Measured: shared bound, fallback and cancellation filter**

I ran `dotnet run` (SDK 11.0.101) on a scratch console project outside the repository. A real `HttpClient` with infinite timeout called a loopback TCP server. The first request was answered 404 after 600 ms, followed by the list. Both ran under one 2 s `CancellationTokenSource(TimeSpan, TimeProvider)` linked to a caller token, with the plan's `catch … when (caller.IsCancellationRequested == false)`. Output:

```
ok: list: 2 (a), 3 (b) at 663 ms
stalled body, bound: fallback TaskCanceledException at 2004 ms
stalled body, caller cancels: escaped TaskCanceledException callerCancelled=True at 1199 ms
[null]: fallback NullReferenceException at 603 ms
bad charset: fallback InvalidOperationException at 605 ms
lone surrogate: fallback JsonException at 604 ms
invalid: fallback JsonException at 604 ms
```

- The bound counts from the start of the environment check and also ends a stalled body read.
- Every malformed list reaches the fallback.
- The caller's cancellation escapes to the outer catch.
- This used the framework's `ReadFromJsonAsync` directly, not the project's `ExternalJson` wrapper, and no retry handler. By reading, the wrapper only replaces the exceptions, and the retry handler passes the token to its delay.

**Findings**

1. [NON-BLOCKING, verbatim] `specs/feature-706-portainer-environment-list/plan.md`, *Tests per criterion*, row AC6. AC6 and N4 require that no log entry contains an environment name, but the row describes the test only by list entries with `URL` and `PublicURL`, and the test name covers only URLs and credentials. No other row names a check that names stay out of the log in the new case, so a build that logs them could pass the listed tests. The spec already requires this, so no criterion changes.
   - Replace: ``(list entries with `URL` and `PublicURL`)``
   - With: ``(list entries with `Name`, `URL` and `PublicURL`; no log entry holds an environment name)``

   Recommendation: fix now

**Observation for the Reviewer (no change required):** the shared `TransientHttpRetryHandler` logs the exception of a retried transport failure (EventId 3501), for this list request as for every Portainer read. N2 keeps that behavior and `docs/areas/telemetry.md` allows a failed call's exception to name a host. Read AC6's "no error text in a log entry" as applying to the entries `PortainerClient` writes for the list request (3313, 3314).

## Challenge notes

Mode plan, issue #706. The plan holds up: it fixes the right thing, and the one-bound, fallback and formatter design matches the code. I checked these points:

- **Verified facts:** I read the source for 1-10 and 14 and found no contradiction. I did not re-run 11 and 12. 13 is the Product Manager's word.
- **Failing list requests:** `[null]`, an invalid character set and a timeout all end inside the planned `try`.
- **Leaks:** `ContainerActionService` neither logs nor tags the message.
- **Existing tests:** a search for the old text finds it asserted exactly only in the three test files the plan names.

Objections, all minor, written as instructions for *Challenge notes*:

1. **minor (Tester): AC5 has no test for a connection error or timeout of the environment check itself.**
   - AC5 names "a connection error", but its row in *Tests per criterion* lists no such test.
   - Existing tests do not cover it. `RunFailingCapabilityAsync` (`src/Tests/DockerUpdateGuard.Tests/PortainerClientTests.cs` 2985-3009) throws on the first request. `PortainerClientCheckCapabilityAsyncWhenRequestTimesOutReportsTimedOutAsync` (1865-1880) has rows only for login and status.
   - The plan now puts the environment check and the list request into one `RunAsync` body. A build whose `try` also encloses `GET /api/endpoints/<id>` would report an unreachable or slow Portainer as "not found", and no planned test would catch it.
   - Instruction: add a test in which `GET /api/endpoints/<id>` throws a transport error, and one in which its bound elapses. Assert today's `Portainer connection error: <fixed reason>` and that no `GET /api/endpoints` is sent. Both pass on today's code, so they are pins or deferred.
   - Why minor: the approach itself is right; only the safety net is missing.

2. **minor (Dev, Tester): "`EndpointId` is empty" must mean `string.IsNullOrWhiteSpace`.**
   - `ResolveEndpointAsync` treats a whitespace-only value as not configured and resolves the environment from the list (`src/DockerUpdateGuard/Portainer/PortainerClient.cs`, `string.IsNullOrWhiteSpace(configuredEndpointId) == false`).
   - The plan's *Not found* bullet says only "when `EndpointId` is empty". With `IsNullOrEmpty`, a value of `" "` whose resolved environment answers 404 would send a second list request, against E5 and N2.
   - Instruction: use the same `IsNullOrWhiteSpace` condition in `CheckEnvironmentAsync`, and give the deferred E5 test a whitespace row beside the empty one.
   - Why minor: a one-word precision in the condition.

3. **minor (Dev): two code comments and one README row become untrue, and the plan does not list them.**
   - `src/DockerUpdateGuard/Portainer/PortainerRequestBounds.cs` line 4 says "Runs the requests of one Portainer operation, each under its own deadline". `PortainerClient.cs` line 677 says "Every request runs under its own bound, see PortainerRequestBounds". After the change, the environment check and the list share one bound.
   - `README.md` line 229 (`RequestTimeoutSeconds`: "Timeout for each Portainer request") has the same problem. The plan corrects this statement only in `docs/ARCHITECTURE.md` and `docs/areas/container-actions.md`.
   - Instruction: reword both comments to allow for requests that share a bound. In the README row, either add the exception briefly or leave the detail to the area document it already links. `PortainerRequestBounds.cs` then becomes a changed file and falls under the analyzer gate.
   - Why minor: wording only, no behavior.
