# Plan: Require a role for container actions

Source: Issue #752 | [spec.md](spec.md)
Tier: security — the change creates an authorization control for container actions
Security areas touched: Sign-in and sessions; Container actions; Logging and telemetry of external data

## Problem / root cause

See [spec.md](spec.md): with sign-in on, every admitted account can run container actions, and every run says `UI`.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The service knows no user and writes `UI` | `ContainerActionService.CreateRun`, constant `RequestedByUi`; `IContainerActionService.ExecuteAsync` has no user | confirmed |
| 2 | The requester column holds 100 characters | `ContainerActionRunConfiguration`: `HasMaxLength(100)` | confirmed |
| 3 | The stored user has only subject and name, so a session made before this change proves no role | `SignInPrincipal.Create`, called in `ReplaceSessionAsync` before the ticket is stored | confirmed |
| 4 | `IOptions<DockerUpdateGuardOptions>.Value` is fixed before the first request | `UseDockerUpdateGuardWebInterface` reads it while the pipeline is built; `IOptions` caches the first value. `IOptionsMonitor` follows a file change | confirmed |
| 5 | A string claim has value type `ClaimValueTypes.String`; number, boolean, null, object and nested list have another; a string that looks like a date or number stays a string | probe with the restored `Microsoft.IdentityModel.JsonWebTokens`, all forms of E1 | confirmed |
| 6 | Claim lookup by type name ignores case, and a token may hold `roles` and `Roles` | to verify: Tester, step 5, the `Roles` input of `ContainerActionRoleIsGrantedOnlyByExactStringEntry`. The probe returned both claims; that `FindAll(string)` and `HasClaim(string, string)` compare with `OrdinalIgnoreCase` is from memory, and the code compares ordinally either way | unverified |
| 7 | In `OnTokenValidated` the principal holds the ID token's claims only; UserInfo is merged later | to verify: `SignInHandlerRoleOfUserInfoDoesNotCountAsync` with `email`, written by the Tester in step 5, passing for the Dev in step 6. The order in the platform's handler is from memory | unverified |
| 8 | `Properties` set in `OnTokenValidated` reach `OnTicketReceived` | `KeepIdTokenAsync` stores the ID token that way and the sign-out uses it | confirmed |
| 9 | Pages get `Task<AuthenticationState>` as a cascading value only with sign-in on | `AddCascadingAuthenticationState` in `AddDockerUpdateGuardSignIn`; `MainLayout.AuthenticationState` is null without | confirmed |
| 10 | No scan, registration, rescan, pin or state action checks a user | the only authorization is the fallback policy that needs a session | confirmed |
| 11 | The history's requester is `span.table-secondary`, which does not break inside a word; `.dug-message-text` sets `overflow-wrap: anywhere` | `RuntimeContainerDetail.razor`, `app.css` | confirmed |
| 12 | Sign-in and decision 0120 are unreleased, 0035 is released | `git tag --contains` | confirmed |

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `ContainerActionServiceExecuteAsyncWithRoleRunsActionAndRecordsUserNameAsync`, `ContainerActionServiceGetAvailabilityAsyncWithRoleOffersActionsAsync` | `ContainerActionServiceTests.cs` |
| AC1 | `RuntimeContainerDetailPassesSignedInUserToActionServiceAsync` | `RuntimeContainerDetailTests.cs` |
| AC2 | `ContainerActionServiceGetAvailabilityAsyncWithoutRoleShowsNoteWithoutContactingPortainerAsync` (also with a container that is not current: the note wins) | `ContainerActionServiceTests.cs` |
| AC2 | `RuntimeContainerDetailWithoutRoleShowsNoteAndHistoryButNoButtonsAsync` (one alert, severity info) | `RuntimeContainerDetailTests.cs` |
| AC3 | `ContainerActionServiceExecuteAsyncWithoutRoleRecordsOneFailedRunAndContactsNoPortainerAsync` (rows: no user, unauthenticated identity that carries a valid proof, signed-in user without a proof), `ContainerActionServiceExecuteAsyncMissingRoleWinsOverOtherChecksAsync` (rows: the four checks of E8), `ContainerActionServiceExecuteAsyncWithoutRoleForUnknownContainerRecordsNoRunAsync` | `ContainerActionServiceTests.cs` |
| AC4 | the existing tests of the service, adapted to pass no user; `ContainerActionAccessWithoutSignInAllowsEveryoneAsUi` (rows: no user, a named user) | `ContainerActionServiceTests.cs`, `ContainerActionAccessTests.cs` |
| AC5 | `DockerUpdateGuardOptionsValidatorInvalidSignInSettingNamesKeyWithoutValue` (new rows: both keys, empty and blank), `DockerUpdateGuardOptionsValidatorInvalidSignInSettingsAreReportedTogether`, `DockerUpdateGuardOptionsValidatorDisabledSignInIsNotValidated` | `DockerUpdateGuardOptionsValidatorSignInTests.cs` |
| AC5 | `ServiceCollectionExtensionsShippedSettingsApplySignInDefaults` | `ServiceCollectionExtensionsTests.cs` |
| AC5 | `ContainerActionServiceIgnoresSignInSettingsChangedWhileRunningAsync` (rows: the monitor's `Enabled`, `RoleClaimType`, `ContainerActionRole` differ from the start's) | `ContainerActionServiceTests.cs` |
| AC6 | `RuntimeContainerDetailWithoutRolePinsAndRescansAsync` | `RuntimeContainerDetailTests.cs` |
| AC6 | `RuntimeContainersWithoutRoleRunsUpdateCheckAsync` | `RuntimeContainersTests.cs` |
| AC7 | `ContainerActionRoleIsGrantedOnlyByExactStringEntry` (every form of E1 and E2; `Roles` for `roles`; role `5` against the number 5; an object's JSON text as role) | `ContainerActionRoleTests.cs` |
| AC7 | `SignInHandlerRoleComesFromIdTokenAsync` (single string, list, mixed list, a URL as claim name), `SignInHandlerRoleOfUserInfoDoesNotCountAsync` (rows `roles`, `email`) | `SignInHandlerTests.cs` |
| AC8 | `ContainerActionRoleIsProvenOnlyUnderCurrentSettings` (rows: same settings; only the claim name changed; only the role changed, also in case; no proof) | `ContainerActionRoleTests.cs` |
| AC8 | `WebInterfaceExtensionsSessionKeepsRoleAcrossRestartAsync`, `WebInterfaceExtensionsChangedRoleSettingsWithdrawRoleUntilNextSignInAsync` | `WebInterfaceExtensionsSignInTests.cs` |
| AC9 | `ContainerActionAccessCleansAndCutsRequester` (rows: control, format, both separators, U+E0041, a lone surrogate, exactly 100, 101, a pair across position 100, a long name with a supplementary format character before the cut) | `ContainerActionAccessTests.cs` |
| AC10 | `RuntimeContainerDetailActionHistoryRequesterBreaksAnywhereAsync` (the class on the requester), plus the measurement of `tasks.md` | `RuntimeContainerDetailRenderTests.cs` |
| AC11 | `ContainerActionServiceExecuteAsyncLeavesUserAndRoleOutOfLogsAndSpansAsync` (executed and rejected; event 3322 names `role missing`) | `ContainerActionServiceTests.cs` |

## Approach

**Settings.** `RoleClaimType` and `ContainerActionRole` join `SignInOptions`, `appsettings.json` and
`ValidateSignInOptions`, each through `ValidateRequiredSignInValue`. Values are used as configured, never trimmed.

**Sign-in.** The static class `ContainerActionRole` holds the whole rule:

- `IsGranted` is true when a claim's type equals `RoleClaimType` and its value `ContainerActionRole`, both ordinal, and
  its value type is `ClaimValueTypes.String`. Never use lookups by type name (fact 6).
- `Attach` adds two claims to the reduced user: the name of the role claim and the role, under claim types of the
  application's own. `IsProven` needs both to equal the settings, ordinal.
- `KeepIdTokenAsync` evaluates `IsGranted` on `context.Principal` and always writes the outcome to
  `Properties.Items[GrantedProperty]`, true or null. `ReplaceSessionAsync` removes the item and calls `Attach` after
  `SignInPrincipal.Create` when it was true. No proof type is read from the provider's principal, so a provider or
  UserInfo claim of the same name proves nothing; `SignInPrincipal.Create` stays unchanged and drops all other claims.
- Both handlers take the settings from `IOptions<DockerUpdateGuardOptions>` of the request's services.

**Service.** `ContainerActionAccess` (singleton, namespace `DockerUpdateGuard.Portainer`, because a test forbids types
of the `SignIn` namespace while sign-in is off) reads `IOptions` at each call, never the monitor:

- `IsAllowed`: true with sign-in off; otherwise the identity must be authenticated and `IsProven` true.
- `GetRequester`: `UI` with sign-in off; null without an authenticated identity; else the name, cleaned rune by rune to
  `?`, then cut to 100 UTF-16 units, one less when the cut would split a pair. No ellipsis. The character categories
  are the ones of `ResponseBodyExcerpt`, whose private check becomes the public `IsControlCharacter`.
- `ExecuteCoreAsync` asks `IsAllowed` after the target is loaded and before `CheckTargetAsync`, and rejects through
  `RecordRejectionAsync` with check name `role missing` and the message of S3. The requester is a parameter of
  `CreateRun` and its callers. `_optionsMonitor.CurrentValue` stays the first statement: an invalid configuration still
  ends in an error without a request or a run.
- `GetAvailabilityAsync` returns after its instance and Portainer checks, before the currency check, with `IsShown`,
  `IsRoleMissing` and the note of S2 as `Message`. The branch builds its result in a private static helper: RH2008
  reports methods over about 60 code lines (the longest in the repository has 60; this one has about 45).
- The constructor gets an eighth parameter. S107 is suppressed for this constructor in `src/GlobalSuppressions.cs` with
  the justification and form of the two orchestrator entries there.

**Page.** `RuntimeContainerDetail` takes the cascading `Task<AuthenticationState>?` and passes its user, or null, to
both calls, awaited inside their `try` after the route values are captured. Layout: the note is one informational
`MudAlert` in the place of the availability message; title, description, status note, outcome alert and history stay.
The requester's span gets the class `dug-message-text`; no stylesheet change.

**Image build.** `appsettings.json` and a `.razor` file change, so the Dev runs the *Image build check* in G2.

Early draft PR: no

## Options considered

1. **Proof of claim name and role in the session, checked in the service** — chosen
   ([0124](../../docs/decisions/0124-the-role-for-container-actions-comes-from-the-id-token-and-is-proven-by-the-session.md),
   which also rejects a stored yes/no, all role claims, the merged principal, a page policy and a decision by the
   caller).
2. **The service resolves the user itself** from `AuthenticationStateProvider` — it is scoped to the circuit and the
   service is a singleton that opens scopes of its own; the issue passes the user.
3. **Group the constructor's dependencies instead of a suppression** — hides the count without reducing it; the
   repository already decided that for two constructors.
4. **Reuse `ReplaceControlCharacters`** for the name — it writes spaces, so a name of invisible characters would show no
   requester at all.
5. **Requester as subject id, or name and id** — rejected in
   [0125](../../docs/decisions/0125-an-action-run-records-the-signed-in-users-name.md).

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Configuration/SignInOptions.cs`, `Configuration/DockerUpdateGuardOptionsValidator.cs`, `appsettings.json` | two keys, their validation |
| DockerUpdateGuard | `SignIn/ContainerActionRole.cs` (new), `SignIn/SignInServiceCollectionExtensions.cs` | role check at sign-in, proof in the session |
| DockerUpdateGuard | `Portainer/ContainerActionAccess.cs` (new), `Portainer/ContainerActionService.cs`, `Portainer/Interfaces/IContainerActionService.cs`, `Portainer/Data/ContainerActionAvailabilityData.cs`, `ServiceCollectionExtensions.cs` | access check, requester, registration |
| DockerUpdateGuard | `Infrastructure/ResponseBodyExcerpt.cs` | character check made public, by rune |
| DockerUpdateGuard | `Components/Pages/RuntimeContainerDetail.razor`, `.razor.cs` | note, user, wrapping |
| — | `src/GlobalSuppressions.cs` | S107 of one constructor |

## Signatures (for the Dev's skeleton)

G1:

- `public string RoleClaimType { get; set; } = "roles";` in `SignInOptions`
- `public string ContainerActionRole { get; set; } = string.Empty;` in `SignInOptions`
- `public static class ContainerActionRole` in `SignIn/`
- `public const string GrantedProperty` in `ContainerActionRole`
- `public static bool IsGranted(IEnumerable<Claim> idTokenClaims, SignInOptions settings)`
- `public static void Attach(ClaimsPrincipal user, SignInOptions settings)`
- `public static bool IsProven(ClaimsPrincipal user, SignInOptions settings)`

G2:

- `public sealed class ContainerActionAccess` in `Portainer/`
- `public ContainerActionAccess(IOptions<DockerUpdateGuardOptions> options)`
- `public bool IsAllowed(ClaimsPrincipal? user)`
- `public string? GetRequester(ClaimsPrincipal? user)`
- `public ContainerActionService(IServiceScopeFactory serviceScopeFactory, IPortainerClient portainerClient, IOptionsMonitor<DockerUpdateGuardOptions> optionsMonitor, ContainerActionAccess access, IHostApplicationLifetime applicationLifetime, IConfiguration configuration, TimeProvider timeProvider, ILogger<ContainerActionService> logger)`
- `Task<ContainerActionAvailabilityData> GetAvailabilityAsync(Guid dockerInstanceId, string containerId, ClaimsPrincipal? user, CancellationToken cancellationToken = default)`
- `Task<ContainerActionRunResultData> ExecuteAsync(Guid dockerInstanceId, string containerId, ContainerActionType actionType, ClaimsPrincipal? user)`
- `public bool IsRoleMissing { get; set; }` in `ContainerActionAvailabilityData`
- `public Task<AuthenticationState>? AuthenticationState { get; set; }` in `RuntimeContainerDetail`, a cascading parameter
- `public static bool IsControlCharacter(Rune rune)` in `ResponseBodyExcerpt`

The skeleton already holds for real: the option properties with their defaults and `appsettings.json`, the registration
of `ContainerActionAccess`, the S107 suppression, `IsControlCharacter` (a moved check), and the page passing null as
user. The service stores the access object and ignores the user until step 6, so its existing tests keep passing.

## Test files

All under `src/Tests/DockerUpdateGuard.Tests/`: new `ContainerActionRoleTests.cs` and `ContainerActionAccessTests.cs`;
extended `ContainerActionServiceTests.cs`, `RuntimeContainerDetailTests.cs`, `RuntimeContainerDetailRenderTests.cs`,
`RuntimeContainersTests.cs`, `SignInHandlerTests.cs`, `WebInterfaceExtensionsSignInTests.cs`,
`DockerUpdateGuardOptionsValidatorSignInTests.cs`, `ServiceCollectionExtensionsTests.cs`.

Existing test code to adapt, by the Tester:

- G1: `SignInHarness` configures `ContainerActionRole` (otherwise every sign-in test fails at the start), can change a
  setting between two starts, and maps `/test/role`, which answers `IsProven` for the request's user; the validator
  tests' `Validate` helper sets the role; the shipped-defaults test checks both keys.
- G2: every `ExecuteAsync` and `GetAvailabilityAsync` call or substitute setup in `ContainerActionServiceTests`,
  `RuntimeContainerDetailTests`, `RuntimeContainerDetailRenderTests` and `BlazorTestContextFactory` gets the user
  argument; the two places that construct `ContainerActionService` get a real `ContainerActionAccess`. The skeleton
  breaks these calls, so the Dev makes them compile (null, `Arg.Any<ClaimsPrincipal?>()`), changing nothing else.

Files no unit test can cover: none.

## Areas

- `docs/areas/container-actions.md (+260 words)`: *Scope* (who may act), *Container availability* (the note, first and
  without a Portainer request), *Action runs* (role as first row of the checks table, requester, its cleaning, names in
  the history and their visibility after sign-in is switched off, nothing in logs).
- `docs/areas/sign-in.md (+260 words)`: *The switch* (replaces "There are no roles yet"), *Settings* (two keys, their
  messages), *Provider and sign-in flow* (the claim rules of E1 to E3), *Sessions* (E5, E6, what is stored), *Logs and
  traces* (the wording of N4), *Related decisions*.
- `docs/areas/hosting.md (+0 words)`: *Security posture*, the Portainer bullet rewritten at its present length.
- `docs/areas/web-ui.md (+10 words)`: *Container actions section*, item 3 names the note, within the space left (the
  document is close to its limit); the rule stays in the *Container actions* document.
- `docs/areas/detail-pages.md (+15 words)`: a long requester breaks inside its cell.

## Documentation updates

By the Dev in the last task, against the green code:

- the five area documents above; `docs/areas/README.md`: the *Sign-in* and *Container actions* rows name the role;
- `README.md`: two rows in the `Authentication` table; the Portainer paragraph ("every account the provider admits can",
  "requester `UI`, no identity");
- `docs/ARCHITECTURE.md`: composition step 7 and the `IContainerActionService` paragraph (the access check); *Security
  posture*: "with no roles", "every account the provider admits", the list of server checks, "with the requester `UI`";
  the assumptions table: "with no roles";
- `INSTALL.md`, *Security notes*: sign-in needs the name of the role for container actions;
- `.squad/project.md (+30 words)`, exact text reported by the Dev, written by the orchestrator: *Container actions* also
  names `Portainer/ContainerActionAccess.cs` and `SignIn/ContainerActionRole.cs`; the first guarantee ends "then every
  page and the UI connection need a session, and container actions the configured role", with a link to decision 0124.

There is no changelog file. The compose files and `.env.example` have no sign-in keys; they belong to #753.

## Architecture check

- "No authentication or authorization unless sign-in is enabled": unchanged with sign-in off; the role with it on was
  approved by the Product Manager in #569.
- Layering, the singleton action service with its own scopes, the action that outlives its page, and the run written
  before Portainer is contacted stay as they are. The user is used only before the run is written.

## Security considerations

- [x] Limits: the name is cut to 100 UTF-16 units after decoding and after cleaning; `?` is one unit and never longer
  than what it replaces.
- [x] User-visible texts are the two fixed ones of S2 and S3 and the fixed startup messages; no exception text is added.
- Fails closed: no user, an unauthenticated identity, no proof, a proof for other settings and an unknown claim form all
  mean no role. The guard list for the claim is E1 to E3.
- The proof is inside the ticket, which is protected in the database; the browser holds only the session key.
- The page's note is convenience; only the service decides.
- A change of `Authority` or `ClientId` keeps existing sessions and their role, as it keeps the sessions today;
  `SessionLifetimeMinutes` bounds it.

## Decision records

- `docs/decisions/0124-the-role-for-container-actions-comes-from-the-id-token-and-is-proven-by-the-session.md` (Proposed)
- `docs/decisions/0125-an-action-run-records-the-signed-in-users-name.md` (Proposed; amends the released 0035)
- `docs/decisions/0120-the-application-signs-users-in-itself-at-any-openid-connect-provider.md`: unreleased, its
  consequence about "until #752" corrected in place

## Out of scope / follow-ups

- The Keycloak example, the mapper steps and the operator guide: #753.

## Challenge notes

Plan challenge for #752 (`/home/user/DockerUpdateGuard/specs/feature-752-container-action-role/plan.md`). The approach holds up: no major objection. The three minor ones concern test strength; none changes the design.

**What I checked**
- **Facts 5 and 6: both confirmed, fact 6 can be marked so.** I ran a throwaway probe with the restored `Microsoft.IdentityModel.JsonWebTokens` 8.19.2.
  - Only JSON strings get `ClaimValueTypes.String`, as a single value or as list entries. That includes date- and number-like strings.
  - Number, boolean, null, object and nested list each get another value type.
  - `ClaimsIdentity.FindAll("roles")` and `HasClaim("roles", …)` both match a claim of type `Roles`. The plan's ordinal comparison without lookups by type name is therefore required.
- **Fact 7: not proven.** The order fits my knowledge of the platform's handler, but I did not execute it. Objection 1 makes its test conclusive.
- **Facts 1, 3, 8, 9 and 11:** they match the code in `ContainerActionService.cs`, `SignInPrincipal.cs`, `SignInServiceCollectionExtensions.cs`, `MainLayout.razor.cs` and `RuntimeContainerDetail.razor`.
- **Null requester:** the column is nullable, and the page already hides an empty requester (`RuntimeContainerDetail.razor` line 205).
- **Sibling paths:** `RuntimeContainerDetail` is the only production caller of `IContainerActionService`.
- **Documents:** the statements I found that become untrue (`README.md`, `INSTALL.md`, `docs/ARCHITECTURE.md`, the area documents) are all in the plan's list.
- **Tier:** `security` is right.

**Objections**

1. **minor: the UserInfo test can pass without UserInfo being merged.**
   - Evidence: `SignInHandlerRoleOfUserInfoDoesNotCountAsync` (AC7, fact 7) asserts only that a role is absent. `SignInHandler.GetUserInformationAsync` swallows UserInfo failures and still signs the user in, so the test also passes when the endpoint was never asked or its answer was unusable. `OpenIdProviderStub.UserInfoClaims` is empty by default.
   - Instruction (Tester): in the `email` row, put the role value into `UserInfoClaims["email"]` and leave `email` out of `IdTokenClaims`. In the same sign-in, prove that the UserInfo answer was used, for example through a `preferred_username` that only UserInfo supplies and `/test/user` shows. Then assert that `/test/role` denies the role. Add the counterpart in which the same value in the ID token's `email` grants it.

2. **minor: no planned test shows that the service records the cleaned name.**
   - Evidence: AC9 says "the run is saved for such a name", but its only test, `ContainerActionAccessCleansAndCutsRequester`, tests the helper. A service that wrote `user.Identity.Name` directly would pass every planned test if the AC1 and AC3 service tests use plain names. The test databases would not catch it either, because SQLite and InMemory do not enforce the 100-character limit that PostgreSQL does.
   - Instruction (Tester): in `ContainerActionServiceTests`, use a user name longer than 100 characters that contains a control character, once for an executed run and once for a run rejected for the missing role. Assert that the stored `RequestedBy` is the cleaned and cut value in both.

3. **minor: AC6 names more functions than its tests cover.**
   - Evidence: AC6 lists scans, registration, tag pin and image state actions. The plan maps only pin and rescan (`RuntimeContainerDetailTests`) and the update check (`RuntimeContainersTests`). No production risk follows, because none of these paths checks a user (fact 10).
   - Instruction (Tester): cover *Register and scan* and the image state actions for a signed-in user without the role, for example in `ObservedImagesRenderTests.cs` and `ObservedImageStateControlTests.cs`, which already exercise them. Otherwise, state in the report that fact 10 and those existing tests are the evidence, so the Reviewer does not read AC6 as fully tested.
