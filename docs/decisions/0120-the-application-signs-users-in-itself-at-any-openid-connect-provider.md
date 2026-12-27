# 0120: The application signs users in itself, at any OpenID Connect provider

- **Status:** Accepted
- **Date:** 2026-12-26
- **Area:** Sign-in
- **Source:** Issue #751
- **Supersedes:** —

## Context

The UI had no authentication and relied on a trusted network. The Product Manager decided for an optional sign-in built
into the application, for any compliant provider, off by default (#569). Everything but a few addresses has to need a
session, pages added later included, and the UI may be served over plain HTTP or behind a TLS-terminating proxy.

The platform's handler covers the protocol but not all of the behavior: a failed UserInfo request fails the sign-in, the
first metadata request ignores the caller's cancellation (Microsoft.IdentityModel 8.19.2), sign-out throws without an
end-session endpoint and hands the ID token to that endpoint also over plain HTTP, and a challenge returns to whatever
path was requested, `//other.example` included. If the application does not add authentication itself, the platform adds
it before forwarded headers are processed.

## Options considered

1. **An authenticating proxy in front** — no code, but a component every operator has to run; declined in #569.
2. **The platform's handler as it is, configured through its events** — least code, but the bounded wait, the UserInfo
   fallback and the sign-out without provider metadata have no event.
3. **The platform's handler with a small subclass** — the protocol stays the platform's, only these points are ours.
4. **`[Authorize]` on every page** — visible per page, but a page added without it is open.
5. **A fallback policy that requires a user, with the open addresses marked** — closed by default.
6. **A redirect for `/_blazor` as for pages** — uniform, but a script cannot follow it to another site, and every retry
   leaves two more cookies.

## Decision

With `DockerUpdateGuard:Authentication:Enabled` the application adds cookie and OpenID Connect authentication itself,
after forwarded headers, through a subclass of the platform's handler (option 3), and a fallback policy requires a user
for every address not marked open (option 5); `/_blazor` is answered 401. The rules are in
[Sign-in](../areas/sign-in.md).

## Consequences

- Without the switch no authentication service or middleware is registered.
- An update of the platform's handler or of Microsoft.IdentityModel can change what the subclass relies on; the tests run
  the real handler against a stand-in provider.
- With an `https` provider, no secret or token goes to an address its metadata names with `http`; the opt-in for plain
  HTTP concerns an `http` provider only.
- The handler's package brings a `Microsoft.Bcl.Cryptography` with a known vulnerability; the version is pinned centrally
  until the package itself requires a fixed one.
- Every account the provider lets in may use the whole UI; container actions also need the configured role
  ([0124](0124-the-role-for-container-actions-comes-from-the-id-token-and-is-proven-by-the-session.md)).
- An account disabled at the provider keeps its session until the session expires.
