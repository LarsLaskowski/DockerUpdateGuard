# 0122: A page is bound to the session it was opened under

- **Status:** Accepted
- **Date:** 2026-12-26
- **Area:** Sign-in
- **Source:** Issue #751
- **Supersedes:** —

## Context

A page keeps its state in the server and talks to it over one connection, which is authenticated only when it opens. The
platform keeps a page alive across connections: on a reconnect it hands the page the user of the new connection. Measured,
a page of one user went on after its connection returned with the cookie of another. The page has to end within a minute
after its session expired or was signed out.

## Options considered

1. **Close the connection when the authentication expires** (a platform option) — the page itself survives and can be
   resumed.
2. **The platform's revalidating authentication state** — polls on the real clock and only changes the user a page sees;
   its handlers still run.
3. **An unhandled error in the page** — ends it for certain, but logs an error for every expired session.
4. **The page remembers its session, refuses input and a reconnect once that has ended, and removes its content** — a
   browser that does not cooperate keeps an empty, inert page.
5. **A database poll per open page** — also sees a sign-out in another process, at one query per page and interval; all
   requests of a deployment go to one process already.
6. **An ended page reloads by itself** — leads to sign-in without a click, but a provider that still has a session
   answers silently: a second tab would undo the sign-out just made in the first, and an unattended tab would never
   expire.

## Decision

Option 4: a page remembers the session it was opened under and ends when that session expires, is signed out, or when
another session's connection takes the page over. An ended page starts no navigation; only the user's click leads to
sign-in. Sign-out reaches the open pages inside the process.
The limits are in [Sign-in](../areas/sign-in.md).

## Consequences

- With two processes on one database, a sign-out in one ends pages in the other only at the session's expiry. This
  relies on the documented requirement that a proxy sends all requests to one instance.
- An ended page drops the browser's render acknowledgements too, so no component first rendered there becomes
  interactive. It therefore holds the marker of
  [0102](0102-the-connection-notice-is-revealed-by-the-stylesheet-until-an-interactive-render-marks-the-page.md) as plain
  markup; without it the connection notice would blame a proxy.
- After a cut connection the framework reloads an ended page by itself when the browser holds a newer session. Accepted:
  the page opens under that session, as any new tab would, and no session is created or revived.
- Work a page started has to run in a scope of its own to survive the page.
