# Spec: Require a role for container actions

Source: Issue #752 (part 2 of 3 of #569)
Status: Draft

## Problem

With sign-in enabled ([Sign-in](../../docs/areas/sign-in.md)), every account the identity provider admits can start,
stop and restart containers through Portainer. An operator cannot let colleagues look at the update state without
handing them that power. The action history names `UI` for every run, so it does not say who acted, although the
application now knows.

## Scenarios

"The role" is the value of `ContainerActionRole` in the claim `RoleClaimType` of the ID token, both keys of
`DockerUpdateGuard:Authentication`. "Record" is a run in the action history.

- S1: Given sign-in is enabled and a user signed in with the role, when they open a runtime container with Portainer
  enabled and confirm an action, then the page behaves as today, the action runs, and its record says `by <user name>`
  with the name the navigation shows.
- S2: Given a signed-in user without the role, when they open that page, then *Container actions* shows, in place of
  buttons and every availability message, the informational note `Your account does not have the role for container
  actions. Once it is granted, sign out and sign in again.` The rest of the section, the history included, stays, and
  opening the page sends Portainer no request.
- S3: Given a user without the role, when an action is requested for them past the page, then the server rejects it with
  `Not authorized: the role for container actions is missing`, Portainer gets no request, and a *failed* record holds
  that message and the user's name.
- S4: Given a user without the role, when they scan (*Check image updates*, *Refresh vulnerabilities*, *Rescan*,
  *Register and scan*) or pin and clear a tag, then it works as with the role.
- S5: Given sign-in is disabled, when anyone runs an action, then it works as today, with the requester `UI` and
  whatever the two new keys hold.
- S6: Given sign-in is enabled and `ContainerActionRole` or `RoleClaimType` is blank, when the application starts, then
  the start fails with `'DockerUpdateGuard:Authentication:<key>' must be configured when authentication is enabled`,
  together with the section's other violations.

## Errors and edge cases

- E1: The claim is a single text or a list; one exactly equal entry is enough. Claim name and role are compared
  case-sensitively and as a whole: `Admin`, `admins`, `admin user` and `admin,user` are not `admin`.
- E2: The claim is missing, empty or not flat (a role nested in an object, such as `realm_access.roles`), or only the
  UserInfo answer carries it: the sign-in succeeds, the user is without the role.
- E3: The role is granted or withdrawn at the provider during a session: it takes effect at the next sign-in; until then
  the session keeps what it had, at most `SessionLifetimeMinutes`.
- E4: A session stored before this feature, or before a restart that changed `RoleClaimType` or `ContainerActionRole`,
  is without the role until the user signs in again.
- E5: Sign-in is enabled and an action is requested without a signed-in user: rejected and recorded as in S3, without a
  requester.
- E6: Without the role, the container is also in an action, outside the latest scan, or its instance or Portainer is
  disabled: S3's rejection comes before those checks. A container the application has no snapshot of is answered as
  today and leaves no record. On the page the section stays hidden where it is hidden today.
- E7: A user name over 100 characters is recorded cut to at most 100, never inside a surrogate pair. Control, format,
  line-separator and paragraph-separator characters are recorded as `?`, as in Portainer environment names, so a name
  can neither make the record fail nor disguise its text.
- E8: A long name without spaces wraps inside its cell of the history; dates stay whole and the table stays inside its
  panel from a 961 px window, as today.

## Non-functional requirements

- N1: Security: the server decides on every request for an action; what the page shows is no protection. Only the
  configured claim of the validated ID token gives the role, never the user name or another claim.
- N2: Configuration: `RoleClaimType` (default `roles`) and `ContainerActionRole` (default empty, required with
  `Enabled`, also when no instance uses Portainer), read once at startup like the rest of the section: a change while
  the application runs has no effect until the restart.
- N3: Privacy: apart from the ID token, which the session already keeps encrypted for the sign-out, the session holds no
  role other than the configured one. Neither roles nor the user name
  appear in this feature's logs and traces; a rejection is logged like today's rejected confirmations, naming the check.
- N4: Compatibility: no database change; existing records keep `UI`. Sign-in is not in a release yet, so the newly
  required key breaks no released configuration.

## Acceptance criteria

- AC1: With sign-in enabled, a user with the role gets the offered buttons; a confirmed action reaches Portainer and its
  record and the history name the user (S1).
- AC2: With sign-in enabled, a user without the role sees the note of S2 and the history but no action button, and
  opening the page sends Portainer no request; where the section is hidden today it stays hidden (S2, E6).
- AC3: A direct service call for a user without the role, or without a signed-in user, returns *failed* with the message
  of S3, sends Portainer no request and writes one *failed* record with that message and the user's name (none without a
  user), whichever other check would also reject it; for a container without a snapshot it answers as today and writes no
  record (S3, E5, E6, N1).
- AC4: With sign-in disabled, page and service offer and run actions as before, the requester is `UI`, and blank new
  keys do not stop the start (S5, N2).
- AC5: With sign-in enabled, a blank `ContainerActionRole` or `RoleClaimType` fails the start with the message of S6;
  without configuration `RoleClaimType` is `roles` (S6, N2).
- AC6: A sign-in gives the role exactly when the configured claim of the ID token has an entry equal to the configured
  role; each form of E1 and E2 and a user name equal to the role is covered, and an ID token with the claim `Roles`
  instead of the configured `roles` gives no role (E1, E2, N1).
- AC7: The role holds for the session as signed in; a session from before the feature or before a change of either key
  is without it until the next sign-in. Changing `Enabled`, `RoleClaimType` or `ContainerActionRole` in the running
  application changes nothing until the restart (E3, E4, N2).
- AC8: Apart from the ID token kept for the sign-out, the stored session holds no role other than the configured one
  (tested on the claims of the stored ticket's user), and no log entry or trace of an action or its
  rejection holds a role or the user name (N3).
- AC9: Without the role, every scan of S4 and pinning and clearing a tag work (S4).
- AC10: A name of more than 100 characters, one with a surrogate pair at the cut and one with the characters of E7 are
  recorded as E7 says, and the action runs; existing records keep their requester (E7, N4).
- AC11: At 961 px and 1200 px windows a 100-character requester without spaces wraps in its cell, the dates stay whole
  and the history does not scroll sideways (E8).

## Out of scope

- Roles for anything but container actions, several alternative roles, and nested claims: the provider maps its roles
  into a flat claim.
- Withdrawing the role from a running session.
- The Keycloak example, provider mapping steps and operator guides (#753).

## Open questions

- Is the role also taken from UserInfo? Answered: no, the issue names the ID token.
- What does "not authorized" read like, and does the page name the missing role? Answered: the texts of S2 and
  S3; they leave the role's name out, because the user's next step is the operator, who knows it.
- Does the page still ask Portainer for its state without the role? Answered: no, nothing would be offered.
- What happens to sessions when the settings change? Answered: E4, so a replaced role grants nothing.
- Is the user name recorded although it can change at the provider? Answered: yes, the issue asks for the name.

## Area documents

- [Container actions](../../docs/areas/container-actions.md): who may act, the role check first in the table of checks,
  the requester and its cut, availability without the role.
- [Sign-in](../../docs/areas/sign-in.md): the two keys and their validation, where the role comes from, when a change
  takes effect; "There are no roles yet" goes.
- [Hosting](../../docs/areas/hosting.md): security posture with sign-in and the role.
- [Web UI](../../docs/areas/web-ui.md) and [Detail pages](../../docs/areas/detail-pages.md): the note in place of the
  buttons; the wrapping requester.

Other places that state today's behavior and change with it:

- `README.md`: two rows in the `DockerUpdateGuard:Authentication` table, and the Portainer paragraph (who may act, the
  requester). `appsettings.json`: both keys in the `Authentication` section.
- `docs/ARCHITECTURE.md`: security posture (sign-in "with no roles"; who may act through Portainer, requester `UI`) and
  the sign-in row of the design decisions table. `.squad/project.md`: the sign-in guarantee names the role.
- Decision records: a new one supersedes the part of 0035 (released) that fixes the requester to `UI`: it is the
  signed-in user's name, or `UI` while sign-in is disabled. The consequence of 0108 (released) that a long requester
  widens the column is superseded too. 0120 (unreleased) is edited in place: every account the provider lets in may use
  the UI; container actions need the configured role.

## Challenge

- Major 1, N3 and AC8 cannot be met, because the kept ID token holds every role: accepted. Both now except the ID token,
  and AC8 is tested on the claims of the stored ticket's user.
- Minor 2, claim lookups of the platform ignore case in the claim name: accepted. AC6 has the case `Roles` for `roles`;
  the plan compares the claim name ordinally.
- Minor 3, a settings change in the running application: accepted. N2 and AC7 say it has no effect until the restart,
  tested with a changed options monitor.
- Minor 4, more documents state today's behavior: accepted, listed under *Area documents*.
- Minor 5, decision records 0035, 0108 and 0120: accepted, listed under *Area documents*; the plan writes them.