# Plan: Optional OpenID Connect sign-in for the UI

Source: Issue #751 | [spec.md](spec.md)
Tier: security — adds authentication, sessions and a sign-out with CSRF protection, stores keys and tokens, and decides which addresses answer without a session
Security areas touched: Secrets in configuration; Configured URLs and their user info; Forwarded headers trust; Container actions; Failure messages and remote text; Database and migrations; Logging and telemetry of external data; dependencies (two packages); new area "Sign-in and sessions"

## Problem / root cause

See [spec.md](spec.md).

## Verified facts

"Source" is `dotnet/aspnetcore` at tag `v11.0.1`; "decompiled" is the shipped 11.0.1 framework or Microsoft.IdentityModel 8.19.2.

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The OpenID Connect handler and the EF Core key store are not in the shared framework | no such DLL in `Microsoft.AspNetCore.App/11.0.1`; both packages exist as 11.0.1 on nuget.org | confirmed |
| 2 | Without our own `UseAuthentication`/`UseAuthorization` the platform adds both before our middleware, so before forwarded headers | source `WebApplicationBuilder.cs`: set keys and `configureAuthImplicitMiddlewares` | confirmed |
| 3 | The platform's cross-site check runs before our pipeline but only sets a verdict, and only for endpoints whose anti-forgery metadata requires validation; `UseAntiforgery` replaces the verdict by the token check | decompiled `CsrfProtectionMiddleware`, `AntiforgeryMiddleware` | confirmed |
| 4 | A fallback policy also covers a request without an endpoint, and `[AllowAnonymous]` skips the challenge | source `AuthorizationMiddleware.Invoke` | confirmed |
| 5 | The first metadata request ignores the caller's token (`CancellationToken.None`) and holds a lock; after a failure the next call fetches again at once | decompiled `ConfigurationManager.GetConfigurationNonBlockingAsync` | confirmed |
| 6 | The handler's `SignOutAsync` throws without an end-session endpoint; a failed UserInfo request fails the sign-in; a `sub` mismatch throws before claims are merged | source `OpenIdConnectHandler` | confirmed |
| 7 | A challenge returns to `OriginalPathBase + OriginalPath + QueryString`, so to `//other.example` when that was requested | source `HandleChallengeAsyncInternal` | confirmed |
| 8 | A sign-in with a still valid session cookie writes the new user into the old session's row (`RenewAsync` with the old key); a sign-out on the same request clears that key | source `CookieAuthenticationHandler.HandleSignInAsync`, `HandleSignOutAsync` | confirmed |
| 9 | On a reconnect the page's connection-up handlers run first (an exception there terminates the page and refuses the reconnect), then the page gets the new connection's user | source `CircuitRegistry.ConnectAsync`, `ComponentHub.ConnectCircuit` | confirmed |
| 10 | A paused or evicted page is resumed as a new circuit under the connection's user, with the old persisted component state | source `ComponentHub.ResumeCircuit` | confirmed |
| 11 | The remote sign-out path is `/signout-oidc` by default, answers GET, and is off when empty | source `HandleRemoteSignOutAsync`, `HandleRequestAsync` | confirmed |
| 12 | Migrations end at `Update8`; log event ids 1000–1010 are taken, 1011 on are free in that block | `git ls-files`, search of `EventId =` | confirmed |
| 13 | The two page-started scans use services of the page's scope; container actions use scopes of their own and take no token of the page | `RuntimeContainers.TriggerScanAsync`, `ObservedImages.RegisterAsync`, `ContainerActionService.ExecuteAsync` | confirmed |
| 14 | At 1360 px the navigation row has about 30 px left, and the header content is at most 1280 px | decision 0081, `app.css` `.app-header__inner` | confirmed |
| 15 | Shipped levels hide the platform's request log with the callback query (`Microsoft.AspNetCore` is `Warning`) | `appsettings.json` | confirmed |
| 16 | Request spans carry the query with its values redacted | to verify: test of AC16 on a captured span of the callback, Tester, step 5 | unverified |
| 17 | At 1600 px row, name (140 px) and "Sign out" fit one line | to verify: headless Chrome at 1600 px with a scrollbar, signed in, 40-character name, Dev, step 6 (G3) | unverified |
| 18 | `ScanCleanupBackgroundService.ExecuteCoreAsync` (76 source lines, RH2008 limit 60) carries no diagnostic today | to verify: *Analyzer gate* in step 7; if it reports, the loading of the removable rows moves to a helper | unverified |
| 19 | The Keycloak image can be pulled in the sandbox (Docker Hub answers, quay.io is refused) | to verify: `docker pull keycloak/keycloak`, Orchestrator, before the manual run | unverified |

## Tests per criterion

"Harness" is the new `SignInHarness`: the application's real registrations, pipeline and handler on `InMemoryServer`,
SQLite, a cookie jar and `OpenIdProviderStub` as the provider's HTTP endpoint.

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `WebInterfaceExtensionsDisabledServesPagesWithoutUserAndHidesSignInPathsAsync` (`/`, `/signed-out`, `/signin-oidc`, POST `/sign-out`), `ServiceCollectionExtensionsDisabledSignInRegistersNoAuthentication` | `WebInterfaceExtensionsTests.cs`, `ServiceCollectionExtensionsTests.cs` |
| AC2 | `WebInterfaceExtensionsAnonymousPageIsRedirectedToProviderAsync` (known, unknown), `WebInterfaceExtensionsAnonymousBlazorRequestIsAnswered401WithoutCookieAsync` (`negotiate`, `/_blazor`, `disconnect`), `WebInterfaceExtensionsAnonymousOpenAddressIsServedAsync` (assets, `blazor.web.js`, three pages) | `WebInterfaceExtensionsTests.cs` |
| AC3 | `DockerUpdateGuardOptionsValidatorInvalidSignInSettingNamesKeyWithoutValue` (a row per rule and per form under *Approach*), `…DisabledSignInIsNotValidated`, `DockerUpdateGuardOptionsPostConfigureEmptyScopesGetDefault`, `ServiceCollectionExtensionsSingleConfiguredScopeReplacesDefaultWithShippedSettings` | `DockerUpdateGuardOptionsValidatorSignInTests.cs`, `DockerUpdateGuardOptionsPostConfigureTests.cs`, `ServiceCollectionExtensionsTests.cs` |
| AC4 | `CircuitSessionExpiredSessionEndsWithinOneMinute`, `CircuitSessionSignedOutSessionEndsAndDropsInput`, `CircuitSessionReconnectAfterEndIsRefused`, `CircuitSessionUserOfOtherSessionEndsPage`, `CircuitSessionSignOutBeforeRegistrationEndsPage`, `SessionGuardStateOfOtherSessionEndsPage`, `MainLayoutEndedSessionRemovesContentAndReloads`, `WebInterfaceExtensionsNewSignInEndsFormerSessionAsync`; the complete path with two users: manual run below | `CircuitSessionTests.cs`, `SessionGuardTests.cs`, `MainLayoutSignInRenderTests.cs`, `WebInterfaceExtensionsSignInTests.cs` |
| AC5 | `SignOutEndpointWithoutValidTokenAnswers400AndKeepsSessionAsync` (missing, other user's), `SignOutEndpointGetRequestKeepsSessionAsync` (`/sign-out`, `/signout-oidc`) | `SignOutEndpointTests.cs` |
| AC6 | `WebInterfaceExtensionsSessionSurvivesRestartAsync` (second harness, same database), `WebInterfaceExtensionsDisabledStoresNoKeyAsync` | `WebInterfaceExtensionsSignInTests.cs` |
| AC7 | `WebInterfaceExtensionsPlainHttpHostNameSignsInAndOutAsync`, `WebInterfaceExtensionsCookiesAreLaxHttpOnlyAndSecureOnlyOnHttpsAsync` | `WebInterfaceExtensionsSignInTests.cs` |
| AC8 | `WebInterfaceExtensionsSignInUsesCodeFlowWithPkceAndReturnsToPathAndQueryAsync`, `ReturnAddressNormalizeKeepsOnlyLocalAddresses` (the forms under *Approach*), `WebInterfaceExtensionsDoubleSlashRequestReturnsToRootAsync` | `WebInterfaceExtensionsSignInTests.cs`, `ReturnAddressTests.cs` |
| AC9 | `SignInPrincipalCreatePicksFirstPresentName`, `SignInHandlerUserInfoSuppliesMissingNameAsync`, `SignInHandlerUnusableUserInfoKeepsIdTokenNameAsync` (no endpoint, 500, other `sub`, wrong type), `UserMenuRendersEncodedNameWithTooltipAndSignOutForm`, `MainLayoutSignedInShowsUserInRowAndDrawer`, `AppStylesheetSignInCutsLongName` | `SignInPrincipalTests.cs`, `SignInHandlerTests.cs`, `UserMenuTests.cs`, `MainLayoutSignInRenderTests.cs`, `AppStylesheetSignInTests.cs` |
| AC10 | `SignOutEndpointKnownEndpointRedirectsWithIdTokenAsync`, `SignOutEndpointProviderDownWithKnownEndpointEndsSessionAsync`, `SignOutEndpointWithoutEndSessionEndpointShowsSignedOutAsync`, `SignOutEndpointWithoutMetadataShowsSignedOutInTimeAsync`, `SignOutEndpointEndedSessionShowsSignedOutAsync`, `SignOutEndpointLongIdTokenSendsClientIdAsync`, `SignOutEndpointCallbackShowsSignedOutAsync` | `SignOutEndpointTests.cs` |
| AC11 | `SignInHandlerUnreachableProviderShowsErrorThenRecoversAsync`, `SignInHandlerSilentProviderShowsErrorInTimeAsync`, `ProviderMetadataValidatorPlainHttpEndpointIsRejected`; start and jobs: the harness starts with the provider down | `SignInHandlerTests.cs`, `ProviderMetadataValidatorTests.cs` |
| AC12 | `SignInHandlerFailedCallbackShowsErrorWithoutSessionAsync` (denied, forged state, replay, rejected secret) | `SignInHandlerTests.cs` |
| AC13 | manual: the Product Manager, step 7, *Manual run* below (in the sandbox if he delegates it) | — |
| AC14 | `WebInterfaceExtensionsAnonymousOpenPagesShowReducedLayoutAsync` (three pages) | `WebInterfaceExtensionsTests.cs` |
| AC15 | `WebInterfaceExtensionsSessionEndsAfterLifetimeDespiteActivityAsync`, `WebInterfaceExtensionsCopiedCookieIsRefusedAfterSignOutAsync`, `SignInSessionStoreKeepsOnlyIdTokenEncryptedAsync`, `WebInterfaceExtensionsCallbackHeadersStaySmallWithManyGroupsAsync`, `ScanCleanupBackgroundServiceRemovesExpiredSignInSessions` | `WebInterfaceExtensionsSignInTests.cs`, `SignInSessionStoreTests.cs`, `ScanCleanupBackgroundServiceTests.cs` |
| AC16 | `WebInterfaceExtensionsSignInLeavesNoSecretInLogsSpansOrPagesAsync` (good and failed; shipped levels; the client secret also at `Trace`), `WebInterfaceExtensionsPlainHttpAuthorityWarnsOnceAsync` | `WebInterfaceExtensionsSignInTests.cs` |
| AC17 | `RuntimeContainersScanCompletesAfterPageEndedWithoutErrorAsync`, `ObservedImagesRegistrationCompletesAfterPageEndedWithoutErrorAsync` (page scope disposed while the scan waits; result stored, nothing logged), and for each `…FailedScanAfterPageEndedIsLoggedAsync` | `RuntimeContainersTests.cs`, `ObservedImagesTests.cs` |

**Manual run** (step 7, on the stamped head, logged as `7 Manual test`). It is the Product Manager's test. For #283 he
had the squad run it in the session's sandbox; that answer covered #283 only, so the orchestrator asks him again before
step 7. Setup: local image of the head as in
the #283 run (scratch copy with the sandbox CA), PostgreSQL, Keycloak from Docker Hub with a realm import, and nginx with
the `hosting.md` example unchanged, headless Chrome. A user in 100 groups, all mapped into the ID token, signs in and
out; both redirect addresses are `https` with the public host; no 502 (AC13). Two tabs of alice, sign-out in one, bob
signs in: the other tab reacts to nothing within a minute, also after its connection was cut (AC4). The same sign-in
over plain HTTP by the container's name, not `localhost` (AC7). The container is replaced: still signed in (AC6). It
proves the flow against one real provider and the real cookie rules of a browser, not other providers, nor the Product
Manager's setup; the PR says so. Fallback when Keycloak does not pull: another certified provider image that does;
failing that, the test stub's answers served by a small container, with "no real provider tested" in the PR.

## Approach

Early draft PR: no

**Configuration.** `SignInOptions` (not `AuthenticationOptions`, the platform's name) is bound as
`DockerUpdateGuardOptions.Authentication`. Its `Scopes` is empty in the class and in `appsettings.json`; the existing
post-configuration fills `openid`, `profile` into an empty list before validation. `Authority` forms: accepted is
`https://host[:port][/path]`, with or without a final `/`, and `http` with the opt-in. Rejected: blank, relative, no host,
user info, any `@`, `?`, `#`, backslash, white space or control character in the raw text (this catches
`https://admin#secret@host`, an empty query and `https:\\host`, which the parser would repair), other schemes. A value
gets one failure, in the order configured, absolute, scheme.

**Registration.** `AddDockerUpdateGuardHost` calls `AddDockerUpdateGuardSignIn` only with `Enabled`. It registers: data
protection with a fixed application name and the keys in the context; the cookie scheme (name `DockerUpdateGuard.Session`,
`Lax`, `SameAsRequest`, no sliding expiration, `SignInSessionStore`, the configured lifetime); the provider scheme with
`SignInHandler`, the platform's post-configuration, then ours; the fallback policy; cascading authentication state;
`CircuitSession`. Provider options: `code`, `query`, PKCE, `MapInboundClaims` off, `SaveTokens` off (`OnTokenValidated`
stores the ID token alone), UserInfo on, correlation and nonce cookies `Lax`/`SameAsRequest`, `RemoteSignOutPath` empty,
`DisableTelemetry` on, `BackchannelTimeout` 10 s. Our post-configuration builds the metadata manager with
`ProviderMetadataValidator`: with an `https` authority, a token, UserInfo or pushed-authorization endpoint on `http` makes
the metadata unusable, since the client secret or a token would travel in the clear.

**Pipeline.** Program's wiring moves to `WebInterfaceExtensions`, so the tests run the real one. Order after the existing
first part: status pages, then with `Enabled` authentication and authorization, anti-forgery, static assets (open), Razor
components, and with `Enabled` `POST /sign-out` (open, platform anti-forgery check off, its own below). `Error`,
`NotFound` and `SignedOut` carry `[AllowAnonymous]`. `SignedOut` answers "not found" without authentication state, which
is how a page sees the switch.

**`SignInHandler`.** One helper loads the metadata with `WaitAsync` under a deadline of 10 s from `TimeProvider`, and the
base call then runs with `RequestAborted` replaced by the deadline's token, restored afterwards; challenge, callback and
sign-out all use it. Challenge: `/_blazor` gets 401 with the status pages switched off for that request; otherwise the
return address goes through `ReturnAddress`, and any failure is logged and redirected to `/error`. `ReturnAddress` keeps
an address only when it starts with one `/`, its second character is neither `/` nor `\`, and it has no control
character (browsers drop tabs and line breaks, so `/<tab>/host` is another site). `OnRemoteFailure` logs and redirects to
`/error`. `GetUserInformationAsync` catches everything but the browser's own abort and keeps the ID token's claims.
`OnTicketReceived` first signs the cookie scheme out (fact 8), then replaces the user by `SignInPrincipal.Create`: `sub`
and the resolved name only.

**Sessions.** `SignInSessionStore` keeps the serialized ticket, protected with a purpose of its own, under a random
256-bit key. A retrieved user carries the key as a claim, for `CircuitSession`. Removal ignores the request's
cancellation, deletes without tracking (two sign-outs at once do not fail) and then tells `SignInSessionMonitor`. A row
that cannot be decrypted is no session. The cleanup job removes expired rows last, in a save of its own; a row that
vanished meanwhile is left to the next pass.

**Sign-out.** No session: `/signed-out`. Invalid token: 400. Otherwise read the ID token, end the local session, then the
provider scheme. The hint is sent up to 2000 characters, else the client id: the response's headers then stay under
4 KB. No metadata or endpoint, or any failure there: `/signed-out`. The callback always redirects there too.

**Open pages.** `CircuitSession`, one per page, takes session key and expiry when the page opens, registers with the
monitor and then checks once that the session still exists. It checks the expiry every 30 s with a timer of
`TimeProvider` and at every input. It ends on expiry, on the monitor's signal, and when the page gets a user with
another or no key. Once ended, input is dropped and a connection-up throws, which makes the platform terminate the
page. `SessionGuard` persists the key with the prerendered state (encrypted by the platform) and ends the page when
the restored key differs (fact 10). `MainLayout` then replaces all content by one line, role `alert`: "Your session has
ended." with the link "Sign in" to the current address, and asks the browser to reload.

**UI.** `UserMenu`: name (`title` holds the full one), then a button "Sign out" in a plain form with the anti-forgery
field. In the header it stands right of the navigation row and left of the dark-mode toggle, shown and hidden with the
row; in the drawer it is below the entries, above the version. With a session the shell has the class
`app-shell--user`: header content up to 1520 px, row from 1600 px, and `OnViewportChanged` uses 1600 (decision 0123).
Without a session `App` renders its parts without a render mode and without the connection notice, and `MainLayout` only
the header with the brand link, and the body. Links there carry `data-enhance-nav="false"`, since a scripted
navigation cannot follow the redirect to the provider. `/signed-out` uses `MessagePanel` with a "Sign in" button like
`NotFound`.

**Page-started scans.** Both pages resolve registration and orchestrator from a scope of their own, as
`VulnerabilityRescanControl` does. After the scan they notify the refresh state; when the page is gone, they skip reload
and navigation, without a log entry. A failed scan is logged also then. The pattern is that of
`RuntimeContainerDetail`; two pages, no shared helper.

**Logging** (`SignInLoggingExtensions`): 1011 warning, plain-HTTP authority, once in `UseDockerUpdateGuardWebInterface`;
1012 warning, sign-in failed; 1013 warning, provider not usable; 1014 warning, UserInfo not usable; 1015 warning, stored
session unreadable. They carry the exception, never a request address, code or token.

## Options considered

- **Session storage:** database, as the Product Manager decided; the cookie alternatives lose in decision 0121.
- **Handler:** events only, or an authenticating proxy: decision 0120.
- **Ending a page:** closing the connection, the platform's revalidating state, an unhandled error, polling: decision 0122.
- **Row with the user:** decision 0123. The Product Manager chose the 1360 px of 0081, so he confirms 1600 px (signed in
  only) before G3; asked together with the manual run.
- **Validate also with the switch off**, as for forwarded headers: the approved spec says no.
- **`/signed-out` always first, with the provider's sign-out offered there:** rejected in the spec's *Challenge*.
- **An `IStartupFilter` to correct the scheme before the platform's cross-site check** (note of #283): not needed; our
  endpoint takes no part in that check, and pages use the token check, which replaces its verdict (fact 3).

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| root | `Directory.Packages.props` | `Microsoft.AspNetCore.Authentication.OpenIdConnect`, `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore`, both 11.0.1 |
| Data | `DockerUpdateGuardDbContext`, `Entities/SignInSession`, `Configurations/SignInSessionConfiguration`, `Migrations/Update9`, project file | two tables; `Key` 64 characters, primary key; index on the expiry |
| Host | `Configuration/` options, post-configuration, validator, `appsettings.json` | the section |
| Host | `SignIn/` (new) | types under *Signatures* |
| Host | `ServiceCollectionExtensions`, `Program`, `WebInterfaceExtensions` | wiring |
| Host | `Images/ScanCleanupBackgroundService` | expired sessions |
| Host | `Components/App`, `Layout/MainLayout`, `Layout/UserMenu`, `Layout/SessionGuard`, `Pages/Error`, `NotFound`, `SignedOut`, `wwwroot/app.css` | UI |
| Host | `Components/Pages/RuntimeContainers`, `ObservedImages` | own scope |

## Signatures (for the Dev's skeleton)

Properties, events and constants are written name first.

G1:

- `public class SignInOptions` with `Enabled: public bool { get; set; }`, `Authority: public string { get; set; }`,
  `AllowInsecureHttp: public bool { get; set; }`, `ClientId: public string { get; set; }`,
  `ClientSecret: public string { get; set; }`, `Scopes: public IList<string> { get; set; }`,
  `SessionLifetimeMinutes: public int { get; set; }`
- `Authentication: public SignInOptions { get; set; }` on the existing options class
- `public class SignInSession` with `Key: public string { get; set; }`, `ProtectedTicket: public byte[] { get; set; }`,
  `ExpiresAtUtc: public DateTimeOffset { get; set; }`
- `SignInSessions: public DbSet<SignInSession> { get; }` and
  `DataProtectionKeys: public DbSet<DataProtectionKey> { get; }` on the context, which implements the platform's key context interface
- `public partial class Update9`

G2 (namespace `DockerUpdateGuard.SignIn` unless it is an extension of the host):

- `public static class WebInterfaceExtensions` with
  `public static IServiceCollection AddDockerUpdateGuardWebInterface(this IServiceCollection services)` and
  `public static WebApplication UseDockerUpdateGuardWebInterface(this WebApplication application)`
- `public static class SignInServiceCollectionExtensions` with
  `public static IServiceCollection AddDockerUpdateGuardSignIn(this IServiceCollection services)`
- `public static class SignInDefaults` with `SessionScheme: public const string`, `ProviderScheme: public const string`,
  `SessionKeyClaim: public const string`, `SignOutPath: public const string`, `SignedOutPath: public const string`
- `public class SignInHandler : OpenIdConnectHandler`, constructor as its base
- `public class ProviderMetadataValidator : IConfigurationValidator<OpenIdConnectConfiguration>` with
  `public ProviderMetadataValidator(bool requireHttps)` and
  `public ConfigurationValidationResult Validate(OpenIdConnectConfiguration configuration)`
- `public static class ReturnAddress` with `public static string Normalize(string? address)`
- `public static class SignInPrincipal` with `public static ClaimsPrincipal Create(ClaimsPrincipal principal)`
- `public class SignInSessionStore : ITicketStore` with the interface's members and
  `public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken)`
- `public class SignInSessionMonitor` with `public IDisposable Watch(string sessionKey, Action ended)` and
  `public void End(string sessionKey)`
- `public static class SignOutEndpoint` with `public static Task HandleAsync(HttpContext context)`
- `public static partial class SignInLoggingExtensions`, held for real

G3:

- `public class CircuitSession : CircuitHandler, IDisposable` with `SessionKey: public string? { get; }`,
  `IsEnded: public bool { get; }`, `Ended: public event EventHandler?`, `public void EndPage()`
- components `UserMenu` (parameter `UserName: public string { get; set; }`) and `SessionGuard` (parameter
  `OnEnded: public EventCallback { get; set; }`)

The skeleton holds for real: packages, options class, entity, context sets, migration, the moved wiring of the disabled
case and the page `SignedOut`. Tests of `Update9` and of the moved wiring with the switch off are therefore deferred.
The files it rewrites: `Program.cs`, `ServiceCollectionExtensions.cs`, `DockerUpdateGuardDbContext.cs`.

## Test files

New, under `src/Tests/DockerUpdateGuard.Tests/`: those of the table, `SignInSessionMonitorTests.cs`,
`SignedOutTests.cs`; under `src/Tests/DockerUpdateGuard.Data.Tests/`: `Update9MigrationTests.cs`. Doubles in `Helper/`:
`SignInHarness`, `OpenIdProviderStub` (signs its tokens with a key generated per run; can be down, silent, or lack an
endpoint), `AdvanceableTimeProvider`. That the stub answers as a provider does rests on the manual run with Keycloak.

Existing call sites, all adapted by the Tester: `AppTests` compares the literal lines of `App.razor` that get a
computed render mode; `DockerUpdateGuardDbContextModelTests` if it lists the entities. No signature of an existing
member changes; the page tests register their orchestrators in the container and keep working.

*Image build check* (`.squad/stack.md`) for the new packages and pages: the Dev, at the end of G2 and of G3.

Files no unit test can cover: none (`Program.cs` only calls tested extensions).

## Areas

- New area **Sign-in**, `docs/areas/sign-in.md` (+1300 words): settings and validation, flow, open addresses, session and
  its end, open pages, sign-out, failures and their logs, stored keys, limits. Index row: scope as listed; not here:
  forwarded headers (Hosting), the row and drawer (Layout and navigation), who may run container actions (Container
  actions).
- `docs/areas/hosting.md` (+0 words): *Security posture* "No authentication or authorization" becomes "without sign-in"
  with the link, paid for by dropping its list of actions; *Validation*, *Configuration reload*, *HTTP pipeline* and
  *Reverse proxy* ("adds no login of its own", "No sign-in is added") get a few words each, taken from the same bullet
  and the Portainer one.
- `docs/areas/web-ui.md` (-5 words): "There is no sign-in …" becomes a link; the freed words go to the `/signed-out` row
  and to "runs to its end also when the page is closed" for the two scans; the "missing authentication" pointer.
- `docs/areas/layout-navigation.md` (+170 words): user name, "Sign out", 1600 px, the layout without a session, the
  ended page.
- `docs/areas/telemetry.md` (+90 words): the values never recorded, the warning about lower log levels.
- `docs/areas/container-actions.md` (+15 words): "no sign-in" only without the switch; the requester stays `UI`.
- `docs/areas/scan-engine.md` (+30 words): cleanup of expired sessions.

## Documentation updates

All by the Dev in G5, against the code as built, except the last two lines.

- The area documents above, and the row in `docs/areas/README.md`: `decision-check.py` fails on records 0120 to 0122
  until it exists.
- `README.md`: a table `DockerUpdateGuard:Authentication` beside the forwarded headers one, with the environment
  variables; the Portainer sentence "has no sign-in"; the list of features if it has one for the UI.
- `INSTALL.md`, *Security notes*: "The UI has no sign-in" becomes "off by default", with links; the backup sentence of N9.
- `docs/ARCHITECTURE.md`: §3 (registration, pipeline, "There is no authentication"), §4 the section, §5.1 two entities,
  §8 cleanup, §9 layout and guard, §11 both bullets, §14 its last row, links to 0120 to 0122.
- `DOCKER.md` where it lists configuration sections, if it does. The compose files and `.env.example` stay (#753).
- `docs/UNIT_TESTS.md` (Test doubles +45 words): the three doubles; by the Tester.
- `.squad/project.md` (+75 words), written by the Orchestrator from the Dev's text: security area "Sign-in and sessions"
  (`SignIn/`, `Components/Layout/SessionGuard.razor`, the two tables; link to the area); `ClientSecret` in *Secrets in
  configuration*; `Authority` in *Configured URLs*; the guarantee becomes "No authentication or authorization unless
  sign-in is enabled; then every page and the UI connection need a session", with 0120.

## Architecture check

- "No authentication or authorization in the app": changed for the enabled case, approved by the Product Manager (#569).
  Disabled, nothing is registered (AC1).
- Migrations stay serialized; `Update9` only adds tables. The keys are first read after the migration, when the host
  starts.
- Layering holds: entity and key table in `.Data`, web wiring in the host.
- The single-instance assumption gains a dependent: sign-out reaching open pages (0122).
- Startup makes no request to the provider.

## Security considerations

- [x] Limits on parsed input: the ID token hint is measured in characters as sent (after encoding by the provider);
  provider answers are bounded by the platform at 10 MB before decoding.
- [x] Exceptions reaching the user: none. `/error` has its fixed text, `/signed-out` its own; startup failures name keys.
- Open by default is excluded by the fallback policy; removing it fails AC2's unknown address, which no attribute covers.
- Guards and the input only they reject: `ReturnAddress` — `//other.example`; the sign-out before a new sign-in — two
  sign-ins in one cookie jar; `ProviderMetadataValidator` — an `http` token endpoint under an `https` authority;
  the check after registration — a sign-out between request and page opening.
- A challenge writes nothing to the database, so anonymous requests cannot fill it.
- Every request with a session cookie costs one lookup by primary key, static assets included; a cookie that cannot be
  decrypted costs none.
- Once the metadata is known, a provider that is down shows the browser's own error at sign-in, as at sign-out (E3).
- Log entries can carry the provider's error text, as those of the other integrations do; the state and correlation checks
  come first, so nobody without a started sign-in can write it.

## Decision records

- `docs/decisions/0120-the-application-signs-users-in-itself-at-any-openid-connect-provider.md` (Proposed)
- `docs/decisions/0121-sessions-and-the-keys-that-protect-them-are-kept-in-the-database.md` (Proposed)
- `docs/decisions/0122-a-page-is-bound-to-the-session-it-was-opened-under.md` (Proposed)
- `docs/decisions/0123-with-a-session-the-navigation-row-shows-from-1600-px.md` (Proposed)

## Out of scope / follow-ups

The spec's *Out of scope*; #752 and #753. A vulnerability rescan that outlives its page still logs the failed reload of
the page, as today; no issue unless the Reviewer sees more in it.
