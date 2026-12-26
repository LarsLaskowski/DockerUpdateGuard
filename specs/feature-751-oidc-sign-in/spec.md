# Spec: Optional OpenID Connect sign-in for the UI

Source: Issue #751 (part 1 of 3 of #569; needs #283, merged)
Status: Draft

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
- S4: Given a session, when the user chooses "Sign out", then the session ends, the provider's end-session page is
  called when it has one, and the browser ends on `/signed-out`. That page reads "Signed out" and "You are signed out of
  DockerUpdateGuard. You may still be signed in at your identity provider.", with a "Sign in" link to `/`.
- S5: Given a page open in the browser, when its session expires, or is signed out in another tab, then the server ends
  the page's connection within one minute, whether or not the browser cooperates; a reload leads to sign-in. A scan or
  action already started runs to its end.
- S6: Given a session, when the application restarts or its container is replaced on the same database, then the user
  continues without signing in again.
- S7: Given the UI is opened over plain HTTP by a LAN name or address, when a user signs in and out, then both complete.
- S8: Given a TLS-terminating proxy and `ForwardedHeaders` set up for it, when a user signs in and out, then both
  complete and the provider gets redirect addresses with `https` and the public host name.

## Errors and edge cases

- E1: The provider is unreachable or its metadata is unusable: the application starts and scans run. A sign-in attempt
  shows the `/error` page ("Unexpected error"); once the provider is back, the next attempt works without a restart.
- E2: Sign-in fails after the provider was reached (cancelled, refused, took too long, a forged or replayed callback, a
  wrong client secret): `/error`, no session. No detail is shown; the log has a warning or error.
- E3: The provider is unreachable at sign-out, or has no end-session endpoint: the session ends all the same and the
  browser shows `/signed-out`.
- E4: "Sign out" is sent without a valid anti-forgery token: answered 400, the session stays.
- E5: "Sign out" is chosen on a page whose session has already ended: `/signed-out`, no error.
- E6: `/error` and `/not-found` without a session show their message and the brand link to `/`, but no navigation entries,
  user name, version or connection notice: those would reveal data or blame a proxy for a connection that needs sign-in.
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

## Non-functional requirements

- N1: Section `DockerUpdateGuard:Authentication`, read once at startup: `Enabled` (`false`), `Authority` (empty),
  `AllowInsecureHttp` (`false`), `ClientId` and `ClientSecret` (empty), `Scopes` (`openid`, `profile`),
  `SessionLifetimeMinutes` (`480`). A configured `Scopes` list replaces the default list as a whole.
- N2: `AllowInsecureHttp` concerns the provider only. While `Authority` is `http`, each start logs one warning that names
  the key and that the client secret and tokens travel unencrypted.
- N3: Authorization code flow with PKCE, `response_mode=query`, a confidential client, callbacks `/signin-oidc` and
  `/signout-callback-oidc`. Nothing in it depends on one provider product; claim names are used as the provider sends them.
- N4: Without a session only these answer: static assets, `/error`, `/not-found`, `/signed-out`, the two callbacks and
  the sign-out request (E5). Everything else needs one, including pages added later.
- N5: A session lasts `SessionLifetimeMinutes` from sign-in, whatever the user does, and ends earlier when the browser
  discards its session cookies.
- N6: The session, correlation and nonce cookies are `HttpOnly` and `SameSite=Lax`, and `Secure` exactly when the request
  is HTTPS (behind a trusted proxy: the forwarded scheme).
- N7: The session holds the claims the name needs and the ID token for sign-out; access and refresh tokens are not kept.
- N8: The client secret, authorization codes, tokens and cookie values never appear in a page, log or trace.
- N9: With the switch on, the keys that protect the session are stored in the application's database, unencrypted: who
  can read the database or its backups can forge a session. The documentation says so. The table is created on every
  upgrade; with the switch off nothing is stored in it.

## Acceptance criteria

- AC1: With the switch off, anonymous requests get every page as today, without user name or "Sign out", and the added
  paths show "Page not found" (S1).
- AC2: With the switch on and no session, a page request, also for an unknown address, is redirected to the provider and
  `/_blazor/negotiate` is answered 401 without a redirect; static assets, `/error`, `/not-found` and `/signed-out` are
  served (S2, E7, E8, N4).
- AC3: Each rule of E11 fails startup with its message, without the configured value; the same values pass with the
  switch off, and the defaults of N1 apply, a configured `Scopes` list replacing the default (E11, N1).
- AC4: The connection of an open page is ended by the server at most one minute after its session expired or was signed
  out; the next page request leads to sign-in (S5).
- AC5: A sign-out request without a valid anti-forgery token is answered 400 and the session stays valid (E4).
- AC6: A session cookie issued before a restart is accepted by a new application instance on the same database, and with
  the switch off no key is stored (S6, N9).
- AC7: With the UI opened over plain HTTP under a name other than `localhost`, sign-in and sign-out complete, and the
  three cookies have the attributes of N6 on HTTP and on HTTPS (S7, N6).
- AC8: Sign-in uses the flow of N3 and returns to the requested path and query; a return address on another site opens
  `/` instead (S2, E9, N3).
- AC9: Row and drawer show the user name in the order of S3, from the ID token or the UserInfo endpoint, as text and
  shortened when long, with "Sign out" (S3, E10).
- AC10: Sign-out ends the session, calls the end-session endpoint with the ID token when there is one, and ends on
  `/signed-out`, also when the provider is unreachable or has no such endpoint, or the session had already ended (S4, E3, E5).
- AC11: With the provider unreachable the application starts and its background jobs run; a sign-in attempt shows `/error`,
  and one after the provider's return succeeds without a restart (E1).
- AC12: A failed callback shows `/error` without detail, creates no session and is logged (E2).
- AC13: Behind a trusted TLS-terminating proxy, sign-in and sign-out complete, with `https` and the public host in both
  redirect addresses (S8).
- AC14: `/error` and `/not-found` without a session show no navigation entries, user name, version or connection notice (E6).
- AC15: A session ends `SessionLifetimeMinutes` after sign-in despite activity, and holds no access or refresh token
  (N5, N7).
- AC16: No log entry or trace of a successful and a failed sign-in contains a value of N8; an `http` `Authority` logs the
  warning of N2 once per start (N2, N8).

## Out of scope

- A role for container actions and the user in the action history (#752).
- Keycloak example, compose files and step-by-step provider and operator instructions (#753). This change documents
  the settings and the behavior only.
- Local accounts, several providers at once, API tokens, and a sign-in for anything but the UI.
- Central revocation: an account disabled at the provider keeps its session until it expires, and a session cookie copied
  before sign-out opens pages until then. `SessionLifetimeMinutes` bounds both.
- Encrypting the stored keys (N9).

## Open questions

- May the application have a sign-in at all, given the guarantee in `.squad/project.md`? Answered: yes, for the enabled
  case (Product Manager, #569).
- Where does the browser end after sign-out? The issue does not say. Answered: Lead decision, on an anonymous `/signed-out`
  page. Any other page would start a new sign-in at once, and a provider that still knows the user would sign them
  straight back in.
- Does signing out also end other open tabs? The issue names expiry only. Answered: Lead decision, yes, within the same minute;
  otherwise a signed-out browser could still run actions for up to 30 days.
- Is "challenged" for `/_blazor` a redirect? Answered: Lead decision, no, 401 (E8).
- Which claims source counts for the name? Answered: Lead decision, the ID token and UserInfo, because "any compliant provider"
  includes those that send profile claims only at UserInfo.
- What does the target host offer? Answered: not needed here. This change installs nothing and describes no provider
  page; the question belongs to #753.

## Area documents

- `docs/areas/sign-in.md` (new, because `hosting.md` and `web-ui.md` are close to their size limit): settings and
  validation, flow, what is anonymous, session lifetime and end, sign-out, failures, stored keys, security limits.
- `docs/areas/hosting.md`: *Security posture* states the perimeter for the switched-off case and links to sign-in;
  *HTTP pipeline*, *Configuration reload* and *Reverse proxy* mention it.
- `docs/areas/web-ui.md`: the "no sign-in" sentence and the `/signed-out` route.
- `docs/areas/layout-navigation.md`: user name and "Sign out" in row and drawer; the reduced layout without a session.
- `docs/areas/telemetry.md`: the client secret, codes, tokens and cookies among the values never recorded.
