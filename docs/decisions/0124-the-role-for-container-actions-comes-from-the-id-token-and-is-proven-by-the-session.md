# 0124: The role for container actions comes from the ID token and is proven by the session

- **Status:** Accepted
- **Date:** 2026-12-27
- **Area:** Container actions
- **Source:** Issue #752
- **Supersedes:** —

## Context

With the sign-in of [0120](0120-the-application-signs-users-in-itself-at-any-openid-connect-provider.md) every account
the provider admits could run container actions; the Product Manager asked for a role (#569). Providers name and nest
role claims differently. The application keeps only the subject and the name of a user with the session
([0121](0121-sessions-and-the-keys-that-protect-them-are-kept-in-the-database.md)), a session survives a restart, and
the settings may have changed in between. The action service is a process-wide singleton that outlives pages.

## Options considered

1. **Decide at sign-in from the ID token, keep a proof naming the claim and the role with the session, compare it with
   the current settings at each action** — a restart with other settings withdraws the role, and nothing else about the
   user is stored. Chosen.
2. **Keep only "has the role" with the session** — a session would keep the permission after the operator changed the
   role.
3. **Keep all role claims with the session** — a changed role would apply without a new sign-in, but the application
   would store group memberships it has no use for.
4. **Read the claims after the UserInfo answer is merged** — fewer steps, but a merged claim cannot be told from one of
   the signed token.
5. **An authorization policy on the page or its buttons** — the service would run whatever a caller asks; the check has
   to be where the action starts.
6. **The caller passes "allowed" and the requester's name** — a smaller service, but every caller could get it wrong.

## Decision

The sign-in checks the ID token's flat claim for the one configured role and stores a proof with the session;
`ContainerActionService` gets the user and checks the proof against the settings of the start, before every other check.
The rules are in [Container actions](../areas/container-actions.md#who-may-run-actions) and [Sign-in](../areas/sign-in.md#the-role-for-container-actions).

## Consequences

- With sign-in on, the start needs a role name even when no Docker instance uses Portainer.
- A role granted or withdrawn at the provider takes effect at the next sign-in only.
- A provider that nests roles or offers them at UserInfo only needs a mapper into a flat ID token claim (#753).
- A second role or a role per Docker instance needs another proof format; sessions then sign in again.
