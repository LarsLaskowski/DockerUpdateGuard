# 0125: An action run records the signed-in user's name

- **Status:** Proposed
- **Date:** 2026-12-27
- **Area:** Container actions
- **Source:** Issue #752
- **Supersedes:** 0035 — amends it: with sign-in on, the requester of a run is the user's name; `UI` stays the value without sign-in.

## Context

[0035](0035-action-runs-are-an-audit-history-written-before-portainer-is-contacted.md) records every run with the
requester `UI`, because the application knew no user. With sign-in it does, and the history should say who stopped a
container. The column holds 100 characters, and the name is text of the provider that some users can edit themselves.

## Options considered

1. **The name the navigation shows, cleaned and cut to the column** — readable, and what #752 asks for. Chosen.
2. **The immutable subject id** — cannot be chosen by the user, but is a random id at most providers and says nothing to
   a reader.
3. **Both** — unambiguous, but needs a new column and stores a second identifier for a case nobody reported.
4. **Cut with an ellipsis as other over-long values** — shows the cut, but #752 asks for the first 100 characters.

## Decision

A run's requester is the user's shown name with sign-in on and `UI` with it off; a request without a user records none.
Cleaning and length are in [Container actions](../areas/container-actions.md#action-runs).

## Consequences

- User names are personal data in a history that is never cleaned up; they go with the Docker instance only. When
  sign-in is switched off again, everyone who reaches the application can read them.
- Two users may share a name, and one who can rename himself at the provider can appear as another, or as `UI`.
