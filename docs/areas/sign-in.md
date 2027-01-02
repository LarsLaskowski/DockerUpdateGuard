# Sign-in

## Scope

The optional sign-in of the web UI at an OpenID Connect provider: its settings, the sign-in flow, the role for
container actions, which addresses are open, how a session is kept and ends, sign-out and failures. Operators rely on it to keep others out of the UI, users
to sign in and out. It is off by default.

## Behavior

### The switch

- `DockerUpdateGuard:Authentication:Enabled` (`false`) switches the sign-in on. While it is off the UI has no sign-in,
  no user name and no *Sign out*, the addresses this area adds (`/sign-out`, `/signed-out` and the callbacks) show
  "Page not found", and everyone who reaches the application can see every page and start every action.
- With the switch on, every account the provider lets in for this client may use the whole UI, except that container
  actions need the [role](#the-role-for-container-actions) ([who may run them](container-actions.md#who-may-run-actions)).
  Restricting who may use the rest is the provider's task.

### Settings

The section `DockerUpdateGuard:Authentication` is read once at startup; a change needs a restart. With environment
variables the keys read `DockerUpdateGuard__Authentication__<Key>`.

| Key | Default | Meaning |
| --- | --- | --- |
| `Enabled` | `false` | Requires a sign-in |
| `Authority` | empty | Address of the provider (its issuer) |
| `AllowInsecureHttp` | `false` | Allows an `http` `Authority` |
| `ClientId` | empty | Client id registered at the provider |
| `ClientSecret` | empty | Secret of that confidential client |
| `Scopes` | `openid`, `profile` | Requested scopes; an empty list means the default, a configured list replaces it as a whole |
| `SessionLifetimeMinutes` | `480` | Lifetime of a session, 5–43200 |
| `RoleClaimType` | `roles` | Name of the ID token claim with the roles of the user |
| `ContainerActionRole` | empty | Role required for container actions; required with `Enabled`, also without Portainer |

With the switch on, an invalid section stops the start. All violations are reported together, each naming its key
(prefix `DockerUpdateGuard:Authentication:`) and never the value:

- `Authority`, `ClientId`, `ClientSecret`, `RoleClaimType` or `ContainerActionRole` blank: `'<key>' must be configured when authentication is enabled`;
- `Authority` not an absolute URL with a host, or with user info, an `@`, a query, a fragment, a backslash, white space
  or a control character: `'<key>' must be an absolute URL without user info, query or fragment`;
- `Authority` with another scheme than `https`, or `http` without the opt-in:
  `'<key>' must use https, or http when '<key of AllowInsecureHttp>' is set`;
- `Scopes` without `openid`: `'<key>' must contain 'openid'`;
- `SessionLifetimeMinutes` out of range: `'<key>' must be between 5 and 43200`.

With the switch off these rules do not apply. `AllowInsecureHttp` concerns the provider only: while `Authority` is
`http`, each start logs one warning that names the key and that the client secret and tokens travel unencrypted (event
ID 1011). Under an `https` authority the provider's signing keys are not fetched over `http`, and metadata that names a
token, UserInfo or pushed authorization endpoint on `http` is unusable.

### Provider and sign-in flow

- The provider is any OpenID Connect provider that offers all of the following
  ([steps with Keycloak](../../INSTALL.md#sign-in-with-keycloak-example),
  [with an existing realm](../../INSTALL.md#sign-in-with-an-existing-keycloak-realm)):
  - a discovery document below the configured `Authority`, reachable under that same address from the browser and from
    the application container;
  - the authorization code flow with PKCE and `response_mode=query`;
  - a confidential client, which the application is, whose secret the provider accepts in the body of the token request;
  - the two redirect addresses below;
  - for container actions, [the role](#the-role-for-container-actions) as a string or a list of strings in a top-level
    ID token claim.
- The scopes `openid` and `profile` are requested by default. A provider that puts the role claim into the ID token only
  for another scope needs that scope in `Scopes`. An end-session page is optional ([Sign-out](#sign-out)).
- Register the redirect address `/signin-oidc` and the post-logout redirect address `/signout-callback-oidc` there, with
  the scheme and host name the browser uses. The application builds both from the scheme and host of the request it
  sees; behind a TLS-terminating proxy that needs
  [forwarded headers](hosting.md#reverse-proxy).
- A request without a session is sent to the provider and returns afterwards to the path and query first asked for. An
  address to return to that names another site is ignored and `/` opens.
- The user name shown is `preferred_username`, else `name`, else `sub`; a blank claim counts as absent. The claims come
  from the ID token and, when the provider has one, its UserInfo endpoint. When UserInfo is missing, fails or answers
  for another subject, the sign-in succeeds with the ID token's claims (event ID 1014 for a failure).
- A new sign-in in a browser that still holds a session ends that session first.

### The role for container actions

- The role is checked at each sign-in, against the claims of the ID token only. A role that only the UserInfo endpoint
  reports does not count.
- `RoleClaimType` is the literal, case-sensitive name of a top-level claim: `https://example.org/roles` works, and
  `realm_access.roles` does not reach into an object.
- The claim may hold one string or a list of strings, and one of them must equal `ContainerActionRole` exactly, case
  included. A single string is not split at spaces or commas. A number, boolean, null, object or nested list never
  counts, and neither does a missing claim, a different case or a part of a value. Both settings are compared as
  configured, without trimming.

### Open addresses

Without a session only these answer: static assets, `/error`, `/not-found`, `/signed-out`, `/signin-oidc`,
`/signout-callback-oidc` and the sign-out request (`POST /sign-out`). Everything else needs a session, an address that
does not exist included: it leads to sign-in and shows "Page not found" afterwards. A request for `/_blazor` without a
session is answered 401, not redirected: a script cannot follow a redirect to another site.

### Sessions

- A session lasts `SessionLifetimeMinutes` from sign-in, whatever the user does, and ends earlier when the browser
  discards its session cookies. It survives a restart of the application or a replaced container on the same database.
- The session cookie holds only a protected random session key; the claims the name needs and the ID token are kept
  with the session in the database, protected by the data protection keys. Access and refresh tokens are not kept. The
  size of the ID token therefore does not change the size of the cookie.
- When the sign-in granted the role for container actions, the session also keeps the configured claim name and role,
  and no other role. It has the role only while both settings still have those values, across a restart too; after a
  change of one, and for a session made before the role existed, the user has to sign in again. A role granted or
  withdrawn at the provider takes effect at the user's next sign-in; until then the session keeps what it had.
- The cookie `DockerUpdateGuard.Session` and the provider's correlation and nonce cookies are `HttpOnly` and
  `SameSite=Lax`, and `Secure` exactly when the request is HTTPS (behind a trusted proxy: the forwarded scheme). The UI
  can therefore be used over plain HTTP under a LAN name or address.
- Expired sessions are removed by the [scan cleanup](scan-engine.md#retention-and-cleanup).

### Open pages

- An open page ends when its session expires or is signed out, when it is resumed or reconnected under another session,
  or when its session cannot be read while the page opens. A sign-out in the same application process ends the page at
  once, an expiry within 30 seconds, and no input is processed after either.
- An ended page shows only "Your session has ended." with a *Sign in* link to the address it was showing; a page that
  ends while it opens never becomes interactive instead, so it keeps its first render and shows the [connection
  notice](layout-navigation.md#connection-notice). It does not reload or navigate by itself, so a provider that still
  has a session cannot undo a sign-out without a click. The one exception: when the connection was cut and the browser
  holds another session, the framework reloads the page on the refused reconnect; it then opens under that session and
  shows nothing of the ended one.
- What the user had started on the page, a container action, a vulnerability rescan, *Check image updates* or
  *Register and scan*, runs to its end.

### Sign-out

- The navigation row and the drawer offer *Sign out* ([Layout and navigation](layout-navigation.md)). It ends the
  stored session first, so a copied cookie is worthless from then on, and then calls the provider's end-session page
  when it has one.
- The browser ends on `/signed-out`: "Signed out", "You are signed out of DockerUpdateGuard. You may still be signed in
  at your identity provider." with a *Sign in* link to `/`. For a provider with an end-session page it gets there only
  when the provider has `/signout-callback-oidc` registered and returns to it. Without an end-session endpoint, or when
  the provider's metadata cannot be loaded, the browser goes to `/signed-out` directly. When the endpoint is known but
  down, the browser may show its own connection error; the session has ended all the same.
- The ID token goes to the end-session page as a hint only when it has at most 2000 characters and the endpoint is
  well-formed and `https` (`http` only under an `http` authority). Otherwise the client id is sent instead, and the
  provider may ask the user to confirm.
- With a session, a sign-out request without a valid anti-forgery token is answered 400 and the session stays. Without
  a session nothing changes and the browser goes to `/signed-out`. Another site therefore cannot sign a user out.

### Without a session

`/error`, `/not-found` and `/signed-out` show their message and the brand link to `/`, but no navigation, user name,
version, menu button, dark-mode toggle or connection notice
([Layout and navigation](layout-navigation.md#signed-in-and-without-a-session)).

### Stored keys

With the switch on, the data protection keys are stored in the application's database, **unencrypted**: whoever can read
the database or a backup of it can take over a session. The session tables are created on every upgrade; with the switch
off nothing is stored in them. Turning the sign-in on changes the protection keys once, so a stored dark-mode choice is
lost once.

## Limits and errors

- **Provider unreachable or unusable:** the application starts and scans run. A sign-in attempt shows `/error` after at
  most 10 seconds of waiting for the metadata (event ID 1013), and works again without a restart once the provider is
  back. Once the metadata is known, a provider that is down shows the browser's own error.
- **Failed sign-in** (cancelled, refused, too late, a forged or replayed callback, a wrong client secret): `/error`
  without detail, no session, and a warning (event ID 1012).
- **Database failing:** a session that cannot be read within 5 seconds counts as none for that request (event ID 1015).
  Pages show `/error` rather than sending the user to the provider, open addresses are served, sign-out shows `/error`
  and ends nothing, and the session is valid again afterwards. A page already open goes on; a page opening then ends.
- **Logs and traces:** the client secret never appears in a page, trace or log, at any level. Authorization codes, tokens
  and cookie values never appear in a page or trace, nor in a log at the shipped log levels. Setting
  `Microsoft.AspNetCore` to `Information` or lower makes the platform log codes and cookies. The user name and
  the user's roles appear in no trace or metric and in no log entry of the application at any level, nor in one of the
  platform at the shipped log levels.
- **No central revocation:** an account disabled at the provider keeps its session until it expires;
  `SessionLifetimeMinutes` bounds that.
- **One process:** a sign-out reaches the open pages of the process it arrives at; another process on the same database
  would end them only at expiry.
- **Cookies across ports:** Browsers send cookies to every port of a host name. Another web application under
  the same name or address receives the session cookie and can take over the session, so give DockerUpdateGuard a host
  name of its own when other applications on that host are not trusted.

## Related decisions

- [0120](../decisions/0120-the-application-signs-users-in-itself-at-any-openid-connect-provider.md): the application
  signs users in itself.
- [0121](../decisions/0121-sessions-and-the-keys-that-protect-them-are-kept-in-the-database.md): sessions and keys are
  kept in the database.
- [0122](../decisions/0122-a-page-is-bound-to-the-session-it-was-opened-under.md): a page is bound to its session.
- [0124](../decisions/0124-the-role-for-container-actions-comes-from-the-id-token-and-is-proven-by-the-session.md): the
  role for container actions comes from the ID token and is proven by the session.

## Not here

- Forwarded headers and the reverse proxy: [Hosting and configuration](hosting.md#reverse-proxy).
- The row, the drawer and the user name in them: [Layout and navigation](layout-navigation.md).
- Who may run container actions: [Container actions](container-actions.md).