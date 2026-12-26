# Plan: Optional OpenID Connect sign-in for the UI

Source: Issue #751 | [spec.md](spec.md)
Tier: security — adds authentication, sessions and a sign-out with CSRF protection, stores keys and tokens, and decides which addresses answer without a session
Security areas touched: Secrets in configuration; Configured URLs and their user info; Forwarded headers trust; Container actions; Failure messages and remote text; Database and migrations; Logging and telemetry of external data; dependencies (two packages, one pinned transitive one); new area "Sign-in and sessions"
Plan size: sign-in, stored sessions, sign-out, open pages and two page-started scans form one change, and the plan review added transport guards and the behavior with a failing database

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
| 16 | Request spans carry the query with its values redacted | measured in Security's plan review on a captured span; the test of AC16 keeps it so | confirmed |
| 17 | At 1600 px row, name (140 px) and "Sign out" fit one line | to verify: headless Chrome at 1600 px with a scrollbar, signed in, 40-character name, Dev, step 6 (G3) | unverified |
| 18 | `ScanCleanupBackgroundService.ExecuteCoreAsync` (76 source lines, RH2008 limit 60) carries no diagnostic today | to verify: *Analyzer gate* in step 7; if it reports, the loading of the removable rows moves to a helper | unverified |
| 19 | The Keycloak image can be pulled in the sandbox (Docker Hub answers, quay.io is refused) | to verify: `docker pull keycloak/keycloak`, Orchestrator, before the manual run | unverified |
| 20 | The OpenID Connect package brings `Microsoft.Bcl.Cryptography` 10.0.2 (GHSA-jhxf-6qff-p2jg), and restore fails with NU1903; pinned to 11.0.1 the vulnerability list is clean | Security's restore and `dotnet list package --vulnerable --include-transitive` | confirmed |
| 21 | The handler writes the whole sign-out address, ID token included, to a warning when that address is not well-formed; it uses an `http` end-session endpoint as it is | source `OpenIdConnectHandler.SignOutAsync`; measured by Security | confirmed |
| 22 | An exception of the session store reaches every request with a cookie, also the re-executed `/error`, as an empty 500; the store's removal runs before the cookie is deleted | source `CookieAuthenticationHandler`; measured by the Devil's Advocate | confirmed |
| 23 | The framework's script takes over a click on a link without `target` or with `_self` only | `blazor.web.js` 11.0.1 | confirmed |
| 24 | The framework's reconnect dialog reloads the page by itself when the server refuses reconnect and resume, but not when the connection is answered 401, so only in a browser that has a session | `blazor.web.js` 11.0.1 (`retry`, `rejected`), source `ComponentHub.ConnectCircuit` | confirmed |
| 25 | A running page that is paused or evicted runs its persisting callbacks again | source `CircuitPersistenceManager.PauseCircuitAsync` | confirmed |

## Tests per criterion

"Harness" is the new `SignInHarness`: the application's real registrations, pipeline and handler on `InMemoryServer`,
SQLite, a cookie jar and `OpenIdProviderStub` as the provider's HTTP endpoint.

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `WebInterfaceExtensionsDisabledServesPagesWithoutUserAndHidesSignInPathsAsync` (`/`, `/signed-out`, `/signin-oidc`, POST `/sign-out`), `ServiceCollectionExtensionsDisabledSignInRegistersNoAuthentication` | `WebInterfaceExtensionsTests.cs`, `ServiceCollectionExtensionsTests.cs` |
| AC2 | `WebInterfaceExtensionsAnonymousPageIsRedirectedToProviderAsync` (known, unknown), `WebInterfaceExtensionsAnonymousBlazorRequestIsAnswered401WithoutCookieAsync` (`negotiate`, `/_blazor`, `disconnect`), `WebInterfaceExtensionsAnonymousOpenAddressIsServedAsync` (assets, `blazor.web.js`, three pages), `WebInterfaceExtensionsUnreadableSessionServesErrorAndAssetsThenRecoversAsync` (read fails, read never answers) | `WebInterfaceExtensionsTests.cs` |
| AC3 | `DockerUpdateGuardOptionsValidatorInvalidSignInSettingNamesKeyWithoutValue` (a row per rule and per form under *Approach*), `…DisabledSignInIsNotValidated`, `DockerUpdateGuardOptionsPostConfigureEmptyScopesGetDefault`, `ServiceCollectionExtensionsSingleConfiguredScopeReplacesDefaultWithShippedSettings` | `DockerUpdateGuardOptionsValidatorSignInTests.cs`, `DockerUpdateGuardOptionsPostConfigureTests.cs`, `ServiceCollectionExtensionsTests.cs` |
| AC4 | `CircuitSessionExpiredSessionEndsWithinOneMinute`, `CircuitSessionSignedOutSessionEndsAndDropsInput`, `CircuitSessionReconnectAfterEndIsRefused`, `CircuitSessionUserOfOtherSessionEndsPage`, `CircuitSessionSignOutBeforeRegistrationEndsPage`, `CircuitSessionUnreadableSessionEndsPage`, `SessionGuardStateOfOtherSessionEndsPage` (state persisted by the prerender, and by a running page), `MainLayoutEndedSessionRemovesContentAndStartsNoNavigation` (no navigation, no script call; the link has `target="_top"`), `WebInterfaceExtensionsNewSignInEndsFormerSessionAsync`; the complete path with two users: manual run below | `CircuitSessionTests.cs`, `SessionGuardTests.cs`, `MainLayoutSignInRenderTests.cs`, `WebInterfaceExtensionsSignInTests.cs` |
| AC5 | `SignOutEndpointWithoutValidTokenAnswers400AndKeepsSessionAsync` (missing, other user's), `SignOutEndpointGetRequestKeepsSessionAsync` (`/sign-out`, `/signout-oidc`) | `SignOutEndpointTests.cs` |
| AC6 | `WebInterfaceExtensionsSessionSurvivesRestartAsync` (second harness, same database), `WebInterfaceExtensionsDisabledStoresNoKeyAsync` | `WebInterfaceExtensionsSignInTests.cs` |
| AC7 | `WebInterfaceExtensionsPlainHttpHostNameSignsInAndOutAsync`, `WebInterfaceExtensionsCookiesAreLaxHttpOnlyAndSecureOnlyOnHttpsAsync` | `WebInterfaceExtensionsSignInTests.cs` |
| AC8 | `WebInterfaceExtensionsSignInUsesCodeFlowWithPkceAndReturnsToPathAndQueryAsync`, `ReturnAddressNormalizeKeepsOnlyLocalAddresses` (the forms under *Approach*), `WebInterfaceExtensionsDoubleSlashRequestReturnsToRootAsync` | `WebInterfaceExtensionsSignInTests.cs`, `ReturnAddressTests.cs` |
| AC9 | `SignInPrincipalCreatePicksFirstPresentName`, `SignInHandlerUserInfoSuppliesMissingNameAsync`, `SignInHandlerUnusableUserInfoKeepsIdTokenNameAsync` (no endpoint, 500, other `sub`, wrong type, never answers; the session is stored each time), `UserMenuRendersEncodedNameWithTooltipAndSignOutForm`, `MainLayoutSignedInShowsUserInRowAndDrawer`, `AppStylesheetSignInCutsLongName` | `SignInPrincipalTests.cs`, `SignInHandlerTests.cs`, `UserMenuTests.cs`, `MainLayoutSignInRenderTests.cs`, `AppStylesheetSignInTests.cs` |
| AC10 | `SignOutEndpointKnownEndpointRedirectsWithIdTokenAsync`, `SignOutEndpointProviderDownWithKnownEndpointEndsSessionAsync`, `SignOutEndpointWithoutEndSessionEndpointShowsSignedOutAsync`, `SignOutEndpointWithoutMetadataShowsSignedOutInTimeAsync`, `SignOutEndpointEndedSessionShowsSignedOutAsync`, `SignOutEndpointLongIdTokenSendsClientIdAsync`, `SignOutEndpointUnsafeEndpointSendsClientIdAsync` (under an `https` authority `http://…`, also with the opt-in on; with a space; with `{x}`; no token in address or shipped-level log), `SignOutEndpointPlainHttpAuthoritySendsIdTokenAsync`, `SignOutEndpointFailingDatabaseShowsErrorAndKeepsSessionAsync` (read, removal), `SignOutEndpointCallbackShowsSignedOutAsync` | `SignOutEndpointTests.cs` |
| AC11 | `SignInHandlerUnreachableProviderShowsErrorThenRecoversAsync`, `SignInHandlerSilentProviderShowsErrorInTimeAsync`, `ProviderMetadataValidatorPlainHttpEndpointIsRejected`, `SignInHandlerPlainHttpKeyAddressUnderHttpsIsRejectedAsync` (`jwks_uri`, opt-in on); start and jobs: the harness starts with the provider down | `SignInHandlerTests.cs`, `ProviderMetadataValidatorTests.cs` |
| AC12 | `SignInHandlerFailedCallbackShowsErrorWithoutSessionAsync` (denied, forged state, replay, rejected secret) | `SignInHandlerTests.cs` |
| AC13 | manual: the Orchestrator, step 7, *Manual run* below (in the sandbox; the Product Manager delegated it for #751) | — |
| AC14 | `WebInterfaceExtensionsAnonymousOpenPagesShowReducedLayoutAsync` (three pages) | `WebInterfaceExtensionsTests.cs` |
| AC15 | `WebInterfaceExtensionsSessionEndsAfterLifetimeDespiteActivityAsync`, `WebInterfaceExtensionsCopiedCookieIsRefusedAfterSignOutAsync`, `SignInSessionStoreKeepsOnlyIdTokenEncryptedAsync`, `SignInSessionStoreExpiredSessionIsNoSessionAsync`, `SignInSessionStoreAbortedReadIsNotLoggedAsync`, `WebInterfaceExtensionsCallbackHeadersStaySmallWithManyGroupsAsync`, `ScanCleanupBackgroundServiceRemovesExpiredSignInSessions` | `WebInterfaceExtensionsSignInTests.cs`, `SignInSessionStoreTests.cs`, `ScanCleanupBackgroundServiceTests.cs` |
| AC16 | `WebInterfaceExtensionsSignInLeavesNoSecretInLogsSpansOrPagesAsync` (good and failed sign-in, sign-out; shipped levels; the client secret also at `Trace`), `WebInterfaceExtensionsPlainHttpAuthorityWarnsOnceAsync` | `WebInterfaceExtensionsSignInTests.cs` |
| AC17 | `RuntimeContainersScanCompletesAfterPageEndedWithoutErrorAsync`, `ObservedImagesRegistrationCompletesAfterPageEndedWithoutErrorAsync` (page scope disposed while the scan waits; result stored, nothing logged), and for each `…FailedScanAfterPageEndedIsLoggedAsync` | `RuntimeContainersTests.cs`, `ObservedImagesTests.cs` |

**Manual run** (step 7, on the stamped head, logged as `7 Manual test`). The Product Manager's test, which he delegated
to the squad's sandbox for #751. Setup: local image of the head as in the #283 run (scratch copy with the sandbox CA),
PostgreSQL, Keycloak from Docker Hub with a realm import, and nginx with the `hosting.md` example unchanged, headless
Chrome. A user in 100 groups, all mapped into the ID token, signs in and out; both redirect addresses are `https` with
the public host; no 502 (AC13). Two tabs of alice, sign-out in one, bob signs in: the other tab reacts to nothing within
a minute, also after its connection was cut (AC4). Once more without bob: the ended tab stays as it is for two minutes
and `SignInSessions` gets no row; then a click on its "Sign in" link leads through the provider back to its page. The
same sign-in over plain HTTP by the container's name, not `localhost` (AC7). The container is replaced: still signed in
(AC6). It proves the flow against one real provider and the real cookie rules of a browser, not other providers, nor the
Product Manager's setup; the PR says so. Fallback when Keycloak does not pull: another certified provider image that
does; failing that, the test stub's answers served by a small container, with "no real provider tested" in the PR.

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
protection with a fixed application name and the keys in the context; the cookie scheme (name
`DockerUpdateGuard.Session`, `Lax`, `SameAsRequest`, no sliding expiration, `SignInSessionStore`, the configured
lifetime); the provider scheme with `SignInHandler`, the platform's post-configuration, then ours; the fallback policy;
cascading authentication state; `CircuitSession`. Provider options: `code`, `query`, PKCE, `MapInboundClaims` off,
`SaveTokens` off (`OnTokenValidated` stores the ID token alone), UserInfo on, correlation and nonce cookies
`Lax`/`SameAsRequest`, `RemoteSignOutPath` empty, `DisableTelemetry` on, `BackchannelTimeout` 10 s.
`RequireHttpsMetadata`, and `RequireHttps` of the retriever our post-configuration builds the metadata manager with,
follow the scheme of `Authority`, never `AllowInsecureHttp`: under `https` the signing keys are not fetched over `http`
either. `ProviderMetadataValidator`: with an `https` authority, a token, UserInfo or pushed-authorization endpoint on
`http` makes the metadata unusable, since the client secret or a token would travel in the clear. Its documentation says
what else rests on it: in the code flow the ID token need not be signed, so the `https` token endpoint is what proves
who the user is.

`Microsoft.Bcl.Cryptography` 11.0.1 gets a `PackageVersion` with a comment naming the advisory (fact 20); NU1903 is never
suppressed.

**Pipeline.** Program's wiring moves to `WebInterfaceExtensions`, so the tests run the real one. Order after the existing
first part: status pages, then with `Enabled` authentication and authorization, anti-forgery, static assets (open), Razor
components, and with `Enabled` `POST /sign-out` (open, platform anti-forgery check off, its own below). `Error`,
`NotFound` and `SignedOut` carry `[AllowAnonymous]`. `SignedOut` answers "not found" without authentication state, which
is how a page sees the switch.

**`SignInHandler`.** One helper loads the metadata with `WaitAsync` under a deadline of 10 s from `TimeProvider`, and
the base call then runs with `RequestAborted` replaced by the deadline's token, restored in a `finally`; challenge,
callback and sign-out all use it. For the callback it wraps `HandleRemoteAuthenticateAsync` alone, not
`HandleRequestAsync`: the session is stored afterwards under the request's own token, also when UserInfo used up the
deadline. Challenge: `/_blazor` gets 401 with the status pages switched off for that request; a request whose session
could not be read goes to `/error`, not to the provider; otherwise the return address goes through `ReturnAddress`, and
any failure is logged and redirected to `/error`. `ReturnAddress` keeps an address only when it starts with one `/`, its
second character is neither `/` nor `\`, and it has no control character (browsers drop tabs and line breaks, so
`/<tab>/host` is another site). `OnRemoteFailure` logs and redirects to `/error`. `GetUserInformationAsync` catches
everything but the browser's own abort and keeps the ID token's claims. `OnTicketReceived` first signs the cookie scheme
out (fact 8; when the former session cannot be read then, `/error` and no new session, else its pages would go on), then
replaces the user by `SignInPrincipal.Create`: `sub` and the resolved name only.

**Sessions.** `SignInSessionStore` keeps the serialized ticket, protected with a purpose of its own, under a random
256-bit key. A retrieved user carries the key as a claim, for `CircuitSession`. A row past its expiry or that cannot be
decrypted is no session. A read has 5 s from `TimeProvider`, by a token linked with the request's that also ends the
context's retries. When it fails or takes longer, that is logged (1015), the request counts as without session and is
marked (`IsUnreadable`), and row and cookie stay, so the session works again with the database. A read the browser
aborted is neither logged nor marked; the cancellation goes on to the platform. Removal ignores the request's
cancellation, has the same 5 s, deletes without tracking (two sign-outs at once do not fail) and then tells
`SignInSessionMonitor`. The cleanup job removes expired rows last, in a save of its own; a row that vanished meanwhile
is left to the next pass.

**Sign-out.** Session not readable, or its removal fails: logged, `/error`, never `/signed-out`, since the session would
still be valid. No session: `/signed-out`. Invalid token: 400. Otherwise read the ID token, end the local session, then
the provider scheme. The ID token goes along only when it has at most 2000 characters (the response's headers then stay
under 4 KB) and the end-session endpoint is well-formed (`Uri.IsWellFormedUriString`) and `https`, or `http` under an
`http` authority; otherwise the client id (fact 21). No metadata or endpoint, or any failure at the provider's part:
`/signed-out`. The callback always redirects there too.

**Open pages.** `CircuitSession`, one per page, takes the session key from the user when the page opens, registers with
the monitor and then reads the ticket once with `RetrieveAsync`: its `ExpiresUtc` is the page's expiry, and no ticket,
no expiry or a failed read ends the page (a page that cannot reach the database shows nothing anyway; one already open
reads nothing and goes on). It checks the expiry every 30 s with a timer of `TimeProvider` and at every input. It ends
on expiry, on the monitor's signal, and when the page gets a user with another or no key. Once ended, input is dropped
and a connection-up throws, which makes the platform terminate the page. `SessionGuard` registers its persisting
callback in the prerender and in the running page alike, so the key is in the prerendered state and in the state of a
page paused or evicted later (fact 25; both encrypted by the platform), and ends the page when the restored key differs
(fact 10). `MainLayout` then replaces all content by one line, role `alert`: "Your session has ended." with the link
"Sign in" to the current path and query (no fragment, which would only scroll), `target="_top"` so the browser follows
it (fact 23). The page never reloads or navigates by itself: a provider with a session of its own would answer silently
and undo the sign-out (0122). The framework's own reload (fact 24) creates no session.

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
session not readable or not removable. They carry the exception, never a request address, code or token.

## Options considered

- **Session storage:** database, as the Product Manager decided; the cookie alternatives lose in decision 0121.
- **Handler:** events only, or an authenticating proxy: decision 0120.
- **Ending a page:** closing the connection, the platform's revalidating state, an unhandled error, polling, an
  automatic reload: decision 0122.
- **Row with the user:** decision 0123; the Product Manager accepted 1600 px.
- **Validate also with the switch off**, as for forwarded headers: the approved spec says no.
- **`/signed-out` always first, with the provider's sign-out offered there:** rejected in the spec's *Challenge*.
- **An `IStartupFilter` to correct the scheme before the platform's cross-site check** (note of #283): not needed; our
  endpoint takes no part in that check, and pages use the token check, which replaces its verdict (fact 3).

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| root | `Directory.Packages.props` | `Microsoft.AspNetCore.Authentication.OpenIdConnect`, `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore`, and pinned `Microsoft.Bcl.Cryptography`, all 11.0.1 |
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
- `public class SignInSessionStore : ITicketStore` with the interface's members, `RetrieveAsync` also in the
  overload that gets the request, and `public static bool IsUnreadable(HttpContext context)`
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
endpoint), `AdvanceableTimeProvider`, `SignInSessionFailingInterceptor` (the database commands on sessions fail or never
answer until released). That the stub answers as a provider does rests on the manual run with Keycloak.

Existing call sites, all adapted by the Tester: `AppTests` compares the literal lines of `App.razor` that get a
computed render mode; `DockerUpdateGuardDbContextModelTests` if it lists the entities. No signature of an existing
member changes; the page tests register their orchestrators in the container and keep working.

*Image build check* (`.squad/stack.md`) for the new packages and pages: the Dev, at the end of G2 and of G3.

Files no unit test can cover: none (`Program.cs` only calls tested extensions).

## Areas

- New area **Sign-in**, `docs/areas/sign-in.md` (+1500 words): settings and validation, flow, open addresses, session and
  its end, open pages, sign-out, failures and their logs (a failing database: `/error` for pages and sign-out, open
  addresses served, the session valid again afterwards), when the ID token is left out at sign-out, stored keys, limits.
  The limits hold this text verbatim: "Browsers send cookies to every port of a host name. Another web application under
  the same name or address receives the session cookie and can take over the session, so give DockerUpdateGuard a host
  name of its own when other applications on that host are not trusted." Index row: scope as listed; not here:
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
- `docs/UNIT_TESTS.md` (Test doubles +60 words): the four doubles; by the Tester.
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
  the read after registration — a sign-out between request and page opening; the retriever's `RequireHttps` — an `http`
  `jwks_uri`; the sign-out's `https` check — an `http` end-session endpoint; its well-formedness check — one with `{x}`.
- A challenge writes nothing to the database, so anonymous requests cannot fill it.
- Every request with a session cookie costs one lookup by primary key, static assets included, and up to 5 s while the
  database does not answer; a cookie that cannot be decrypted costs none.
- Once the metadata is known, a provider that is down shows the browser's own error at sign-in, as at sign-out (E3).
- Log entries can carry the provider's error text, as those of the other integrations do; the state and correlation checks
  come first, so nobody without a started sign-in can write it.

## Decision records

- `docs/decisions/0120-the-application-signs-users-in-itself-at-any-openid-connect-provider.md` (Proposed)
- `docs/decisions/0121-sessions-and-the-keys-that-protect-them-are-kept-in-the-database.md` (Proposed)
- `docs/decisions/0122-a-page-is-bound-to-the-session-it-was-opened-under.md` (Proposed)
- `docs/decisions/0123-with-a-session-the-navigation-row-shows-from-1600-px.md` (Proposed)

## Challenge

- M1 (reload undoes a sign-out): accepted. No automatic reload or navigation in any case, expiry included, since an
  unattended tab would renew itself. Only a click leads to sign-in. S5 stays true: a reload by the user finds no session
  and leads to sign-in. Test under AC4, reason in 0122, two-minute check in the manual run. The framework's own reload
  on a refused reconnect was checked too: fact 24.
- m1 (link taken over by the framework): accepted, `target="_top"`; attribute test and a click in the manual run.
- m2 (database outage): accepted, *Sessions*. Two additions: a page request then goes to `/error`, because a trip to the
  provider would end in a session that cannot be stored; and sign-out shows `/error`, because "no session" would claim
  "Signed out" for a session that is valid again after the outage. For an opening page a failed read ends the page;
  leaving it open could miss a sign-out.
- m3 (silent UserInfo): accepted, only `HandleRemoteAuthenticateAsync` runs under the deadline; test row "never answers".
- m4 (source of the expiry): accepted, with N1 below: one read by `RetrieveAsync`, `ExistsAsync` is dropped.

## Security review

- B1 (vulnerable transitive package): `Microsoft.Bcl.Cryptography` pinned to 11.0.1, fact 20 and *Registration*.
- B2 (end-session endpoint and `jwks_uri`): the ID token leaves only for a well-formed `https` endpoint (`http` only
  under an `http` authority), and both https requirements follow the authority's scheme. Tests under AC10, AC11 and
  AC16, which now covers sign-out. An unsafe endpoint gets the client id instead of being ignored, so the provider's
  session can still be ended; the spec's E12 says so.
- N1 (expiry): fixed by the ticket itself instead of a claim: `CircuitSession` needs the read for its check anyway, and
  one source cannot disagree with itself. A missing or unreadable expiry ends the page.
- N2 (resumed page): the key is persisted by the running page too; the test takes state from both.
- N3 (cookies across ports): the text is in *Areas*, verbatim.
- Notes: `ProviderMetadataValidator` documents the unsigned ID token; fact 16 is confirmed.

## Out of scope / follow-ups

The spec's *Out of scope*; #752 and #753. A vulnerability rescan that outlives its page still logs the failed reload of
the page, as today; no issue unless the Reviewer sees more in it.

## Security notes

### Security plan review, delta confirmation, issue #751 (30a264f..803142d)

B1, B2 and N1 to N3 are resolved, and the revised plan can go ahead. The delta brings two small gaps, both non-blocking with a one-line fix.

#### Earlier findings

| Finding | Status |
| --- | --- |
| B1, vulnerable package | Resolved. `Microsoft.Bcl.Cryptography` is pinned to 11.0.1 with the advisory named, and NU1903 is not suppressed. |
| B2, end-session endpoint and `jwks_uri` | Resolved. The hint needs a well-formed `https` endpoint (`http` only under an `http` authority), and both https requirements follow the authority's scheme. Tests cover all three forms with the opt-in on, and AC16 now covers sign-out. |
| N1, source of the expiry | Resolved. Reading the ticket once is better than my claim proposal, because there is only one source. A missing expiry or a failed read ends the page. |
| N2, paused or evicted page | Resolved. The key is persisted by the running page too, and the test takes state from both. |
| N3, cookies across ports | Resolved, text taken over verbatim. |

#### Database outage

I checked the new behavior by reading the plan against the cookie handler's source at `v11.0.1`. It fails closed:
- **Unreadable session:** it counts as no session, so pages lead to `/error` and `/_blazor` gets 401. Only the open addresses are served.
- **New sign-in during an outage:** it creates no session, so the former session's row is never bypassed or reused.
- **Sign-out:** it never claims "Signed out" for a session that is still valid.
- **Cost:** the 5 s wait is only reachable with a cookie this application issued.
- **Open pages:** they still end on expiry, because the timer needs no database.

#### Non-blocking

##### [NON-BLOCKING] N4: a removal that times out can leave open pages running after the user is told "Signed out"
- **Place:** plan.md, *Sessions* ("Removal ... has the same 5 s, deletes without tracking ... and then tells `SignInSessionMonitor`").
- **Defect:** the delete can be committed although its answer arrives too late or is lost.
  1. The removal counts as failed, so the monitor is not told and the browser shows `/error`.
  2. The user tries again. The row is gone, so the plan's "No session: `/signed-out`" applies, and the monitor is again not told.
  3. Other open pages of that session keep working until the session expires, up to 30 days. That breaks S5 and AC4.
- **Fix:** tell the monitor in a `finally`, so also when the removal fails or times out. If the session is in fact still valid, its pages end and one click opens them again. Add to `SignOutEndpointFailingDatabaseShowsErrorAndKeepsSessionAsync` (removal case) that a watching page was told.
- Recommendation: fix now

##### [NON-BLOCKING] N5: the "Sign in" link of an ended page can lead to another site
- **Place:** plan.md, *Open pages* ("the link 'Sign in' to the current path and query").
- **Defect:** for a page opened as `http://app.lan//other.example/x`, path and query are `//other.example/x`, which a browser resolves to the other site. Someone lured to such an address while signed in sees "Page not found". When the session ends, the application's own "Sign in" link leads to the foreign site, which can imitate the sign-in. This is the input `ReturnAddress` exists for (E9), but the link does not go through it.
- **Measured:** `dotnet run` on a one-line program printing `PathAndQuery` and its resolution against `http://app.lan/`:
  `//other.example/x?a=1 -> http://other.example/x?a=1`
- **Fix:** pass the link's address through `ReturnAddress.Normalize`, and add a test row with `//other.example` expecting `/` to `MainLayoutEndedSessionRemovesContentAndStartsNoNavigation`.
- Recommendation: fix now

#### Not verified

- I did not re-measure facts 22 to 25. Fact 22 matches the handler source I read. Facts 23 and 24 rest on the Lead's reading of `blazor.web.js`, and the manual run checks the behavior they support.
- The outage behavior itself is not measured. `WebInterfaceExtensionsUnreadableSessionServesErrorAndAssetsThenRecoversAsync` and the failing-database sign-out test cover it.
