# Plan: Keycloak example and operator documentation for the sign-in

Source: Issue #753 | [spec.md](spec.md)
Tier: standard — an example compose file, a Dependabot rule and documentation, area documents included; no code, and no
security control of the application is created or changed.
Security areas touched: Secrets in configuration, Configured URLs and their user info, Host names the UI answers, Sign-in
and sessions, Forwarded headers trust, Insecure Portainer HTTP, Docker Engine access, Container actions, CI configuration (`.github/dependabot.yml`), a new dependency (the Keycloak image)

## Problem / root cause

The sign-in exists, but no document shows a working setup: see [spec.md](spec.md), *Problem*.

## Verified facts

Keycloak rows come from reading the files of `keycloak/keycloak:26.8.4` (Docker Hub, layer `sha256:14d013b4…`,
digest checked); nothing of it was executed.

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The newest stable Keycloak on Docker Hub is 26.8.4 | tags listing of `keycloak/keycloak`, 2027-01-02 | confirmed |
| 2 | The admin console cannot start over plain HTTP under a LAN address | admin UI initializes `keycloak-js` 26.2.2 with `login-required` and `pkceMethod: "S256"`; `createUUID` and the SHA-256 digest throw `Web Crypto API is not available.` outside a secure context | confirmed |
| 3 | Under `http://localhost` the console works, and with `start-dev` and no `KC_HOSTNAME` Keycloak builds its addresses from each request, so the console may use `localhost` while the application uses the host address | to verify: P1 (a), orchestrator, step 2 | unverified |
| 4 | The admin labels of *Approach* exist as texts | `messages_en.properties` and the sources in the source maps of `keycloak-admin-ui-26.8.4.jar` | confirmed |
| 5 | The mapper type is called `User Realm Role`, and *Multivalued* is on by default | `UserRealmRoleMappingMapper.class` | confirmed |
| 6 | With it, the ID token carries `roles` as a top-level list | to verify: P1, orchestrator, step 2 | unverified |
| 7 | The copy button fails over an insecure context, and works under `localhost` | `CopyToClipboardButton.tsx` uses `navigator.clipboard` | confirmed |
| 8 | *Require SSL* has `External requests`, which lets private addresses use HTTP; a refusal reads `HTTPS required` | `SslRequired.isLocal` (loopback, site-local, link-local), login messages | confirmed |
| 9 | A named volume on `/opt/keycloak/data` is writable for Keycloak and keeps the realm | to verify: P1 (d), orchestrator, step 2 (the directory is `1000:0`, mode 775, the image runs as `1000`) | unverified |
| 10 | Blank `ClientSecret` with sign-in on stops the start, naming the key | `docs/areas/sign-in.md`, *Settings* | confirmed |
| 11 | The client secret goes in the token request's body | `OpenIdProviderStub.cs` line 345 reads it from the form | confirmed |
| 12 | Without Portainer nobody sees *Container actions* | `docs/areas/container-actions.md` (Portainer disabled: nothing is shown) | confirmed |
| 13 | Published 1.4.1 has no sign-in | `git ls-tree v1.4.1` has no `SignIn/`; milestone of the issue: v1.5.0 | confirmed |
| 14 | The application container has `wget` | to verify: dry run, Product Manager, step 7 (the runtime image is Alpine) | unverified |
| 15 | The container reaches the host's own LAN address | to verify: dry run, Product Manager, step 7 | unverified |
| 16 | A first login of a user with e-mail, first and last name and a permanent password asks for nothing more; sign-out returns to `/signed-out` | to verify: dry run, Product Manager, step 7 | unverified |
| 17 | `External requests` is a new realm's default | to verify: P1 (b), orchestrator, step 2 | unverified |
| 18 | The labels stand where *Approach* places them | to verify: dry run, Product Manager, step 7 | unverified |

**P1** (orchestrator, before Security's plan review; the issue asks for running this pinned image, so no further leave):
start `keycloak/keycloak:26.8.4` with `start-dev`, the two bootstrap variables and a named volume on
`/opt/keycloak/data`; create the realm, client, role, mapper and a user with `kcadm.sh`, leaving *Require SSL* alone.
Check: (a) discovery under `127.0.0.1` and under another address of the machine names the address asked for;
(b) `sslRequired` of the realm; (c) the payload of an ID token (direct access grants on for the probe only) has `roles` as a
top-level list; (d) realm and client secret survive removing and recreating the container. Commands and output go to
`measurements.md`. A refuted row comes back to the Lead (mode `revise`).

## Acceptance criteria

See [spec.md](spec.md).

## Tests per criterion

No unit test: see *Verification without tests*.

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | manual: the Product Manager, on a local image build of the branch head on the LAN host | — |
| AC2 | check: the Tester | — |
| AC3 | check: the Tester | — |
| AC4 | check: the Reviewer | — |
| AC5 | check: the Reviewer | — |
| AC6 | check: the Reviewer | — |
| AC7 | check: the Reviewer | — |

## Verification without tests

Steps 4 (Skeleton), 5 (Tests first) and the *Coverage gate* are not applicable: the change holds no production or test
code.

- AC1: manual: the Product Manager runs the steps on the stamped head before the review (*Dry run* below).
- AC2: check: the Tester shows that `git diff origin/main -- docs/docker-compose.minimal.yml docs/docker-compose.trivy.yml
  docs/docker-compose.full.yml` is empty, and that `docker compose -f docs/docker-compose.minimal.yml --env-file
  docs/.env.example config` exits 0 with the same output as with the `.env.example` of `origin/main` and without any
  `Authentication` key.
- AC3: check: the Tester runs `docker compose -f docs/docker-compose.keycloak.yml --env-file <scratch file> config` (no
  daemon needed): (a) all variables but the client secret set: exit 0, `ClientSecret` empty; (b) without
  `KEYCLOAK_ADMIN_PASSWORD`, and (c) without `OIDC_AUTHORITY`: a non-zero exit naming the variable; (d) `ClientSecret`
  set: it arrives. In the output the Keycloak image has an exact version and its volume is a named one. The Tester also
  confirms that `.github/dependabot.yml` parses and its entry names the image exactly as the compose file does.
- AC4: check: the Reviewer compares the section with *Approach* and the dry-run result.
- AC5: check: the Reviewer compares the list with `SignInServiceCollectionExtensions.cs` and `ContainerActionRole.cs`.
- AC6: check: the Reviewer follows each link to its rule.
- AC7: check: the Reviewer searches the named files for statements that still give the closed network as the only or
  the normal protection.

**Dry run.** Step 7, before the documentation is reviewed. On the LAN host: clone the branch, run `docker build -f
src/DockerUpdateGuard/Dockerfile -t networlddev/dockerupdateguard:latest .`, and copy `docs/docker-compose.keycloak.yml`
and `docs/.env.example` from the clone instead of the section's two downloads, which exist on `main` only after the
merge. The local tag takes the place of the published image; `docker compose pull` would undo it and is run afterwards to
return to it. Then the section from top to bottom, S1 to S4, each label compared, rows 14 to 16 and 18, and `docker
compose down` and `up -d` once (E6). A label or statement that differs goes to the Dev before the review.

**Shell procedure** (spec E1). Manual work separates the blocks, so the section is never one paste. Every block is a
single command or lines joined by `&&`: pasted whole or line by line, it stops at the first failure. No block sets a
shell variable that could be lost. A failed or skipped edit of `.env` stops compose with the name of the missing
variable, or the application with the name of the key; nothing starts unprotected, since `Enabled` is fixed to `true` in
the file. AC3 checks the compose part, the dry run the rest.

## Approach

**`docs/docker-compose.keycloak.yml`** is self-contained like the other three, from the minimal file plus Keycloak.

- Header: an example, not for production, because of development mode with its built-in database, plain HTTP and a
  bootstrap administrator; needs an image with the sign-in (1.5.0 or later); see `INSTALL.md`.
- Service `keycloak`: `keycloak/keycloak:26.8.4`, `command: ["start-dev"]`, container name `dockerupdateguard-keycloak`,
  restart as the others, port `8081:8080`, volume `dockerupdateguard-keycloak-data:/opt/keycloak/data`,
  `KC_BOOTSTRAP_ADMIN_USERNAME: admin`, `KC_BOOTSTRAP_ADMIN_PASSWORD: ${KEYCLOAK_ADMIN_PASSWORD:?…}`. No `KC_HOSTNAME`
  (fact 3).
- Service `dockerupdateguard`: as in the minimal file, `AllowedHosts:` without a value included, plus
  `DockerUpdateGuard__Authentication__` `Enabled: "true"`, `Authority: ${OIDC_AUTHORITY:?…}`, `AllowInsecureHttp: "true"`,
  `ClientId: "dockerupdateguard"`, `ClientSecret: ${OIDC_CLIENT_SECRET:-}`, `ContainerActionRole: "container-operator"`.
  No dependency on `keycloak`: the application starts without its provider.

**`docs/.env.example`** gets a last block "Sign-in with the Keycloak example", all three variables commented out, the
administrator password and the client secret without a value, the latter with the note to fill it only with the real one.

**`.github/dependabot.yml`**, `docker-compose` entry: ignore `keycloak/keycloak` for `version-update:semver-minor` and
`semver-major`, and name the reason in the comment above.

**`INSTALL.md`**, new section `## Sign-in with Keycloak (example)` before *Behind a reverse proxy*; the sentence below
the table of tiers points to it as an example, not a fourth tier. Headings `###`, numbered steps inside:

1. *Before you start*: Linux host with Compose, its LAN address (`192.168.10.20` as the sample), SSH access or a browser
   on the host, an existing Portainer for container actions; version 1.5.0 is the first with the sign-in, an older image
   ignores the settings and stays open; existing installations take only the `DockerUpdateGuard__Authentication__*`
   lines and do not start the example beside their own.
2. *Download and configure*: new directory, the two downloads, `.env` with `POSTGRES_PASSWORD`, `DOCKER_GID`,
   `KEYCLOAK_ADMIN_PASSWORD`, `AllowedHosts=192.168.10.20` (every name and address the UI is opened with),
   `OIDC_AUTHORITY=http://192.168.10.20:8081/realms/dockerupdateguard`. One address for browser
   and container, neither `localhost` nor the service name; a DNS name only if the container resolves it.
3. *Start Keycloak*: `docker compose up -d keycloak`.
4. *Open the admin console*: `ssh -L 8081:localhost:8081 <user>@192.168.10.20`, then `http://localhost:8081/admin`, user
   `admin`, and why it has to be `localhost`. If port 8081 is taken on the own machine, another left-hand port works.
5. *Set up the realm*, labels of Keycloak 26.8:
   - **Manage realms** > **Create realm**: **Realm name** `dockerupdateguard`, **Create**.
   - **Clients** > **Create client**: **Client ID** `dockerupdateguard`, **Next**; **Client authentication** on, only
     **Standard flow** checked, **Next**; **Valid redirect URIs** `http://192.168.10.20:8080/signin-oidc`, **Valid post
     logout redirect URIs** `http://192.168.10.20:8080/signout-callback-oidc`, **Save**. Exact addresses, no wildcard.
   - **Realm roles** > **Create role**: **Role name** `container-operator`, **Save**.
   - **Clients** > `dockerupdateguard` > **Client scopes** > `dockerupdateguard-dedicated` > **Configure a new mapper** >
     **User Realm Role**: **Name** and **Token Claim Name** `roles`, **Multivalued** and **Add to ID token** on, **Save**.
   - **Users**, two users: **Username**, **Email**, **First name**, **Last name**, **Create**; **Credentials** > **Set
     password**, **Temporary** off. For one of them **Role mapping** > **Assign role** > **Realm roles** >
     `container-operator` > **Assign**.
6. *Start DockerUpdateGuard*: **Clients** > `dockerupdateguard` > **Credentials** > **Client Secret** into
   `OIDC_CLIENT_SECRET`, then `docker compose up -d`.
7. *Check*: from inside the container `docker compose exec dockerupdateguard sh -c 'wget -qO-
   "$DockerUpdateGuard__Authentication__Authority/.well-known/openid-configuration"'`, whose `issuer` must equal
   `OIDC_AUTHORITY`; then the UI in a private window must lead to the Keycloak login. If the UI opens at once, the image is
   too old. Then both users, with the texts of S2 and S3.
8. *Container actions*: the `DockerUpdateGuard__DockerInstances__0__Portainer__*` lines for an existing Portainer, linked to
   the README keys; its transport warning stays there.
9. *If something does not work*, a list: no way to the discovery address (host firewall), `HTTPS required` (the request came from an address that is not private, which **Realm
   settings** > **General** > **Require SSL** refuses over plain HTTP; use a private address or HTTPS, and do not switch
   the setting off), everyone without the role (the mapper; Keycloak's own claim is nested; a
   new role counts at the next sign-in), the application restarting (client secret missing).
10. *Before you rely on it*: plain HTTP exposes secret, tokens and passwords; the session cookie goes to every port of
    the host name, Keycloak and Portainer included; every account of the realm may use the UI; `down` keeps the data,
    `down -v` deletes it; replace the bootstrap administrator.
11. *Other providers and networks*: link to the requirements in `sign-in.md`; private CA in `/app/certs` with an `https`
    authority and `AllowInsecureHttp` off; the proxy with forwarded headers and both `AllowedHosts`, and the redirect URIs
    then with the proxy's `https` address.

Early draft PR: no

## Options considered

1. **Admin console over an SSH tunnel as `localhost`** — chosen: needs nothing but the SSH access a LAN host has.
2. **Console under the LAN address** — does not start (fact 2).
3. **HTTPS for Keycloak with a certificate of its own** — solves it, but brings certificates into the simplest case, which
   the Product Manager set as plain HTTP.
4. **Set up the realm with `kcadm.sh` or an import file** — no browser needed, but the Product Manager chose the admin
   pages with exact labels.
5. **A fixed `KC_HOSTNAME`** — one issuer whatever the request, but the console under `localhost` would then be sent to the
   LAN address and need a second setting.
6. **Ignore every Keycloak update** — security patches would wait; lost in the spec challenge (M2).
7. **The image from `quay.io`** — the same image; every other image comes from Docker Hub, the one registry the
   prerequisites name.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| docs | `docs/docker-compose.keycloak.yml` | new |
| docs | `docs/.env.example` | three commented variables |
| CI | `.github/dependabot.yml` | ignore rule |
| docs | the files of *Documentation updates* | text |

## Signatures (for the Dev's skeleton)

None: no API changes.

## Test files

None; no existing test reads these files.

## Areas

- `docs/areas/sign-in.md` (+130 words): *Provider and sign-in flow* gets the complete list of AC5 and a link to the steps.
- `docs/areas/hosting.md` (+15 words): the first point of *Security posture* is reworded in place: the sign-in is the
  recommended protection, linked to the steps; the perimeter is for deployments without it. The file is 22 words below its
  limit, so nothing else is added there.

## Documentation updates

All by the Dev:

- `INSTALL.md`: the new section; the sentence at the tiers; *Security notes* recommends the sign-in and links the steps.
- `DOCKER.md`: the `DockerUpdateGuard:Authentication` row links the steps too; *Required configuration* recommends the
  sign-in next to `AllowedHosts`; *Networking* adds the optional OpenID Connect provider.
- `README.md`: *Docker image* names the example; *`DockerUpdateGuard:Authentication`* links the steps; the sentence "so run
  the application behind a trusted perimeter" in the Portainer section recommends the sign-in, else the perimeter; the last
  note's list of outbound addresses adds the provider.
- `docs/ARCHITECTURE.md`: §11, first point: the sign-in is the recommended protection; *Deployment tiers*: the Keycloak
  example beside the three tiers.
- `docs/CONTRIBUTING.md`: new `### Updating the Keycloak example` after the Trivy section: patch versions come from
  Dependabot; Keycloak fixes vulnerabilities only in its current minor version and Dependabot does not report a new one, so
  look for one before every release; for a minor or major one, go through the steps with the new image, correct labels and the named version, and
  change the compose file and `INSTALL.md` together.
- `docs/areas/sign-in.md`, `docs/areas/hosting.md`: see *Areas*.


## Architecture check

The guarantee "no authentication unless sign-in is enabled" stays: every other compose file and every default is
unchanged, only the recommendation is new.

## Security considerations

- [x] Limits on parsed input: no limits, nothing is parsed.
- [x] Exceptions that reach a user-visible message: none.
- No default password: compose refuses to start without `KEYCLOAK_ADMIN_PASSWORD`. The client secret is never a filled
  placeholder, and no secret is committed.
- Port 8081 publishes Keycloak, its admin login included, on the LAN over plain HTTP. The browser needs the login there,
  and the section and the file's header say that this is not for production.
- The redirect URIs are exact, without a wildcard, and direct access grants are off.

## Decision records

None: no record's decision changes. The Dependabot rule and its reason are in `docs/CONTRIBUTING.md` and the file's comment.

## Out of scope / follow-ups

As in the spec.

## Security notes

Security plan review, feature 753-keycloak-docs, round 1. Reviewed at SHA 3b4e9b3052583f112f165af9f8856c58ef5e5b90 (working tree clean).

**Result:** no blocking finding. There are five non-blocking findings, each an exact edit of `plan.md`.

### Tier
`standard` holds. The change adds no code, default or setting. It applies the existing sign-in in a new opt-in example file, and the Dependabot rule grants no permission or trust. The example does publish a new port, 8081, but only for operators who choose the file. The plan names that under *Security considerations*. The Reviewer is therefore the diff's security review.

### Checked and in order
- **Secrets:** the client secret can be unset while Keycloak starts, and the other two variables stop compose. I ran `docker compose -f c.yml --env-file e config` (Compose v5.8.1) on a scratch file with the plan's three interpolations:
  - Client secret unset: `S: ""`, exit 0.
  - `KEYCLOAK_ADMIN_PASSWORD=` empty: `required variable KEYCLOAK_ADMIN_PASSWORD is missing a value`, exit 1.
  - `OIDC_AUTHORITY` missing: `required variable OIDC_AUTHORITY is missing a value`, exit 1.
- **No unprotected start:** an empty `ClientSecret` with `Enabled: "true"` stops the application (`docs/areas/sign-in.md`, *Settings*). An image without the sign-in does stay open. The plan names this, and step 7 checks it before Portainer is added in step 8.
- **Provider requirements (AC5):** they match `SignInServiceCollectionExtensions.cs` (code flow, PKCE, `response_mode=query`) and `ContainerActionRole.cs` (string claims of the ID token only).
- **P1:** read against its commands and output in `measurements.md`, not repeated. It supports rows 6, 9 and 17 and the issuer part of row 3. The console under `localhost` was not driven and stays with the dry run. These rows still say `unverified` in `plan.md`; that is bookkeeping for the Lead.
- **Plain HTTP and cookies:** unencrypted secret, tokens and passwords, and the session cookie reaching Keycloak and Portainer on the same host name, are covered by step 10 and N4. The admin login goes through the SSH tunnel.
- **Client settings:** redirect URIs are exact, and direct access grants are off.

### Findings

**1. [NON-BLOCKING, verbatim] The `HTTPS required` hint points at the setting to weaken, without a limit.**
- **Evidence:** *Approach*, step 9, gives only the path to **Require SSL** as the answer to `HTTPS required`. P1 (a) shows that this refusal is the control working: a non-private client address got `HTTP 403 ... "HTTPS required"`. An operator who follows the hint sets it to none, and the realm then takes passwords over plain HTTP from any address.
- As it stands: ``list: no way to the discovery address (host firewall), `HTTPS required` (**Realm settings** > **General** > **Require SSL**), everyone without the role``
- As it should read: ``list: no way to the discovery address (host firewall), `HTTPS required` (the request came from an address that is not private, which **Realm settings** > **General** > **Require SSL** refuses over plain HTTP; use a private address or HTTPS, and do not switch the setting off), everyone without the role``
- (The passage wraps in `plan.md`; "list" is the end of "a list".)
- Recommendation: fix now

**2. [NON-BLOCKING, verbatim] The steps leave out `AllowedHosts`.**
- **Evidence:** *Approach*, step 2, lists every `.env` value to set, but not `AllowedHosts`. `docs/areas/hosting.md`, *Security posture*, recommends it "for every deployment" against DNS rebinding, and `INSTALL.md` step 3 does the same. The new section replaces that step for its reader, so the example runs with every host name accepted.
- As it stands: ``   `KEYCLOAK_ADMIN_PASSWORD`, `OIDC_AUTHORITY=http://192.168.10.20:8081/realms/dockerupdateguard`. One address for browser``
- As it should read: ``   `KEYCLOAK_ADMIN_PASSWORD`, `AllowedHosts=192.168.10.20` (every name and address the UI is opened with),
   `OIDC_AUTHORITY=http://192.168.10.20:8081/realms/dockerupdateguard`. One address for browser``
- Recommendation: fix now

**3. [NON-BLOCKING, verbatim] The administrator password may get a filled placeholder.**
- **Evidence:** the `.env.example` passage rules out a value only for the client secret, so the Dev may write `# KEYCLOAK_ADMIN_PASSWORD=change-me`, in the style of the existing `POSTGRES_PASSWORD=change-me`. Uncommented as it stands, that value passes the `:?` guard (my run: `PW: change-me`, exit 0). The Keycloak admin login on LAN port 8081 would then have a publicly known password. This contradicts N2 and the plan's own "No default password".
- As it stands: ``all three variables commented out, the
client secret without a value and with the note to fill it only with the real one.``
- As it should read: ``all three variables commented out, the
administrator password and the client secret without a value, the latter with the note to fill it only with the real one.``
- Recommendation: fix now

**4. [NON-BLOCKING, verbatim] Patch versions do not keep the Keycloak image patched.**
- **Evidence:** spec M2 and option 6 rest on security patches still arriving through Dependabot. Keycloak's `SECURITY.md` says a vulnerability "may be fixed in the current `major.minor` release of Keycloak, or for lower severity vulnerabilities or hardening in the following `major.minor` release". The Docker Hub tags agree: the last 26.7 is 26.7.5 (2026-09-30), 26.8.0 followed on 2026-10-10, and no 26.7.x came after it. Once 26.9 exists, Dependabot goes silent and the pinned image gets no more fixes. Nothing in the planned `CONTRIBUTING.md` text says so.
- As it stands (*Documentation updates*, `docs/CONTRIBUTING.md`): ``patch versions come from
  Dependabot; for a minor or major one, go through the steps``
- As it should read: ``patch versions come from
  Dependabot; Keycloak fixes vulnerabilities only in its current minor version and Dependabot does not report a new one, so
  look for one before every release; for a minor or major one, go through the steps``
- Recommendation: fix now

**5. [NON-BLOCKING, verbatim] Three touched security areas are not listed.**
- **Evidence:** `.squad/project.md` names the sign-in `Authority` under *Configured URLs and their user info*, and the example sets it from `OIDC_AUTHORITY`. The example also sets `ContainerActionRole` (*Container actions*), and step 11 tells operators how to configure forwarded headers (*Forwarded headers trust*). At tier `standard` the Reviewer checks the diff against this list.
- As it stands: ``Security areas touched: Secrets in configuration, Host names the UI answers, Sign-in and sessions, Insecure Portainer
HTTP, Docker Engine access,``
- As it should read: ``Security areas touched: Secrets in configuration, Configured URLs and their user info, Host names the UI answers, Sign-in
and sessions, Forwarded headers trust, Insecure Portainer HTTP, Docker Engine access, Container actions,``
- Recommendation: fix now

### Not run
- The sign-in flow in a browser, the admin console under `localhost`, the container's route to the host address, and `wget` in the image. This session has no Docker daemon (`docker info`: `failed to connect to the docker API`). Plan rows 14, 15, 16 and 18 assign the rest to the Product Manager's dry run, which also exercises the console. No security approval here depends on them.

Relevant files:
- /home/user/DockerUpdateGuard/specs/feature-753-keycloak-docs/plan.md
- /home/user/DockerUpdateGuard/specs/feature-753-keycloak-docs/spec.md
- /home/user/DockerUpdateGuard/specs/feature-753-keycloak-docs/measurements.md
- /home/user/DockerUpdateGuard/docs/areas/hosting.md
- /home/user/DockerUpdateGuard/docs/areas/sign-in.md
- /home/user/DockerUpdateGuard/docs/.env.example
