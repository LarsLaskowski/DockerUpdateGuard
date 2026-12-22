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
| 12 | The five C# files the change edits carry no analyzer diagnostic today | *Analyzer gate* on a scratch copy with a comment edit in each: 0 diagnostics, in unchanged files too (`PortainerRequestBounds.cs` among them) | confirmed |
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
| AC5 | `PortainerClientCheckCapabilityAsyncWithResolvedEnvironmentUnknownRequestsListOnceAsync` (deferred; `EndpointId` empty and whitespace only), `PortainerClientCheckCapabilityAsyncWhenEnvironmentCheckBreaksOffReportsConnectionErrorWithoutListAsync` (deferred; `GET /api/endpoints/<id>` throws a transport error, or its bound elapses: today's `Portainer connection error: <fixed reason>` and no list request); existing, extended by "no list request": `PortainerClientCheckCapabilityAsyncWhenEnvironmentCheckFailsReportsCheckFailedWithStatusAsync`, `PortainerClientCheckCapabilityAsyncWhenStatusRequestFailsReturnsUnsupportedAndLogsWarningAsync`; existing, unchanged: `PortainerClientCheckCapabilityAsyncWithEndpointIdDoesNotRequestEnvironmentListAsync`, `PortainerClientExecuteContainerActionAsyncWithEndpointIdDoesNotRequestEnvironmentListAsync`; the single list request of AC1 and AC4 is asserted in their tests | `PortainerClientTests.cs` |
| AC6 | `PortainerClientCheckCapabilityAsyncWithUnknownEndpointIdKeepsUrlsAndCredentialsOutOfMessageAndLogAsync` (list entries with `Name`, `URL` and `PublicURL`; no log entry holds an environment name), `PortainerClientCheckCapabilityAsyncWhenEnvironmentListFailsLogsFixedReasonAsync` (HTTP 500 gives 3313; invalid JSON and a transport error with a secret in its text give 3314 with the fixed reason and no exception) | `PortainerClientTests.cs` |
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
- **Not found.** For a 404 or a non-digit value the method returns today's message when `EndpointId` is empty or
  whitespace only (E5; `string.IsNullOrWhiteSpace`, as in `ResolveEndpointAsync`); otherwise it appends the result of `DescribeAvailableEnvironmentsAsync`: `. Available environments: <entries>`, or an
  empty string.
- **Fallback.** The environment check itself stays outside the `try`, so its own failure is reported as today.
  `DescribeAvailableEnvironmentsAsync` gets the bound's token and the caller's token. Request, reading and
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
| DockerUpdateGuard | `src/DockerUpdateGuard/Portainer/PortainerRequestBounds.cs` | type summary only: requests of one step may share a deadline; the comment "Every request runs under its own bound" in `PortainerClient.cs` likewise |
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
- `README.md`, row `RequestTimeoutSeconds`: unchanged; it still bounds each request, and the shared bound stands in the
  area document the row links.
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

## Challenge

1. AC5 has no test for a connection error or timeout of the environment check itself (minor): accepted. Its row names
   the test, deferred because it passes today; *Approach* keeps the environment check outside the `try`.
2. "`EndpointId` is empty" must mean `string.IsNullOrWhiteSpace` (minor): accepted, in *Approach* and as a case of the E5
   test.
3. Two code comments and one README row become untrue (minor): accepted for the comments, both in *Affected projects and
   types*. The README row stays: no request gets more than the value it states, and the row links the area document
   that states the exception.

## Security review

Approved on cd82c35 without a blocking finding; the shared bound, the fallback and the cancellation filter were measured
there against a loopback server.

1. AC6 names no check that environment names stay out of the log (non-blocking, fix now): accepted. The AC6 row now
   lists the check.
2. Observation, no change: the shared retry handler logs the exception of a retried transport failure (EventId 3501),
   as for every Portainer read. AC6's "error text" is therefore checked on the entries `PortainerClient` writes for the
   list request (3313, 3314).
