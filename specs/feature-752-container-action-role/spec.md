# Spec: Require a role for container actions

Source: Issue #752 (part 2 of #569)
Status: Draft

## Problem

With [sign-in](../../docs/areas/sign-in.md) on, every account the identity provider admits can start, stop and restart
containers of a Portainer-enabled Docker instance. An operator cannot let colleagues read the UI without also giving
them that power. The action history does not help either: every run says `UI`, so nobody can tell who stopped a
container.

## Scenarios

"The role" is the value of `ContainerActionRole`; a user has it when the ID token of the sign-in carries it in the
claim named by `RoleClaimType`.

- S1: Given sign-in is on and the user has the role, when they open a container's page and confirm an action, then
  buttons, confirmation and outcome are as today, and the history shows `by <user name>`, the name the navigation shows.
- S2: Given sign-in is on and the user lacks the role, when they open the page of a container that has a *Container
  actions* panel today, then the panel shows the informational note `Your account does not have the role required for
  container actions.` in place of the buttons or any availability message. The rest of the panel, the history included,
  stays.
- S3: Given sign-in is on, when an action is requested from the server for a user without the role, whatever the page
  showed, then it fails with `Not authorized: the role required for container actions is missing`, the history gains a
  *failed* run with that message and the user's name, and Portainer gets no request.
- S4: Given sign-in is off, when anyone runs an action, then everything is as today and the history shows `by UI`.
- S5: Given sign-in is on and the user lacks the role, when they use *Check image updates*, *Refresh vulnerabilities*,
  *Rescan*, *Register and scan*, the tag pin (*Pin current tag*, *Pin*, *Clear pin*) or an image's state actions, then
  each works as today.
- S6: Given sign-in is on, when the application starts without `ContainerActionRole`, then the start stops with
  `'DockerUpdateGuard:Authentication:ContainerActionRole' must be configured when authentication is enabled`, reported
  together with every other violation.

## Errors and edge cases

- E1: The claim may hold one string or a list of strings; the role must equal one entry exactly, case included. A
  single string is not split at spaces or commas. A missing claim, another case, a part of a value or a nested object
  means no role.
- E2: `RoleClaimType` is the literal name of a top-level claim: `https://example.org/roles` works, and
  `realm_access.roles` does not reach into an object.
- E3: A role that only the UserInfo endpoint reports does not count.
- E4: `RoleClaimType` set to a blank value stops the start with the message of S6, naming its key.
- E5: A role granted or withdrawn at the provider takes effect at the user's next sign-in; until then the session keeps
  what it had.
- E6: After `RoleClaimType` or `ContainerActionRole` changed and the application restarted, a session made under the
  former settings never has more than the current settings give; its user may have to sign in again to get the role. A
  session made before this feature has no role until then.
- E7: A request with sign-in on but without a signed-in user is rejected and recorded as in S3, with no requester; it
  never counts as `UI`.
- E8: A missing role is the first check: it wins over a disabled instance, disabled Portainer, an outdated container and
  an action in progress. For a container without any snapshot no run can be recorded; the user gets today's `Container
  is not in the latest runtime scan; run a runtime scan and try again`.
- E9: A user name longer than 100 characters is cut to 100, never inside a surrogate pair. Control, format, line- and
  paragraph-separator characters in it are recorded as `?`, as in Portainer environment names, so no name can make the
  run unsavable or disguise its text.
- E10: A name of 100 characters without a space wraps inside the history's *Requested* cell; the table stays inside its
  panel from 961 px, dates whole.

## Non-functional requirements

- N1: New keys in `DockerUpdateGuard:Authentication`, read once at startup like the section: `RoleClaimType` (default
  `roles`) and `ContainerActionRole` (default empty, required with `Enabled`, also when no instance uses Portainer).
  With sign-in off neither is validated.
- N2: The server decides at the moment of the action; the hidden buttons are only convenience. Whatever cannot be
  established (no user, no claim, an old session) counts as no role.
- N3: Opening the page without the role sends Portainer nothing, the capability check included.
- N4: The user name and the user's roles appear in no log entry, trace or metric. A rejection is logged like the other
  rejected confirmations, with the check's name.
- N5: The history is visible to every signed-in user and is never cleaned up, so user names stay until the Docker
  instance is removed. The name is the provider's display value, not a unique id: whoever can rename themselves there
  can choose it, `UI` included.
- N6: Existing runs keep `UI`; no stored data changes. Sign-in is not in a release yet, so S6 breaks no released
  configuration.

## Acceptance criteria

- AC1: With sign-in on, a user with the role is offered the actions as today, a confirmed one reaches Portainer, and the
  run and the history name the user (S1).
- AC2: With sign-in on, a user without the role sees the note of S2 and no action button, the history stays visible, and
  opening the page sends Portainer no request (S2, N3).
- AC3: With sign-in on, an action requested from the service for a user without the role, or for no signed-in user, is
  rejected before every other check with the message of S3 and recorded as one *failed* run with the requester (none
  without a user), and Portainer gets no request; without a snapshot the answer is that of E8 and no run is recorded
  (S3, E7, E8, N2).
- AC4: With sign-in off, availability, actions and their checks behave as today and the requester is `UI` (S4, N6).
- AC5: With sign-in on, a blank `ContainerActionRole` or `RoleClaimType` fails the start with a message naming the key;
  an unset `RoleClaimType` is `roles`; with sign-in off neither fails it (S6, E4, N1).
- AC6: Without the role, the scans, registration, tag pin and image state actions of S5 work (S5).
- AC7: The role comes only from the ID token's claim of the literal configured name and only by exact, case-sensitive
  equality with one of its values, for each form of E1 to E3 (E1, E2, E3).
- AC8: A session keeps the role it was signed in with, across a restart too; one made under another `RoleClaimType` or
  `ContainerActionRole`, or before this feature, does not have the role unless its sign-in proves it under the current
  settings (E5, E6).
- AC9: The recorded requester is the name the navigation shows, cleaned and cut as E9 says, and the run is saved for
  such a name (E9).
- AC10: In a 961 px window a 100-character requester without spaces wraps inside its cell, and the history does not
  scroll sideways (E10).
- AC11: No log entry or trace of an executed or rejected action contains the user name or a role; the rejection's entry
  names its check (N4).

## Out of scope

- Roles for anything but container actions, several accepted roles, a role per Docker instance.
- Nested claims and roles from UserInfo or an access token; the provider maps the role into a flat ID token claim.
- Recording the immutable subject id beside the name (N5 states the consequence).
- Revoking a role inside a running session (E5; `SessionLifetimeMinutes` bounds it).
- Provider setup and the Keycloak example: #753.

## Open questions

- Is the panel hidden without the role? Answered: no, the issue asks for a note instead of the buttons; the history was
  visible to every user before and stays so (Lead).
- Does the role note give way to messages such as "not in the latest runtime scan"? Answered: no, one message, and the
  role is what this user must solve first; it also spares the Portainer request (Lead).
- Is `ContainerActionRole` required without any Portainer instance? Answered: yes, the issue ties it to `Enabled` only.
- May the guarantee "no authorization" change? Answered: yes, approved by the Product Manager in #569 for sign-in on.

## Area documents

- `docs/areas/container-actions.md`: who may run actions, the role as first check, its note and message, the requester's
  value, cleaning and lifetime.
- `docs/areas/sign-in.md`: the two keys and their validation, where the role comes from, how long a session keeps it;
  the "no roles yet" statement goes.
- `docs/areas/hosting.md` (*Security posture*) and `docs/areas/web-ui.md` (*Container actions section*): the changed
  statements, replaced rather than added to and pointing to the two documents above; both are close to the size limit.
- `docs/areas/detail-pages.md`: the requester wraps inside the action history.

## Challenge notes

Mode `spec`, `/home/user/DockerUpdateGuard/specs/feature-752-container-action-role/spec.md`. The spec holds up: need, scope, scenarios and answered open questions fit the issue, #569 and the code. No major objection.

Claims I checked and confirmed:
- S6/N6: the sign-in commit b6627b5 is not in v1.4.1, so S6 breaks no released configuration.
- E10: cards up to 960 px already break long text (`.section-table .mud-table-body .mud-table-cell` has `overflow-wrap: anywhere`), so limiting E10 to 961 px and up is right.
- E8: `ExecuteCoreAsync` in `src/DockerUpdateGuard/Portainer/ContainerActionService.cs` records no run when there is no snapshot.

**Minor objections (instructions for the Lead)**

1. **`changes AC5`: no criterion covers "read once at startup" (N1), and the obvious build fails open.**
   - Evidence: `ContainerActionService.ExecuteCoreAsync` reads `_optionsMonitor.CurrentValue`. `docs/areas/hosting.md` (*Configuration reload*) says `appsettings.json` is watched, while `:Authentication` is startup-only. The sign-in is registered once, in `ServiceCollectionExtensions.cs:79`.
   - Consequence: if the role check uses the monitor, editing `Enabled` to `false` in the running application drops the check and records `UI`, while users are still signed in. AC1 to AC11 would all pass on that build.
   - Instruction: add to AC5 that a change of `Enabled`, `RoleClaimType` or `ContainerActionRole` in the running application changes neither the role check nor the requester until a restart. Test it with an options monitor whose current value differs from the startup value.
   - Why minor: N1 already states the right behavior; only the criterion is missing.

2. **`changes AC7`: a UserInfo test with the default claim `roles` cannot catch a wrong build.**
   - Evidence: I listed the default claim actions of `OpenIdConnectOptions` 11.0.1. Only `sub`, `name`, `given_name`, `family_name`, `profile` and `email` are copied from UserInfo, plus `preferred_username` from `SignInServiceCollectionExtensions.ConfigureProvider`. A `roles` value from UserInfo never reaches the principal, so a build that reads the merged principal in `ReplaceSessionAsync` passes too.
   - Instruction: say in AC7 that E3 is also tested with a `RoleClaimType` that UserInfo does merge (for example `email` or `profile`), where the ID token lacks the role value and UserInfo supplies it.
   - Why minor: E3 is correct; only the test choice matters.

3. **`changes AC7`: E1 does not cover non-string entries, and nested values arrive as text.**
   - Evidence: I ran both `JsonWebToken` and `JwtSecurityToken` on sample payloads. `{"k":"op"}` becomes one claim with the JSON text as its value (value type `JSON`), `[["op"]]` becomes `["op"]` (`JSON_ARRAY`), `5` becomes `5` (`integer32`), and `true` becomes `true` (`boolean`). Plain equality on `Claim.Value` therefore matches a number, a boolean, or the JSON text of an object.
   - Instruction: state in E1 that only JSON strings count, as the single value or as direct list entries, and that a number, boolean, null, object or nested list never does. Cover a number and a list that mixes strings with an object.
   - Why minor: it takes an unusual role name to matter.

4. **N4 cannot be met as written.**
   - Evidence: N4 says name and roles appear in "no log entry". The platform's OpenID Connect handler contains the log message `User information received: {User}`, which prints the UserInfo answer (found in the 11.0.1 assembly; to my knowledge logged at Trace, level not checked). `docs/areas/sign-in.md` (*Logs and traces*) already limits its own promise to "the shipped log levels".
   - Instruction: word N4 as "in no log entry of the application at any level, and in no platform entry at the shipped log levels", and carry that wording into the area document.
   - Why minor: AC11 is limited to the action's entries and stays valid.

5. **E9: "as in Portainer environment names" misses some format characters.**
   - Evidence: `PortainerClient.FormatEnvironmentName` checks each UTF-16 unit with `char.GetUnicodeCategory`. An invisible format character outside the basic plane (the tag characters from U+E0001) is seen as two surrogates and stays. That contradicts E9's "no name can … disguise its text". `Infrastructure/ResponseBodyExcerpt.cs` classifies by `Rune` instead.
   - Instruction: drop the comparison or say "by whole character, supplementary planes included", and state that cleaning happens before the cut to 100. Add such a character to the AC9 test.
   - Why minor: it is a detail of the cleaning.

6. **N5 omits what happens when sign-in is switched off again.**
   - Evidence: runs are never cleaned up, and with sign-in off the history is open to everyone who reaches the application. Recorded user names then become visible without a sign-in.
   - Instruction: add this sentence to N5 and to the privacy statement in `docs/areas/container-actions.md`.
   - Why minor: it is a consequence to document, not a behavior change.

7. **The document list misses places that become untrue.**
   - `README.md`, which the issue names: the `Authentication` key table (two new keys) and the Portainer paragraph ("with it every account the provider admits can", "requester `UI`, no identity").
   - `docs/ARCHITECTURE.md`: "with no roles" and "with the requester `UI`" in the security section, and "off by default, with no roles" in the table near line 712.
   - Decision 0120 (unreleased, edit in place): the sentence "Every account the provider lets in may do everything until #752 adds a role." Replace with: "Every account the provider lets in may use the whole UI; container actions also need the configured role."
   - Decision 0035 is released (it is in v1.4.1) and decides "with `RequestedBy` `UI`". Do not edit that text; have the new decision record supersede that part.
   - Why minor: these are documentation follow-ups for the plan.
