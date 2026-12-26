# 0121: Sessions and the keys that protect them are kept in the database

- **Status:** Proposed
- **Date:** 2026-12-26
- **Area:** Sign-in
- **Source:** Issue #751
- **Supersedes:** —

## Context

A session has to survive a restart, and sign-out hands the ID token back to the provider. In a cookie, that token
makes the response of the sign-in exceed the 4 KB header buffer many proxies have by default: measured, a token of
1272 bytes gave 4.2 KB and one with 100 groups 19.7 KB, and nginx answered 502. The container's file system is lost with
the container, and the database is the only storage every deployment has.

## Options considered

1. **Everything in the cookie, the token dropped above about 1 KB** — no table, but an ordinary token is that large, so
   many providers would ask for a confirmation at sign-out.
2. **Everything in the cookie, with proxy buffer settings documented** — leaves every other proxy failing.
3. **Sessions in the database, a key in the cookie** — a table and a lookup per request; the cookie stays small, and
   sign-out really ends the session.
4. **Sessions in memory** — no table, but a restart signs everyone out.
5. **Encrypting the protection keys with a configured certificate or secret** — protects a stolen backup, but adds a
   second secret whose loss signs everyone out.

## Decision

The session is a database row, encrypted with the platform's data protection keys; the cookie holds only its protected
random key (option 3, decided by the Product Manager). The data protection keys are kept unencrypted in the same
database, only when sign-in is enabled.

## Consequences

- While the database fails, no session can be checked or ended: pages and sign-out show the error page, and the session
  is valid again afterwards.
- Whoever can read the database or a backup can take over sessions; the documentation says so.
- The tables exist in every installation and stay empty without sign-in.
- Enabling sign-in changes the protection keys once, so the browser's stored dark-mode choice is lost once.
- A new sign-in in a browser with a session ends that session first; otherwise the platform would write the new user into
  the old session's row, and pages of the old user would go on.
