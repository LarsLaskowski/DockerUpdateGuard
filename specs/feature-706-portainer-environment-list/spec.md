# Spec: An unknown Portainer environment lists the available ones

Source: Issue #706
Status: Draft

## Problem

An operator whose `Portainer:EndpointId` names an environment Portainer does not know reads only `Portainer
environment 1 not found; check Portainer:EndpointId of Docker instance 'Docker'` and has to find the right ID outside
the application. With an empty `EndpointId` and several environments the application already lists the IDs to choose
from; for a wrong ID, the more common mistake, it does not.

## Scenarios

"Today's message" is `Portainer environment <id> not found; check Portainer:EndpointId of Docker instance '<instance
name>'`; "the list format" is the one of the ambiguous-environment message
([Container actions](../../docs/areas/container-actions.md#configuration-and-mapping)): 10 entries at most by ascending
ID, cleaned and cut names, the ID alone for an empty name, `, …` when more exist or the count is unknown.

- S1: Given a configured `EndpointId` of `1` that Portainer answers 404 for, when the operator opens a runtime
  container page, then the *Container actions* panel shows `Portainer environment 1 not found; check
  Portainer:EndpointId of Docker instance 'Docker'. Available environments: 2 (docker-host), 3 (test)` and no action.
- S2: Given a configured `EndpointId` that is not all ASCII digits (`docker-host`), when the check runs, then the
  message is extended in the same way; no request for a single environment is sent.
- S3: Given the environment became unknown after the page was loaded, when the operator confirms an action, then the
  action is not sent, and the outcome and the recorded run carry the same extended message as S1.

## Errors and edge cases

- E1: More than 10 environments, or an unknown count (invalid `X-Total-Count`): the first 10 by ascending ID, then
  `, …`. A single listed environment is listed, never used in place of the configured one.
- E2: The list request answers non-success, fails to connect, runs out of time, or its answer is not a readable list:
  today's message, unchanged.
- E3: The list holds no environment (the Portainer user may see none), whatever count is reported: today's message,
  unchanged.
- E4: The caller cancels (the page is left, the application stops) during the list request: the check or action ends
  as a cancellation does today, not with today's message.
- E5: `EndpointId` is empty, and the one environment resolved from the list is then answered 404: today's message,
  no second list request.
- E6: Names with control characters, line breaks or excessive length: cleaned and cut as in the list format.

## Non-functional requirements

- N1: The list request uses the login of the running check, no second login, and only the time the environment check
  left of `RequestTimeoutSeconds`; for a non-digit value, where no environment check runs, it has that bound itself.
- N2: The list is requested at most once per check or action (transient failures are retried within the bound, as for
  every Portainer read), and only in the cases of S1 to S3. A successful check, any other failure and an empty
  `EndpointId` send exactly today's requests.
- N3: Beyond the cleaned names, the added text holds no remote text: no environment URL, other field, response body
  or error text, and no credential.
- N4: A failed list request (E2) is logged as a warning with the Docker instance name and the HTTP status or fixed
  failure reason. No environment name or URL is logged in any case.
- N5: No new configuration key.
- N6: The README row of `EndpointId` tells how to find the ID: open the environment in Portainer and read the ID from
  the browser's address bar. It names no menu label and no URL pattern and links no Portainer page (Q1).

## Acceptance criteria

- AC1: A configured `EndpointId` answered 404, with a readable list, gives today's message followed by `. Available
  environments: ` and the entries in the list format, e.g. `2 (docker-host), 3 (test)`; a single listed environment is
  listed and not used (S1, E1).
- AC2: More than 10 environments, or an unknown count, give the first 10 by ascending ID and `, …`; for the same list,
  the entries are identical to those of the ambiguous-environment message, cleaned and cut names included (E1, E6).
- AC3: A list request that answers non-success, fails to connect, times out or answers an unreadable body, and a list
  without entries, each give exactly today's message, without an exception (E2, E3).
- AC4: A non-digit `EndpointId` gives the extended message and sends the list request but no request for a single
  environment (S2).
- AC5: A successful check, a status request or environment check with another non-success answer, a connection error
  and an empty `EndpointId`, including E5, send the same requests as today; the cases of AC1 and AC4 send exactly one
  list request (N2, E5).
- AC6: Neither the message nor a log entry contains an environment URL, a credential, or a response body or error
  text; no log entry contains an environment name, and a failed list request logs the warning of N4 (N3, N4).
- AC7: The *Container actions* panel, the outcome of a confirmed action and its recorded run show the same extended
  message, and no action request is sent (S1, S3).
- AC8: The list request sends the authentication of the check without a second login, and ends when
  `RequestTimeoutSeconds`, counted from the start of the environment check (for a non-digit value: of the list
  request), has passed (N1).
- AC9: A cancellation by the caller during the list request ends the check with `Portainer connection error:
  cancelled` (E4).
- AC10: The README row of `EndpointId` says that the ID is read from the browser's address bar with the environment
  open in Portainer, without a menu label, URL pattern or link, and that an unknown ID makes the application list the
  available environments; no configuration key is added (N5, N6).

## Out of scope

- A connection status of Portainer per Docker instance outside the container page.
- Using a single listed environment when `EndpointId` is empty: the rule stays as it is.
- Any correction of the configured value by the application.

## Open questions

- Q1: How far may the README note on finding the ID rest on Portainer's own pages (exact labels, only the page's name
  and purpose, or a link to Portainer's guide)? Answered: by the Product Manager on 2026-12-22: the address bar only,
  no menu names or URL patterns, plus the hint that an unknown ID lists the available environments. With this choice
  the Product Manager confirmed that Portainer shows the ID there.
- Q2: Does the extension apply when the ID was resolved from the list (E5)? Answered: no; the issue limits it to a
  configured `EndpointId` and keeps the empty-`EndpointId` paths unchanged.
- Q3: Does the longer message fit the recorded run? Answered: yes; the run's error message is a `text` column without
  a length limit.

## Area documents

- [Container actions](../../docs/areas/container-actions.md): *Configuration and mapping* (the list format applies to
  both messages), *Capability check* (the extended message, when the list is requested, the fallback), *Actions* (the
  shared time bound), *Limits and errors* (the run may hold environment names in this case too, the log entries).

## Challenge notes

Challenge of `/home/user/DockerUpdateGuard/specs/feature-706-portainer-environment-list/spec.md` (mode spec).

The spec holds up on need, scope and its answered questions. Checked in `/home/user/DockerUpdateGuard/src/DockerUpdateGuard/Portainer/PortainerClient.cs` and the documents:
- **Need:** the not-found branch sends no list request today (`CheckEnvironmentAsync`).
- **One path:** the capability check and the action both go through `ProbeEnvironmentAsync`, so there is no sibling path to miss.
- **Q2:** an environment resolved from the list reaches the same not-found branch. E5 and AC5 are therefore needed, and are present.
- **Time bound:** `docs/areas/container-actions.md` says every request is bounded on its own. The spec already names that passage for an update.

I did not run any tests. My query for comments on issue #706 returned none.

Minor objections, written as instructions:

1. **minor: AC2 passes on a build that ignores a valid total count.**
   - Evidence: AC2 covers only "more than 10 environments, or an unknown count". The ambiguous formatter also adds `, …` when a valid `X-Total-Count` exceeds the number shown (`environmentCount = Math.Max(...)`, then `environmentCount.Value > shown.Count`). `PortainerClientTests.cs:2225` covers a total above the listed number for that message only.
   - Instruction: add to E1 and AC2 that a valid `X-Total-Count` larger than the number of listed environments (for example 2 listed, 5 reported) also ends the list with `, …`.
   - Why minor: the general phrase "when more exist" already implies it; only the criterion is loose.

2. **minor: "unreadable body" in AC3 can be read as invalid JSON only.**
   - Evidence: two other answers fail differently.
     - `[null]` deserializes into an array with a null entry. `OrderBy(e => e.Id)` or `e.Name` then throws a `NullReferenceException`.
     - An invalid charset makes `ExternalJson.ReadFromJsonAsync` throw `InvalidOperationException`, not `JsonException`.
     - A fallback that catches only HTTP, JSON and timeout errors would let both reach the outer catch in `CheckCapabilityAsync`. The operator would then read `Portainer connection error: unexpected error`, which is worse than today's message.
   - Instruction: state in E2 and AC3 that any failure of the list request or of reading its answer, except the caller's cancellation, gives today's message. Name a list with a null entry and an invalid charset as cases.
   - Why minor: E2 already intends this ("not a readable list").

3. **minor: AC8 does not say what happens when the environment check used up the whole bound.**
   - Evidence: `PortainerRequestBounds.RunAsync` passes the bound to `new CancellationTokenSource(bound, _timeProvider)`. A computed remainder can be zero or negative when the 404 arrives at the limit. The constructor rejects a negative delay, except exactly -1 ms, which means no limit.
   - Instruction: state in N1 and AC8 that with no time left the result is today's message, without an exception and without an unbounded request. The plan must handle a remainder of zero or less explicitly.
   - Why minor: E2 ("runs out of time") gives the outcome; only the boundary is untested.

4. **minor: AC9 covers the capability check only, while E4 also promises it for an action.**
   - Evidence: `ExecuteContainerActionAsync` has its own catch and answers `Action '<action>' failed: cancelled`. During shutdown `ContainerActionService` records the run as *cancelled* whatever that message is, so a service test alone would not notice a client that swallows the cancellation.
   - Instruction: extend AC9 with the client's action result, `Action '<action>' failed: cancelled`, for a cancellation during the list request.
   - Why minor: the same code path serves both; only the criterion is incomplete.

5. **minor: a released decision record states something this change makes untrue, and the spec does not mention it.**
   - Evidence: `docs/decisions/0010-portainer-environment-is-used-only-when-unambiguous.md`, *Consequences*: "a configured `EndpointId` skips it" (the environment list). The commit that added the record is contained in tags v1.3.8 to v1.4.0, so it is released and append-only (`docs/decisions/README.md`, lines 30-46).
   - Instruction: do not edit 0010. Decide in the plan whether a new record amends it (naming 0010 under *Supersedes* with one sentence on what it amends) or whether the area document alone is enough, and give the reason. The rule 0010 decided, never choosing an environment silently, stays intact (E1, AC1).
   - Why minor: it is a documentation step and does not change the behavior to build.
