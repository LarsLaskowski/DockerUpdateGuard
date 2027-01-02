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
digest checked) or from P1, the orchestrator's run of that image ([measurements.md](measurements.md)).

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The newest stable Keycloak on Docker Hub is 26.8.4 | tags listing of `keycloak/keycloak`, 2027-01-02 | confirmed |
| 2 | The admin console cannot start over plain HTTP under a LAN address | admin UI initializes `keycloak-js` 26.2.2 with `login-required` and `pkceMethod: "S256"`; `createUUID` and the SHA-256 digest throw `Web Crypto API is not available.` outside a secure context | confirmed |
| 3 | With `start-dev` and no `KC_HOSTNAME` Keycloak builds its addresses from each request, so console and application may use different ones | P1 (a) | confirmed |
| 4 | The admin labels of the section exist as texts | `messages_en.properties` and the sources in the source maps of `keycloak-admin-ui-26.8.4.jar` | confirmed |
| 5 | The mapper type is called `User Realm Role`, and *Multivalued* is on by default | `UserRealmRoleMappingMapper.class` | confirmed |
| 6 | With it, the ID token carries `roles` as a top-level list | P1 (c) | confirmed |
| 7 | The copy button fails over an insecure context, and works under `localhost` | `CopyToClipboardButton.tsx` uses `navigator.clipboard` | confirmed |
| 8 | *Require SSL* has `External requests`, which lets private addresses use HTTP; a refusal reads `HTTPS required` | `SslRequired.isLocal` (loopback, site-local, link-local), login messages | confirmed |
| 9 | A named volume on `/opt/keycloak/data` is writable for Keycloak and keeps the realm | P1 (d) | confirmed |
| 10 | Blank `ClientSecret` with sign-in on stops the start, naming the key | `docs/areas/sign-in.md`, *Settings* | confirmed |
| 11 | The client secret goes in the token request's body | `OpenIdProviderStub.cs` line 345 reads it from the form | confirmed |
| 12 | Without Portainer nobody sees *Container actions* | `docs/areas/container-actions.md` (Portainer disabled: nothing is shown) | confirmed |
| 13 | Published 1.4.1 has no sign-in | `git ls-tree v1.4.1` has no `SignIn/`; milestone of the issue: v1.5.0 | confirmed |
| 14 | The application container has `wget` | to verify: dry run, Product Manager, step 7 (the runtime image is Alpine) | unverified |
| 15 | The container reaches the host's own LAN address | to verify: dry run, Product Manager, step 7 | unverified |
| 16 | A first login of a user with e-mail, first and last name and a permanent password asks for nothing more; sign-out returns to `/signed-out` | to verify: dry run, Product Manager, step 7 | unverified |
| 17 | `External requests` is a new realm's default | P1 (b) | confirmed |
| 18 | The labels stand where the section places them | to verify: dry run, Product Manager, step 7 | unverified |
| 19 | The console works under `http://localhost` through the tunnel | to verify: dry run, Product Manager, step 7 | unverified |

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
| AC8 | check: the Tester (compose lines, JSON block), the Reviewer (text) | — |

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
- AC4: check: the Reviewer compares the section with the criterion, *Security notes* and the dry-run result.
- AC5: check: the Reviewer compares the list with `SignInServiceCollectionExtensions.cs` and `ContainerActionRole.cs`.
- AC6: check: the Reviewer follows each link to its rule.
- AC7: check: the Reviewer searches the named files for statements that still give the closed network as the only or
  the normal protection.
- AC8: check: the Tester puts the section's lines into a scratch copy of `docs/docker-compose.minimal.yml` and runs
  `docker compose config`: exit 0 with the secret set, a non-zero exit naming `OIDC_CLIENT_SECRET` without it. The `json`
  block parses, and its keys exist in `src/DockerUpdateGuard/appsettings.json`. The Reviewer compares the section with *Existing realm* and follows its links. A run of the Product Manager against the
  existing realm is further evidence here, but does not replace the *Dry run* below, which covers the example file.

**Dry run.** Step 7, before the documentation is reviewed. On the LAN host: clone the branch, run `docker build -f
src/DockerUpdateGuard/Dockerfile -t networlddev/dockerupdateguard:latest .`, and copy `docs/docker-compose.keycloak.yml`
and `docs/.env.example` from the clone instead of the section's two downloads, which exist on `main` only after the
merge. The local tag takes the place of the published image; `docker compose pull` would undo it and is run afterwards to
return to it. Then the section from top to bottom, S1 to S4, each label compared, rows 14 to 16, 18 and 19, and `docker
compose down` and `up -d` once (E6). A label or statement that differs goes to the Dev before the review.

**Shell procedure** (spec E1). Manual work separates the blocks, so the section is never one paste. Every block is a
single command or lines joined by `&&`: pasted whole or line by line, it stops at the first failure. No block sets a
shell variable that could be lost. A failed or skipped edit of `.env` stops compose with the name of the missing
variable, or the application with the name of the key; nothing starts unprotected, since `Enabled` is fixed to `true` in
the file. AC3 checks the compose part, the dry run the rest.

## Approach

**`docs/docker-compose.keycloak.yml`** is self-contained like the other three, from the minimal file plus Keycloak.

Built (G1): the file states the services and their settings. Three choices in it are deliberate: no `KC_HOSTNAME` (fact 3),
no dependency of the application on `keycloak` (it starts without its provider), and an empty default for the client
secret only (spec E1).

**`docs/.env.example`** gets a last block "Sign-in with the Keycloak example", all three variables commented out, the
administrator password and the client secret without a value, the latter with the note to fill it only with the real one.

**`.github/dependabot.yml`**, `docker-compose` entry: ignore `keycloak/keycloak` for `version-update:semver-minor` and
`semver-major`, and name the reason in the comment above.

**`INSTALL.md`**, section `## Sign-in with Keycloak (example)` before *Behind a reverse proxy*, linked below the table of
tiers as an example, not a fourth tier. Built (G1): its eleven numbered steps now state the order, labels and values.

**Existing realm** (G2): `INSTALL.md`, new section `## Sign-in with an existing Keycloak realm` between the example and
*Behind a reverse proxy*. One sentence in the example's introduction and one in the existing-installation note of its
step 1 link it. It repeats no admin label of the example, so a new Keycloak version is corrected in one place. Order:

1. Needs: DockerUpdateGuard 1.5.0 or later (an older image ignores the settings and stays open); the realm's address,
   reachable under the same name from browser and container. Nothing of `docs/docker-compose.keycloak.yml` is started.
2. In the existing realm, items 2 to 4 of the example's step 5 (client, role, mapper), linked. Differences: no realm and
   no users are created; the redirect addresses are the UI's own, with its scheme, host and port; labels are those of
   26.8 and can differ; the mapper sits on this client's dedicated scope, so other clients get no claim `roles` from it. The role
   belongs to the whole realm and can appear in Keycloak's own role claim for other clients, so if the realm already has a
   role `container-operator`, another name is used, also in `ContainerActionRole`. Then the role is assigned to those who may
   run container actions (item 6).
3. The client secret as `OIDC_CLIENT_SECRET` in `.env`, and under `environment:` of `dockerupdateguard`, in a `yaml`
   block: `Enabled: "true"`, `Authority: "https://keycloak.example.lan/realms/<realm>"`, `ClientId:
   "dockerupdateguard"`, `ClientSecret: "${OIDC_CLIENT_SECRET:?Set OIDC_CLIENT_SECRET in .env}"`,
   `ContainerActionRole: "container-operator"`.
4. Or, with a mounted `appsettings.json`: a `json` block `"Authentication": { … }` with `Enabled` (`true`), `Authority`,
   `ClientId` and `ContainerActionRole`, to go inside the file's existing `DockerUpdateGuard` object, other keys keep
   their defaults. No `ClientSecret` in the file: it comes as the environment variable
   `DockerUpdateGuard__Authentication__ClientSecret`, by the compose line of item 3 or, for `docker run`, from a file
   through `--env-file`. Environment variables win over the file, so the other lines of item 3 are not set as well.
5. For both, in the text and not in the blocks: `AllowInsecureHttp` only for an `http` address, with the warning of N4.
   Private CA: link to step 11.
6. Apply: the new variable needs the container recreated (`docker compose up -d`, or remove it and run it again with
   its previous options); a later change of the file alone needs `docker compose restart dockerupdateguard` or `docker
   restart`, since these settings are read only at startup.
7. Check: the command of step 7 reads the address from an environment variable, which is missing with a file, so the
   section gives its own, `docker exec <container> wget -qO- <Authority>/.well-known/openid-configuration`; the `issuer`
   must equal `Authority`. With a private CA this command reports a certificate error even when all is well, because only
   the application trusts `/app/certs`: the section says so, says not to switch to `http` for it, and relies on the browser
   check and the application's log instead. Then the browser check of step 7, linked.
8. Every account of the realm may use the UI, only container actions need the role; restricting it is Keycloak's task.
   Links to steps 9 and 10.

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

- `docs/areas/sign-in.md` (+140 words): *Provider and sign-in flow* gets the complete list of AC5 and a link to the steps,
  in G2 also one to the section on an existing realm.
- `docs/areas/hosting.md` (+15 words): the first point of *Security posture* is reworded in place: the sign-in is the
  recommended protection, linked to the steps; the perimeter is for deployments without it. The file is 22 words below its
  limit, so nothing else is added there.

## Documentation updates

All by the Dev:

- `INSTALL.md`: the new section, in G2 also the one on an existing realm with its two links; the sentence at the tiers; *Security notes* recommends the sign-in and links the steps.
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

Security plan review, feature 753-keycloak-docs, delta round. Reviewed at SHA ef3a070c4f8d75c1e96fb45533c27c6c6f2f75b2, `git diff ca5c0cb ef3a070 -- specs/` (working tree clean).

**Result:** no blocking finding. There are two non-blocking findings, both exact edits of `plan.md`. The tier stays `standard`: G2 is documentation only, and the listed security areas cover it. All five findings of my first round are in the built files or the plan (`AllowedHosts`, **Require SSL**, empty placeholders, Keycloak minor versions, area list).

### Checked and in order
- **Client secret:** it is never put in `appsettings.json`; it comes from `.env` or from a file through `--env-file`, so not on a command line. I put item 3's lines into a scratch copy of `docs/docker-compose.minimal.yml` and ran `docker compose -f m.yml --env-file <e1|e2> config`:
  - Without the secret: `required variable OIDC_CLIENT_SECRET is missing a value: Set OIDC_CLIENT_SECRET in .env`, exit 1.
  - With it: the value arrives, exit 0.
- **No silent opening:** with the file's `Enabled: true` and no secret, the start stops (`docs/areas/sign-in.md`, *Settings*). If the file is saved while the container still runs, the sign-in stays as it was at startup, and reads of the now invalid configuration fail until the container is recreated (`docs/areas/hosting.md`, *Configuration reload*). An image that is too old stays open; item 1 names this and the linked browser check catches it.
- **Transport:** neither block contains `AllowInsecureHttp`, so the section defaults to `https`.
- **Who gets in:** item 8 says that every account of the realm may use the UI. That matters more for a realm in use than for the example, and the plan covers it.

### Findings

**1. [NON-BLOCKING, verbatim] The discovery check fails with a private CA although the sign-in works.**
- **Evidence:** `src/DockerUpdateGuard/entrypoint.sh` adds the CAs of `/app/certs` only by `export SSL_CERT_DIR` in its own process, just before `exec dotnet`. A `docker exec` process gets the container's configured environment, not that export, so `wget` in item 7 does not see the CA. An existing realm such as `https://keycloak.example.lan`, the section's own sample, often has such a certificate. The operator then sees a certificate error in a correct setup and may switch to `http` with `AllowInsecureHttp`. The `wget` failure itself was not run; that needs a Docker daemon, which this session does not have.
- As it stands: ``   section gives its own, `docker exec <container> wget -qO- <Authority>/.well-known/openid-configuration`; the `issuer`
   must equal `Authority`. Then the browser check of step 7, linked.``
- As it should read: ``   section gives its own, `docker exec <container> wget -qO- <Authority>/.well-known/openid-configuration`; the `issuer`
   must equal `Authority`. With a private CA this command reports a certificate error even when all is well, because only
   the application trusts `/app/certs`: the section says so, says not to switch to `http` for it, and relies on the browser
   check and the application's log instead. Then the browser check of step 7, linked.``
- Recommendation: fix now

**2. [NON-BLOCKING, verbatim] "Other clients' tokens do not change" is too strong.**
- **Evidence:** item 2 creates a realm role and assigns it to users. The mapper does affect only this client, but Keycloak also puts a user's realm roles into its own nested claim `realm_access.roles`, by default in the access tokens of the realm's other clients. This is the nested claim that spec E3 and `INSTALL.md` step 5 describe. The new role name therefore appears there for the users who get it. In a realm in use, another application with a role of the same name would grant rights by it. The default for other clients is from my knowledge of Keycloak; I did not measure it.
- As it stands: ``the mapper sits on this client's dedicated scope, so other clients' tokens do not change. Then
   the role is assigned to those who may run container actions (item 6).``
- As it should read: ``the mapper sits on this client's dedicated scope, so other clients get no claim `roles` from it. The role
   belongs to the whole realm and can appear in Keycloak's own role claim for other clients, so if the realm already has a
   role `container-operator`, another name is used, also in `ContainerActionRole`. Then the role is assigned to those who may
   run container actions (item 6).``
- Recommendation: fix now

### Not run
- The sign-in against an existing realm, and item 7's `wget` against a private CA. Both need a Docker daemon and a Keycloak. The Product Manager's run against the existing realm would show both, if that realm uses a private CA.

Relevant files:
- /home/user/DockerUpdateGuard/specs/feature-753-keycloak-docs/plan.md
- /home/user/DockerUpdateGuard/specs/feature-753-keycloak-docs/spec.md
- /home/user/DockerUpdateGuard/INSTALL.md
- /home/user/DockerUpdateGuard/src/DockerUpdateGuard/entrypoint.sh
- /home/user/DockerUpdateGuard/docs/areas/hosting.md
