# Spec: Keycloak example and operator documentation for the sign-in

Source: Issue #753
Status: Approved by Product Manager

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
- S8: Given a running DockerUpdateGuard, configured by environment variables or by a mounted `appsettings.json`, and a
  running Keycloak with a realm in use, when the operator follows the
  section on an existing realm, then DockerUpdateGuard asks for a sign-in at that realm, without a second Keycloak, a
  new realm or a change to the realm's other clients.

## Errors and edge cases

- E1: The client secret exists only after Keycloak runs, and DockerUpdateGuard stops at startup without it. The steps
  therefore start Keycloak first, and the compose file lets it start while the secret is not yet set.
- E2: Browser and application container must reach Keycloak under the same address, since it is also the issuer.
  `localhost` and the compose service name each work for one of them only; the steps say so and use one address.
  A host firewall can block the container's way to the host's own address while the browser gets through. The steps
  check the discovery address from inside the application container before the first sign-in, and name the firewall as
  a cause when it fails.
- E3: Keycloak's own realm roles are nested and not in the flat `roles` claim of the ID token. Without the mapper
  sign-in works and every user is without the role; the section names this symptom and its cause.
- E4: Without Portainer the UI shows no *Container actions* to anyone, so S2 and S3 cannot be seen; the steps say so.
- E5: Every account of the realm may use the rest of the UI; the section says so and that restricting this is the
  provider's task.
- E6: `docker compose down` followed by `up`, or recreating the Keycloak container, keeps the realm, client, role,
  users and client secret: Keycloak's data is in a named volume. `down -v` deletes them, and the steps say so.
- E7: An existing installation keeps its compose file and takes over only the `DockerUpdateGuard__Authentication__*`
  lines. The steps say that the example is not started beside it, since container names and port collide.

## Non-functional requirements

- N1: The Keycloak image is pinned to an exact version, never `latest`. The file's header calls it an example, names
  what makes it unfit for production, and points to `INSTALL.md`.
- N2: No usable secret is committed: the Keycloak administrator password, database password and client secret come from
  `.env`, and `.env.example`
  leaves the client secret unset: a filled placeholder would pass validation and fail every sign-in.
- N3: The other compose files, and the meaning of a `.env` written for them, do not change. No application code, setting
  or default changes.
- N4: Plain HTTP appears only as the LAN case, with the warning that client secret, tokens and passwords travel
  unencrypted. The steps also name that Keycloak and every other web application under the same host name receive the
  session cookie, linked to *Cookies across ports* in `sign-in.md`.
- N5: The steps are written for a Linux host with Docker Compose on the LAN, over plain HTTP, opened from another machine
  by IP address or DNS name. They need no DNS and no TLS: they use the host's IP address, and a DNS name
  only when the application container resolves it too. Container actions need an existing Portainer.
  Keycloak's admin console does not start over plain HTTP under another name than `localhost`, so the steps open only
  the console as `localhost`, through an SSH tunnel to the host; the sign-in itself uses the host's address.
- N6: The steps use the exact menu and field labels of the pinned Keycloak version and name that version, since labels
  can change with a later one. The Product Manager's run confirms them before the documentation is reviewed.
  Dependabot raises only the patch version of the Keycloak image; a new minor or major version is raised by hand
  together with a check of the steps, as `docs/CONTRIBUTING.md` says. The steps name the minor version (such as `26.8`).

## Acceptance criteria

- AC1: Following the steps on a fresh start, sign-in and sign-out work, a user without the role cannot run container
  actions and one with it can. Manual check by the Product Manager, listed in the pull request (S1, S2, S3, S4, E1, E2,
  N5).
- AC2: The minimal compose file is unchanged and runs without any identity provider, also with the new `.env.example`
  (S7, N3).
- AC3: `docs/docker-compose.keycloak.yml` is valid on its own, pins Keycloak, is labeled an example, takes its secrets
  from `.env`, keeps Keycloak's data in a named volume, and can start Keycloak before the client secret is set.
  Dependabot leaves minor and major versions of the image alone, and `docs/CONTRIBUTING.md` describes that update (S1,
  E1, E6, N1, N2, N6).
- AC4: `INSTALL.md` has the steps in the order they are run: one address for Keycloak, realm, confidential client,
  redirect URI `/signin-oidc`, post-logout redirect URI `/signout-callback-oidc`, role, the mapper that puts the roles
  as a list into the top-level ID token claim `roles`, two users, the settings, the start, the
  check of the discovery address from inside the container, and the check that the UI asks for a sign-in. It names the
  first version that has the sign-in and that an older image ignores the settings and stays open, and has the notes of
  E2 to E7 and N4 (S1, S2, S3, S4, E2, E3, E4, E5, E6, E7, N4, N5,
  N6).
- AC5: The documentation lists what any provider must offer: a discovery document below the configured
  `Authority`, reachable under that same address from the browser and from the application container, the
  authorization code flow with PKCE and `response_mode=query`, a confidential client whose secret is accepted in
  the token request's body, both
  redirect URIs, and the role as a string or list of strings in a top-level ID token claim. It adds that
  `openid` and `profile` are requested by default, that a provider tying the role claim to another scope needs
  `Scopes`, and that an end-session page is optional (S5).
- AC6: The documentation names, each linked to its existing rules: a private CA through `/app/certs`, a provider without
  TLS through `AllowInsecureHttp` with the warning of N4, and behind a proxy the forwarded headers together with
  the top-level `AllowedHosts`, and `ForwardedHeaders:AllowedHosts` when the proxy sends another `Host` than the
  browser's (S6, N4).
- AC7: *Security posture* in `hosting.md` recommends the sign-in as the protection of the UI and keeps the closed
  network for deployments without it; `INSTALL.md`, `DOCKER.md`, `README.md`, `.env.example` and
  `docs/ARCHITECTURE.md` agree and lead
  to the steps (S5).
- AC8: `INSTALL.md` has a section of its own on connecting an existing Keycloak realm, which the example's introduction
  and its note on existing installations link. It links the example's steps for the client, its two redirect addresses,
  the role and the mapper instead of repeating them, and names what differs: the realm and its users exist, and labels
  can differ in another Keycloak version. It gives the settings for both kinds of installation, the
  `DockerUpdateGuard__Authentication__*` lines and the `DockerUpdateGuard:Authentication` block of a mounted
  `appsettings.json`, in both with the client secret from an environment variable, which wins over the file. It says
  that a change needs a restart, and names `AllowInsecureHttp` for a realm without TLS only, the
  private CA, version 1.5.0 as the first with the sign-in, that every account of the realm may use the UI, and how to
  check the result (S8, E2, E5, E7, N4).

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

## Challenge

- M1 (Keycloak's data is lost with its container): accepted. E6 is new, AC3 requires the named volume.
- M2 (Dependabot breaks the link between image and labels): accepted with the alternative. Only minor and major versions
  are ignored, so security patches still arrive; the steps name the minor version (N6, AC3).
- m1 (the check can pass on an open UI): accepted, AC4. The plan states how the branch image takes the place of
  `networlddev/dockerupdateguard:latest` in the dry run, and that `docker compose pull` would undo it.
- m2 (firewall between container and host): accepted, E2 and AC4.
- m3 (DNS name inside the container): accepted, N5. The plan adds a note on Keycloak's *Require SSL*, which by default
  allows plain HTTP only from private addresses; the dry run confirms its label and effect.
- m4 (`README.md` missing): accepted, AC7.
- m5 (two settings named `AllowedHosts`): accepted, AC6.
- m6 (discovery address, scopes): accepted, AC5.
- m7 (existing installations): accepted, E7 and AC4.
- m8 (session cookie reaches other ports): accepted, N4.
- m9 (client secret placeholder, no `:?`): accepted. N2 rules out the placeholder; E1 and AC3 already rule out a
  variable that stops Keycloak's start.
- m10 (copy button over HTTP, users' first login): accepted for the plan, no criterion. The steps have the secret
  revealed and selected by hand and create users whose first login asks for nothing more; the dry run confirms both.

## Amendments

| Criterion | Change | Reason | Step | Decided by |
| --------- | ------ | ------ | ---- | ---------- |
| AC8 | added, with S8 | The Product Manager runs a Keycloak already and asked for a section on connecting its existing realm, also for its running container with an `appsettings.json` | 7 | Product Manager |
