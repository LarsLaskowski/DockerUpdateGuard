# Spec: Optional OpenID Connect sign-in for the UI

Source: Issue #751 (part 1 of 3 of #569; needs #283, merged)
Status: Approved by Product Manager

## Problem

Anyone who reaches the port sees every page and can start every action, container actions included. Operators
who cannot rely on a closed network have only an authenticating proxy to add in front. They want the application itself
to require a sign-in at the OpenID Connect provider they already run, whichever product that is.

*Session* below means one sign-in in one browser. *The switch* is `DockerUpdateGuard:Authentication:Enabled`.

## Scenarios

- S1: Given the switch is off (the default), when anyone opens any page, then everything is as today: no sign-in, no
  user name, no "Sign out". The paths this feature adds show "Page not found".
- S2: Given the switch is on and no session, when a user opens a page, then the browser goes to the provider's sign-in,
  and afterwards to the page first asked for, path and query included. Every account the provider lets in for this client
  may use the whole UI; restricting accounts is the provider's task until #752.
- S3: Given a session, when any page is shown, then the navigation row (wide window) and the drawer (narrow window) show
  the user name and "Sign out". The name is `preferred_username`, else `name`, else `sub`, whether the provider puts
  the claim into the ID token or offers it only at its UserInfo endpoint.
- S4: Given a session, when the user chooses "Sign out", then the session ends and the provider's end-session page is
  called when it has one. The browser ends on `/signed-out`, for a provider with an end-session page only when
  `/signout-callback-oidc` is registered there and the provider returns to it. The page reads "Signed out" and "You are
  signed out of DockerUpdateGuard. You may still be signed in at your identity provider.", with a "Sign in" link to `/`.
- S5: Given a page open in the browser, when its session expires, or is signed out in another tab, then the server ends
  the page within one minute, whether or not the browser cooperates. The page cannot be resumed, also not when the
  browser meanwhile holds a newer session, of the same or another user; a reload leads to sign-in. Whatever the
  user had started there (container action, vulnerability rescan, *Check image updates*, *Register and scan*) runs to its
  end. This also holds, with the switch on or off, when the browser is closed, which stops the last two today.
- S6: Given a session, when the application restarts or its container is replaced on the same database, then the user
  continues without signing in again.
- S7: Given the UI is opened over plain HTTP by a LAN name or address, when a user signs in and out, then both complete.
- S8: Given a TLS-terminating proxy and `ForwardedHeaders` set up for it, when a user signs in and out, then both
  complete and the provider gets redirect addresses with `https` and the public host name.

## Errors and edge cases

- E1: The provider is unreachable or its metadata is unusable: the application starts and scans run. A sign-in attempt
  shows the `/error` page ("Unexpected error") within 15 seconds, also when the provider's host drops all packets; once
  the provider is back, the next attempt works without a restart.
- E2: Sign-in fails after the provider was reached (cancelled, refused, took too long, a forged or replayed callback, a
  wrong client secret): `/error`, no session. No detail is shown; the log has a warning or error.
- E3: Sign-out always ends the session first; while the database fails, it cannot, and shows `/error` instead. The
  browser shows `/signed-out` when the provider has no end-session endpoint or its metadata cannot be loaded (within 15
  seconds). When the endpoint is known but down, the browser may show its own connection error; `/` then leads to
  sign-in.
- E4: With a session, "Sign out" sent without a valid anti-forgery token is answered 400 and the session stays. No other
  request ends a session, so another site cannot sign a user out.
- E5: "Sign out" is chosen on a page whose session has already ended: without a session the token is not checked,
  nothing changes and the browser goes to `/signed-out`.
- E6: `/error`, `/not-found` and `/signed-out` without a session show their message and the brand link to `/`, but no
  navigation entries, user name, version or connection notice: those would reveal data or blame a proxy for a connection
  that needs sign-in. The menu button and the dark-mode toggle need that connection too and are left out.
- E7: An address that does not exist, opened without a session, leads to sign-in like any page and shows "Page not
  found" afterwards.
- E8: `/_blazor` requests without a session are answered 401 and not redirected: a script cannot follow a redirect
  to another site, and each redirect would leave further cookies behind while the browser retries.
- E9: The address to return to after sign-in names another site: it is ignored and `/` opens.
- E10: The user name is very long or contains markup: it is shown as text and shortened, the full name as tooltip; the
  header keeps its height and its other controls.
- E11: Invalid settings with the switch on stop the start, all violations reported together, each with its key
  and never the value (prefix `DockerUpdateGuard:Authentication:`):
  - `Authority`, `ClientId`, `ClientSecret` blank: `'<key>' must be configured when authentication is enabled`
  - `Authority` not absolute, or with user info, query or fragment:
    `'<key>' must be an absolute URL without user info, query or fragment`
  - `Authority` with another scheme than `https`, or `http` without the opt-in:
    `'<key>' must use https, or http when '<full key of AllowInsecureHttp>' is set`
  - `Scopes` without `openid`: `'<key>' must contain 'openid'`
  - `SessionLifetimeMinutes` out of range: `'<key>' must be between 5 and 43200`

  With the switch off these rules do not apply.
- E12: The provider sends a large ID token (many groups): sign-in and sign-out work, also behind a proxy with small
  header buffers. A token too long for the sign-out address is left out there and the client id sent instead; the
  provider may then ask the user to confirm. The same holds when the end-session endpoint is malformed, or `http` while
  `Authority` is `https`: the token would reach the log or travel unencrypted.
- E13: UserInfo is missing, fails, or answers for another `sub`: sign-in succeeds with the name from the ID token. A blank
  claim counts as absent.

## Non-functional requirements

- N1: Section `DockerUpdateGuard:Authentication`, read once at startup: `Enabled` (`false`), `Authority` (empty),
  `AllowInsecureHttp` (`false`), `ClientId` and `ClientSecret` (empty), `Scopes` (`openid`, `profile`),
  `SessionLifetimeMinutes` (`480`). The shipped `appsettings.json` has an empty `Scopes` list, which means the default; a
  configured list replaces it as a whole.
- N2: `AllowInsecureHttp` concerns the provider only. While `Authority` is `http`, each start logs one warning that names
  the key and that the client secret and tokens travel unencrypted.
- N3: Authorization code flow with PKCE, `response_mode=query`, a confidential client, callbacks `/signin-oidc` and
  `/signout-callback-oidc`. Nothing in it depends on one provider product.
- N4: Without a session only these answer: static assets, `/error`, `/not-found`, `/signed-out`, the two callbacks and
  the sign-out request (E5). Everything else needs one.
- N5: A session lasts `SessionLifetimeMinutes` from sign-in, whatever the user does, and ends earlier when the browser
  discards its session cookies.
- N6: The session, correlation and nonce cookies are `HttpOnly` and `SameSite=Lax`, and `Secure` exactly when the request
  is HTTPS (behind a trusted proxy: the forwarded scheme).
- N7: The session cookie holds only a protected session key. The claims the name needs and the ID token for sign-out are
  kept with the session in the database, protected by the keys of N9; access and refresh tokens are not kept. The size
  of the token never changes the size of the cookie. Sign-out deletes the stored session, so a copied cookie is
  worthless from then on; expired sessions are removed by the cleanup job.
- N8: The client secret never appears in a page, trace or log, at any log level. Authorization codes, tokens and cookie
  values never appear in a page or trace, nor in a log at the shipped log levels. The documentation warns that the
  platform logs codes and cookies when `Microsoft.AspNetCore` is set to `Information` or lower.
- N9: With the switch on, the keys that protect the sessions are stored in the application's database, unencrypted: who
  can read the database or its backups can take over a session. The documentation says so. The tables are created on
  every upgrade; with the switch off nothing is stored in them.

## Acceptance criteria

- AC1: With the switch off, anonymous requests get every page as today, without user name or "Sign out", and the added
  paths show "Page not found" (S1).
- AC2: With the switch on and no session, a page request, also for an unknown address, is redirected to the provider and
  `/_blazor/negotiate` is answered 401 without a redirect; static assets, `/error`, `/not-found` and `/signed-out` are
  served (S2, E7, E8, N4).
- AC3: Each rule of E11 fails startup with its message, without the configured value; the same values pass with the
  switch off. With the shipped `appsettings.json` the defaults of N1 apply, and `Scopes__0=openid` alone requests
  only `openid` (E11, N1).
- AC4: At most one minute after its session expired or was signed out, an open page reacts to nothing any more, also after
  signing in as another user in the same browser and reconnecting; the next page request without a session leads to
  sign-in, and a container action already started completes (S5).
- AC5: With a session, a sign-out request without a valid anti-forgery token is answered 400 and the session stays valid;
  GET requests to the sign-out address and to `/signout-oidc` leave it valid too (E4).
- AC6: A session cookie issued before a restart is accepted by a new application instance on the same database, and with
  the switch off no key is stored (S6, N9).
- AC7: With the UI opened over plain HTTP under a name other than `localhost`, sign-in and sign-out complete, and the
  three cookies have the attributes of N6 on HTTP and on HTTPS (S7, N6).
- AC8: Sign-in uses the flow of N3 and returns to the requested path and query; a return address on another site opens
  `/` instead (S2, E9, N3).
- AC9: Row and drawer show the user name in the order of S3, from the ID token or the UserInfo endpoint, as text and
  shortened when long, with "Sign out"; in each case of E13 sign-in succeeds with the ID token's name (S3, E10, E13).
- AC10: Sign-out ends the session in every case. With a known end-session endpoint the browser is sent there with the ID
  token (E12: with the client id) and returns to `/signed-out`; when that endpoint is down, the session has ended all the same;
  without the endpoint, or without loadable metadata, it ends on `/signed-out`. A sign-out sent with the open page's token
  after its session ended leads to `/signed-out` (S4, E3, E5, E12).
- AC11: With the provider unreachable the application starts and its background jobs run; a sign-in attempt shows
  `/error` within 15 seconds, also when the host never answers, and one after the provider's return succeeds without a
  restart (E1).
- AC12: A failed callback shows `/error` without detail, creates no session and is logged (E2).
- AC13: Behind a trusted TLS-terminating proxy, the nginx configuration documented in `hosting.md` unchanged, sign-in and
  sign-out complete with an ID token of 100 groups, with `https` and the public host in both redirect addresses (S8, E12).
- AC14: `/error`, `/not-found` and `/signed-out` without a session show none of the elements E6 leaves out (E6).
- AC15: A session ends `SessionLifetimeMinutes` after sign-in despite activity. No access or refresh token is stored, a
  cookie copied before sign-out is refused after it, and expired sessions are removed (N5, N7).
- AC16: No page, trace or log entry of a successful and a failed sign-in at the shipped log levels contains a value of N8,
  and none at `Trace` the client secret; an `http` `Authority` logs the warning of N2 once per start (N2, N8).
- AC17: *Check image updates* and *Register and scan*, once started, complete and record their result when their page
  ends before them, by the end of its session or a closed browser, with the switch on and off; no error is logged for the
  missing page (S5).

## Out of scope

- A role for container actions and the user in the action history (#752).
- Keycloak example, compose files and step-by-step provider and operator instructions (#753).
- Local accounts, several providers at once, API tokens, and a sign-in for anything but the UI.
- Central revocation: an account disabled at the provider keeps its session until it expires;
  `SessionLifetimeMinutes` bounds that.
- Encrypting the stored keys (N9).

## Open questions

- May the application have a sign-in at all, given the guarantee in `.squad/project.md`? Answered: yes, for the enabled
  case (Product Manager, #569).
- Where does the browser end after sign-out? Answered: Lead decision, on an anonymous `/signed-out`
  page; any other page would start a new sign-in at once.
- Does signing out also end other open tabs? The issue names expiry only. Answered: Lead decision, yes, within the same minute;
  otherwise a signed-out browser could still run actions for up to 30 days.
- Is "challenged" for `/_blazor` a redirect? Answered: Lead decision, no, 401 (E8).
- Which claims source counts for the name? Answered: Lead decision, the ID token and UserInfo, because "any compliant provider"
  includes those that send profile claims only at UserInfo.
- Where is the session kept, given that a large ID token in the cookie breaks sign-in behind common proxies? Answered:
  in the database, with only a key in the cookie (N7; Product Manager).
- Must scans started from a page survive its session? Answered: yes, all of them (S5, AC17; Product
  Manager).
- What does the target host offer? Answered: not needed here. This change installs nothing; the question belongs to #753.

## Area documents

- `docs/areas/sign-in.md` (new, because `hosting.md` and `web-ui.md` are close to their size limit): settings and
  validation, flow, what is anonymous, session lifetime and end, sign-out, failures, stored keys, security limits.
- `docs/areas/hosting.md`: *Security posture* states the perimeter for the switched-off case and links to sign-in;
  *HTTP pipeline*, *Configuration reload* and *Reverse proxy* mention it.
- `docs/areas/web-ui.md`: the "no sign-in" sentence, the `/signed-out` route and the two scans that outlive their page.
- `docs/areas/layout-navigation.md`: user name and "Sign out" in row and drawer; the reduced layout without a session.
- `docs/areas/telemetry.md`: the values of N8 and the log-level warning.
- `docs/areas/container-actions.md`: "no sign-in" holds for the switched-off case only; the requester stays `UI` until
  #752.

Outside the area documents, the "no sign-in" statements of `README.md` (Portainer), `INSTALL.md` (*Security notes*) and
`docs/ARCHITECTURE.md` (security posture, Portainer and the table of limits) are limited to the switched-off case too.

## Challenge

- M1 (unreachable provider at sign-out): accepted. S4, E3 and AC10 now separate no endpoint, metadata not loadable, and
  endpoint known but down; one test each. Rejected: always showing `/signed-out` first and offering the provider's
  sign-out from there. It departs from the issue and adds a click to every sign-out for a rare failure.
- M2 (large ID token): accepted. Only a session key is in the cookie, the rest is in the database (N7, E12, AC13). It
  costs a second table and a lookup per page request, and also makes a copied cookie worthless after sign-out. Rejected:
  keeping everything in the cookie without tokens above about 1 KB, an ordinary size, so many
  providers would ask for a confirmation at sign-out; and documenting proxy buffers only, which leaves other proxies failing. The
  Product Manager confirmed the database. The same token in the sign-out address would exceed the same buffers, hence the rule in E12.
- M3 (page resumed under another session): accepted. S5 and AC4 require the page itself to end, not its connection, with
  the test of a second user in the same browser.
- M4 (started scans): accepted, confirmed in the code: both pages use services of the page's own scope. The Lead
  recommended limiting the promise and leaving the two scans to a follow-up issue; the Product Manager decided to fix
  them here: they get a scope of their own, as container actions and vulnerability rescans have (S5, AC17).
- m1 (token bound to the user): accepted, E4, E5, AC5, AC10.
- m2 (`/signout-oidc`): accepted, E4 and AC5 instead of N4 and AC2.
- m3 (`/signed-out` layout): accepted, E6 and AC14; menu button and dark-mode toggle are left out on the three pages.
- m4 (platform logs): accepted by limiting N8 to the shipped log levels, with a documented warning; the client secret
  stays excluded at every level (AC16). Suppressing the platform's own messages would hide them from an operator who
  asked for them, and a code is single-use and bound to PKCE and the client secret.
- m5 (`Scopes` merge): accepted, N1 and AC3.
- m6 (UserInfo): accepted, E13 and AC9; an answer for another `sub` counts as a failure as well.
- m7 (dropped packets): accepted, 15 seconds in E1 and AC11, for sign-out in E3.
- m8 (registered callback): accepted, S4.
- m9 (documents): accepted, *Area documents*.
