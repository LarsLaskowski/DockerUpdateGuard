# Spec: Keycloak example and operator documentation for the sign-in

Source: Issue #753
Status: Draft

## Problem

The application can require a sign-in at any OpenID Connect provider and a role for container actions
([Sign-in](../../docs/areas/sign-in.md)), but an operator finds only the settings. Nothing shows a working setup, how
to get the role into the ID token, or what a provider must offer. The hosting document still presents a closed network
as the normal protection of the UI.

## Scenarios

- S1: Given a Linux Docker host without DockerUpdateGuard, when the operator follows the new `INSTALL.md` section
  top to bottom, then PostgreSQL, Keycloak and DockerUpdateGuard run from `docs/docker-compose.keycloak.yml`, and
  opening the UI leads to the Keycloak login and, after it, to the page first asked for, with the user's name shown.
- S2: Given the setup of S1 with Portainer configured for the Docker instance, when a user without the role opens a
  runtime container, then *Container actions* shows `Your account does not have the role required for container
  actions.` and no button.
- S3: Given the same, when a user with the role opens it, then the actions are offered and one runs. A role given to a
  signed-in user counts after signing out and in again.
- S4: Given a signed-in user, when they choose *Sign out*, then they end on `/signed-out`, possibly after confirming at
  Keycloak.
- S5: Given another provider, when the operator reads the documentation, then they can tell whether it fits and which
  values to register and configure.
- S6: Given a provider with a certificate of a private CA, one on a LAN without TLS, or the application behind a
  TLS-terminating proxy, when the operator reads the section, then it names the setting for that case.
- S7: Given an operator who wants no identity provider, when they start the minimal compose file as before, then the UI
  opens without a sign-in and no new variable is asked for.

## Errors and edge cases

- E1: The client secret exists only after Keycloak runs, and DockerUpdateGuard stops at startup without it. The steps
  therefore start Keycloak first, and the compose file lets it start while the secret is not yet set.
- E2: Browser and application container must reach Keycloak under the same address, since it is also the issuer.
  `localhost` and the compose service name each work for one of them only; the steps say so and use one address.
- E3: Keycloak's own realm roles are nested and not in the flat `roles` claim of the ID token. Without the mapper
  sign-in works and every user is without the role; the section names this symptom and its cause.
- E4: Without Portainer the UI shows no *Container actions* to anyone, so S2 and S3 cannot be seen; the steps say so.
- E5: Every account of the realm may use the rest of the UI; the section says so and that restricting this is the
  provider's task.

## Non-functional requirements

- N1: The Keycloak image is pinned to an exact version, never `latest`. The file's header calls it an example, names
  what makes it unfit for production, and points to `INSTALL.md`.
- N2: No usable secret is committed: the Keycloak administrator password, database password and client secret come from
  `.env`, and `.env.example` holds at most placeholders for them.
- N3: The other compose files, and the meaning of a `.env` written for them, do not change. No application code, setting
  or default changes.
- N4: Plain HTTP appears only as the LAN case, with the warning that client secret, tokens and passwords travel
  unencrypted.
- N5: The steps are written for a Linux host with Docker Compose on the LAN, over plain HTTP, opened from another machine
  by IP address or DNS name. They need no DNS and no TLS. Container actions need an existing Portainer.
- N6: The steps use the exact menu and field labels of the pinned Keycloak version and name that version, since labels
  can change with a later one. The Product Manager's run confirms them before the documentation is reviewed.

## Acceptance criteria

- AC1: Following the steps on a fresh start, sign-in and sign-out work, a user without the role cannot run container
  actions and one with it can. Manual check by the Product Manager, listed in the pull request (S1, S2, S3, S4, E1, E2,
  N5).
- AC2: The minimal compose file is unchanged and runs without any identity provider, also with the new `.env.example`
  (S7, N3).
- AC3: `docs/docker-compose.keycloak.yml` is valid on its own, pins Keycloak, is labeled an example, takes its secrets
  from `.env`, and can start Keycloak before the client secret is set (S1, E1, N1, N2).
- AC4: `INSTALL.md` has the steps in the order they are run: one address for Keycloak, realm, confidential client,
  redirect URI `/signin-oidc`, post-logout redirect URI `/signout-callback-oidc`, role, the mapper that puts the roles
  as a list into the top-level ID token claim `roles`, two users, the settings, the start and the check; with the notes
  of E2 to E5 (S1, S2, S3, S4, E2, E3, E4, E5, N6).
- AC5: The documentation lists what any provider must offer: a discovery document, the authorization code flow with
  PKCE and `response_mode=query`, a confidential client whose secret is accepted in the token request's body, both
  redirect URIs, and the role as a string or list of strings in a top-level ID token claim. An end-session page is
  optional (S5).
- AC6: The documentation names, each linked to its existing rules: a private CA through `/app/certs`, a provider without
  TLS through `AllowInsecureHttp` with the warning of N4, and behind a proxy the forwarded headers together with
  `AllowedHosts` (S6, N4).
- AC7: *Security posture* in `hosting.md` recommends the sign-in as the protection of the UI and keeps the closed
  network for deployments without it; `INSTALL.md`, `DOCKER.md`, `.env.example` and `docs/ARCHITECTURE.md` agree and lead
  to the steps (S5).

## Out of scope

- Production operation of Keycloak (TLS, its own database, backup, upgrades).
- Worked examples for other providers, and a prepared realm to import: the issue asks for steps.
- Adding Portainer to the example; the steps point to the existing Portainer settings.
- Adding the sign-in to the other compose files. Changes to the sign-in itself.

## Open questions

- Q1: What does the target host have? Answered: (Product Manager) a Linux host with Docker Compose on the LAN, plain
  HTTP, opened from another machine by IP address or DNS name, with an existing Portainer. The Product Manager builds the
  image of the branch there for AC1, because the published `latest` (1.4.1) has no sign-in (N5).
- Q2: How far may the steps rest on Keycloak's admin pages? Answered: (Product Manager) exact menu and field labels of
  the pinned version, confirmed by the Product Manager's run (N6).

## Area documents

- `docs/areas/hosting.md`, *Security posture*: the sign-in is the recommended protection; the perimeter applies without
  it.
- `docs/areas/sign-in.md`, *Provider and sign-in flow*: the requirements on a provider, complete; link to the steps in
  `INSTALL.md`.
