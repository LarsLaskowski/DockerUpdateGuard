# Plan: Name the step and the setting in a registry image configuration timeout

Source: Issue #703
Tier: standard — the text of a stored and displayed failure changes and the detail pages gain a conditional line; no security control changes.
Security areas touched: Registry and Docker Scout calls; Failure messages and remote text; Logging and telemetry of external data

## Problem / root cause

`ExecuteAsync` in `DockerHubClient.cs` (1044) and `OciRegistryClient.cs` (1074) reports every error as
`{failureMessage}: {FailureReason}`. For `GetImageConfigurationAsync` the failure message holds the full reference with
its digest, and at that point nothing knows which request timed out or which setting bounds it.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Both clients build the reported message as the issue says | `DockerHubClient.cs` 1503–1505, `OciRegistryClient.cs` 1435–1437, both `ExecuteAsync` | confirmed |
| 2 | Issue: OCI lines 1236 and 1285 are timeout messages too | 1236 is the fallback for a result without a message; 1285 is the prefix of an HTTP error status. Neither reports a timeout | refuted |
| 3 | Issue: `<n>` is one budget for the whole lookup | `RequestDeadlineHandler` starts a new deadline per `SendAsync`, `HttpClient.Timeout` is per request too; `registries.md` (*Request timeout*) says "one request", with its retries and body. So a lookup may last several times `<n>`, and the new text is true per step | refuted |
| 4 | Both clients take the setting `DockerHub:RequestTimeoutSeconds`, fixed at startup | `ServiceCollectionExtensions.cs` 86–103; `registries.md`, *Configuration reload* | confirmed |
| 5 | A parsed reference always has a tag | `ImageReferenceParser.Parse` falls back to `latest`; `ImageReference.Tag` defaults to it | confirmed |
| 6 | The log keeps the full reference | both `ExecuteAsync` log `targetName` = `FullReference` (events 3213, 2100) | confirmed |
| 7 | `FailureReason` gives a `TimeoutException` the same reason as a cancelled request | `FailureReason.cs` 60–71 | confirmed |
| 8 | A deadline and an `HttpClient` timeout both surface as `OperationCanceledException` | `RequestDeadlineHandler.cs`; existing tests `DockerHubClientCallTimeoutReturnsTimedOutAsync`, `OciRegistryClientTokenBodyStalledReturnsTimedOutAsync` | confirmed |
| 9 | The message reaches scan run and page unchanged, one message per line | `RegistryBaseImageResolver.MapConfigurationFailure`; `ImageScanOrchestrator.cs` 492; `ScanRunCompletion` joins with `Environment.NewLine`; the column is `text` | confirmed |
| 10 | *Latest scan* is one shared view of both image pages | `ImageDetailView.razor` 42–56 | confirmed |
| 11 | The changed C# files carry no diagnostic today, and the new types below raise none | `analyzer-check.py` in a scratch worktree with both clients touched and the two types added: 0 | confirmed |

## Acceptance criteria

- AC1: A request timeout of `DockerHubClient.GetImageConfigurationAsync` answers *failed* with
  `Reading the image configuration of '<registry>/<repository>:<tag>' timed out after <n> seconds while <step> (DockerUpdateGuard:DockerHub:RequestTimeoutSeconds)`,
  `<step>` being `requesting the registry token`, `fetching the manifest` (the index and the platform manifest) or
  `fetching the configuration blob`, whether the headers or the body did not arrive in time.
- AC2: `OciRegistryClient.GetImageConfigurationAsync` answers with the same text and steps; a timeout of the bearer
  token request is the token step, whichever request was challenged.
- AC3: The message contains no digest and is at most 160 characters longer than `<registry>/<repository>:<tag>`; the
  warning (3213, 2100) names the full reference with its digest.
- AC4: Every other failure of the lookup, and a timeout of every other call of the two clients (an OCI tag lookup whose
  token request times out included), keeps its message; the caller's cancellation is still thrown.
- AC5: On My Image and Observed Image detail, *Latest scan* shows
  `Increase DockerUpdateGuard:DockerHub:RequestTimeoutSeconds (applies after a restart) or check the connection to the registry and its token service.`
  once, directly below the scan message, exactly when a line of that message has the fixed start and end of AC1's
  text. The Trivy timeout, the old text and an empty message show none.
- AC6: The area documents state the new message, its scope and the guidance, and record 0104 explains the choice.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `DockerHubClientImageConfigurationRequestTimeoutNamesStepAsync` (rows: token, manifest, platform manifest, blob), `DockerHubClientImageConfigurationStalledBodyNamesStepAsync` (same rows) | `DockerHubClientImageConfigurationTimeoutTests.cs` |
| AC2 | `OciRegistryClientImageConfigurationRequestTimeoutNamesStepAsync` (rows: manifest, token of the manifest, platform manifest, blob, token of the blob), `OciRegistryClientImageConfigurationStalledBodyNamesStepAsync` (rows: token, manifest, blob) | `OciRegistryClientImageConfigurationTimeoutTests.cs` |
| AC3 | `DockerHubClientImageConfigurationTimeoutLeavesDigestToLogAsync`, `OciRegistryClientImageConfigurationTimeoutLeavesDigestToLogAsync`, `ImageConfigurationTimeoutDescribeFailureLongestReferenceStaysWithinLimit` (registry 200, repository 300, tag 200, digest 255 characters, 300 seconds) | the two files above, `ImageConfigurationTimeoutTests.cs` |
| AC4 | `ImageConfigurationTimeoutDescribeFailureOtherFailureKeepsMessage`; kept unchanged: `OciRegistryClientTokenBodyStalledReturnsTimedOutAsync`, `DockerHubClientCallTransportErrorReturnsConnectionFailedAsync`, `OciRegistryClientCallCallerCancelledThrowsOperationCanceledExceptionAsync`, `DockerHubClientCallCallerCancelledThrowsOperationCanceledExceptionAsync` | `ImageConfigurationTimeoutTests.cs`, `DockerHubClientTests.cs`, `OciRegistryClientTests.cs` |
| AC5 | `ImageConfigurationTimeoutIsReportedInRecognizesOnlyItsMessage` (rows: the message alone; as second line after CRLF and LF; Trivy timeout; old text; start without end; end without start; null; empty), `MyImageDetailRegistryTimeoutShowsGuidance`, `ObservedImageDetailRegistryTimeoutShowsGuidance`, `ObservedImageDetailOtherScanMessageShowsNoGuidance` | `ImageConfigurationTimeoutTests.cs`, `MyImageDetailRenderTests.cs`, `ObservedImageDetailRenderTests.cs` |
| AC6 | check: the Reviewer compares the documents and record 0104 with the diff in step 8 | — |

## Approach

- `ImageConfigurationTimeout` (new) owns every fixed text: the three steps, the setting name (from
  `DockerUpdateGuardOptions.SectionName`), the message's start and end, the guidance. Composing and recognizing the
  message use the same constants.
- `RunStepAsync` runs one step and rethrows an `OperationCanceledException` as `RegistryStepTimeoutException` when the
  caller's token is not cancelled. The type derives from `TimeoutException`, so an enclosing step lets it pass (the
  innermost step wins) and every other call still maps it to the same fixed reason.
- `DescribeFailure` returns the new text when it gets a reference and a `RegistryStepTimeoutException`, otherwise
  `{failureMessage}: {reason}`. `reason` stays `FailureReason.FromException(...)`; `FailureReason` does not change.
- Both private `ExecuteAsync` get a last optional parameter `ImageReference? configurationReference = null` and build
  their failed result with `DescribeFailure`. Only the two `GetImageConfigurationAsync` pass it, with their failure
  message unchanged for the other errors.
- Docker Hub: the lambda of `GetImageConfigurationAsync` wraps its three awaited calls, one step each.
- OCI: `GetImageConfigurationCoreAsync` wraps `GetManifestMetadataAsync` and `ReadConfigurationBlobAsync`;
  `SendRegistryRequestAsync` wraps `GetBearerTokenAsync`, for all callers.
- `ImageDetailView.razor`: after the scan message, in the same `dd`, when `IsReportedIn(Detail.LatestScanMessage)`, a
  `<span class="table-secondary dug-message-text">` with the guidance: a muted line that wraps, since the setting name
  is wider than the column. *Scan history* and the list pages show the message only.
- No new resource bound. The longest method touched stays below ones that pass the *Analyzer gate* today.

Early draft PR: no

## Options considered

1. Mark the timeout with its step by an exception type, compose the text for this lookup only — chosen.
2. Pass the step through the OCI methods — four signatures grow, two to the limit of seven parameters.
3. Name the setting without the step — leaves token service and registry indistinguishable.
4. Extend the shared fixed reason — changes every integration; the issue excludes it.
5. Store the failure kind on the scan run for the guidance — a migration for one line of help; recognizing the fixed
   text is chosen instead.
6. A shortened digest in the message — redundant beside the tag (fact 5); the issue prefers leaving it out.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| `DockerUpdateGuard` | `Images/Helper/ImageConfigurationTimeout.cs` | new |
| `DockerUpdateGuard` | `Images/RegistryStepTimeoutException.cs` | new |
| `DockerUpdateGuard` | `DockerHub/DockerHubClient.cs`, `Images/OciRegistryClient.cs` | steps, message |
| `DockerUpdateGuard` | `Components/Common/ImageDetailView.razor` | guidance line |

## Signatures (for the Dev's skeleton)

In `DockerUpdateGuard.Images`, `public sealed class RegistryStepTimeoutException : TimeoutException` (public: S3871):

- `public RegistryStepTimeoutException(string stepDescription, Exception innerException)`, message
  "The registry request timed out while " and the step
- `public string StepDescription { get; }` (not `Step`: CA1716)

In `DockerUpdateGuard.Images.Helper`, `internal static class ImageConfigurationTimeout`:

- `public const string TokenStep`, `public const string ManifestStep`, `public const string ConfigurationBlobStep`,
  `public const string Guidance` — real values in the skeleton
- `public static async Task<T> RunStepAsync<T>(string stepDescription, Func<Task<T>> operation, CancellationToken cancellationToken)`
- `public static string DescribeFailure(string failureMessage, string reason, Exception exception, ImageReference? configurationReference)`
- `public static bool IsReportedIn(string? scanMessage)`

The skeleton does not call them from the clients or the view yet, so existing tests stay green.

## Test files

New in `src/Tests/DockerUpdateGuard.Tests/`: `ImageConfigurationTimeoutTests.cs`,
`DockerHubClientImageConfigurationTimeoutTests.cs`, `OciRegistryClientImageConfigurationTimeoutTests.cs` (the existing
client test files hold over 3,600 lines). Extended: `MyImageDetailRenderTests.cs`, `ObservedImageDetailRenderTests.cs`.
Header timeouts through `DelegateHttpMessageHandler`, stalled bodies through `DeadlineTimerRecorder`; no new double.

Adapted by the Tester in step 5, because they pin the old text: the row `ImageConfiguration` of
`DockerHubClientCallTimeoutReturnsTimedOutAsync` goes (AC1 covers it); the row `Configuration` of
`OciRegistryClientCallTimeoutReturnsTimedOutAsync` expects the new text with the manifest step.

Changed call sites in tests: none. Files no unit test can cover: none.

## Areas

- `docs/areas/registries.md` (+130 words): *Limits and errors*, *Related decisions*
- `docs/areas/integration-failures.md` (+45 words): *Fixed failure reasons*
- `docs/areas/detail-pages.md` (+45 words): *Image detail pages*

## Documentation updates

By the Dev, after the code is green:

- `docs/areas/registries.md`: in the *Limits and errors* item that states `<call message>: <reason>`, the exception for
  a timeout of the image configuration lookup: the text of AC1, the steps, no digest (the log entry has it), that `<n>`
  bounds the named step's request and not the whole lookup; 0104 under *Related decisions*.
- `docs/areas/integration-failures.md`: the reasons are unchanged; this one operation adds step and setting name around
  the reason, with a link to Registries; the item on composed messages still holds.
- `docs/areas/detail-pages.md`: *Details panel*, item 2 *Latest scan*: the guidance line, its text and when it shows.
- `.squad/project.md` (+2 words), written by the orchestrator from the Dev's exact text: *Failure messages and remote
  text* also names `Images/Helper/ImageConfigurationTimeout.cs`.

Swept without a change: `README.md` 128 and `hosting.md` (the setting's meaning is unchanged), `docs/ARCHITECTURE.md`
272, `vulnerabilities.md` 151, `list-pages.md`, `web-ui.md`, `telemetry.md`. No changelog exists; the pull request
carries its release-notes label.

## Architecture check

The guarantee "an outcome and a fixed reason, never an error's own text" holds: the reason stays, and only fixed text,
a configuration name and the reference already shown are added. No layer, registration or flow changes.

## Security considerations

- [x] Limits on parsed input: no limits change; nothing new is parsed.
- [x] Exceptions that reach a message: `RegistryStepTimeoutException` contributes only `StepDescription`, always one of
  three constants; its own message and the inner exception go to the log entry only.
- The message gets less external data than before (no digest). The guidance is a constant, and the stored message is
  only compared, never parsed for output. Remote text cannot start a line of a scan message, because excerpts have
  their line breaks replaced, so it cannot trigger the guidance.
- Tokens and token request URIs appear in neither the message nor the new exception.

## Decision records

- `docs/decisions/0104-a-timed-out-image-configuration-lookup-names-its-step-and-its-setting.md` (Proposed)

## Out of scope / follow-ups

- The digest in the lookup's other failure messages (`connection failed`, HTTP status, not found): the issue is about
  the timeout, and long messages wrap since #702.
- The timeout default and the retry policy, as the issue says. No follow-up issue.
- The tag lookup's timeout message (`Tag metadata lookup failed for '…'`), even in the same *Latest scan* message: it
  keeps its text and shows no guidance (challenge note 1).

## Challenge notes

The plan holds up. I read the code for facts 1-10 and refuted none. I did not re-run fact 11, the analyzer check. This includes the plan's two corrections of the issue:
- OCI lines 1236 and 1285 are not timeout messages.
- `<n>` bounds one request, not the whole lookup.

I also checked these points, and none needs a plan change:
- **Error mapping:** `RegistryStepTimeoutException` derives from `TimeoutException`, so `FailureReason.cs` maps it to the same reason. The only catch sites in the two clients that it can pass are the two `ExecuteAsync` methods and an unrelated `ArgumentOutOfRangeException` catch.
- **Retries:** `RequestDeadlineHandler` sits outside `TransientHttpRetryHandler` (`ServiceCollectionExtensions.cs`), so the new exception never reaches the retry logic.
- **Length limit:** the fixed text with the longest step and `300` seconds is about 154 characters by my count, so the 160 in AC3 fits.
- **Recognizing the message:** `ImageScanOrchestrator.cs` 492 adds it without a prefix, so it always starts its own line.
- **Decision record:** 0104 amends 0029 the way `docs/decisions/README.md` 45-47 asks.

**Objections**

1. **minor: the guidance covers fewer timeouts than the issue's wording, and the plan does not say so.**
   - Expected point 3 of the issue speaks of "registry lookup timeouts". The same scan also calls `GetTagAsync` and stores its timeout in the same *Latest scan* message (`RefreshTagMetadataAsync`, `ImageScanOrchestrator.cs`, `statusMessages.Add(tagResult.Message …)` at 698).
   - For Docker Hub the tag lookup is a web API request, separate from the configuration lookup's token service and registry requests. It can therefore time out alone. The page then shows `Tag metadata lookup failed for '…@sha256:…': timed out after 30 seconds`, with no setting and no guidance.
   - It is minor because the issue's criteria name only the configuration lookup, and AC4 deliberately keeps the other messages.
   - Instruction: when writing the item in `docs/areas/detail-pages.md`, state that the line appears only for a timeout of the image configuration lookup, and that a tag lookup timeout in the same message shows none. The Lead or orchestrator adds the tag lookup's timeout message to *Out of scope / follow-ups* in `plan.md`, so the pull request does not claim guidance for all registry lookup timeouts.

2. **minor: the guidance names the wrong host for the token step.**
   - AC5's text ends "or check the connection to the registry", and it also shows when the step is `requesting the registry token`.
   - Docker Hub's token comes from `https://auth.docker.io/token` (`DockerHubClient.GetRegistryTokenAsync`). An OCI token comes from the address in the registry's challenge. Record 0104, option 3, itself rejects leaving out the step because "the token service and the registry are different hosts".
   - It is minor because the step stands in the message directly above, and only a constant changes.
   - Instruction: word the end of the `Guidance` constant so that it covers both hosts, for example "or check the connection to the registry and its token service". Change AC5, the skeleton constant and `docs/areas/detail-pages.md` together, before the Tester writes the AC5 tests.

3. **minor: removing the Docker Hub test row also drops its log assertion.**
   - The `ImageConfiguration` row of `DockerHubClientCallTimeoutReturnsTimedOutAsync` also runs `AssertSingleFailureWarning(logger)`. The plan says "AC1 covers it", but AC1 is only about the message.
   - Instruction: the new Docker Hub timeout tests (AC1, or the AC3 log test) also assert that the timeout logs a single 3213 warning. The OCI `Configuration` row stays and keeps this check for 2100.

## Amendments

| Criterion | Change | Reason | Step | Decided by |
| --------- | ------ | ------ | ---- | ---------- |
| AC5 | the guidance ends "the registry and its token service." instead of "the registry." | challenge note 2: the token step can time out on another host than the registry | 9 | Lead |