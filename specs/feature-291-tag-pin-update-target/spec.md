# Spec: A pinned tag is the update target of a runtime container

Source: Issue #291
Status: Approved by Lead

## Problem

On the runtime container detail page a user can select one tag per container, but nothing uses it: status, findings,
recommendation and dashboard count ignore the choice
([Update detection](../../docs/areas/update-detection.md#manual-tag-selection)). Someone who wants to stay on
`postgres:16.3` until a maintenance window sees *Update available* for `16.4` after every scan. That user also cannot
select `16.3` at all today: only update candidates carry a *Select* button, and the running tag is not one of them.

## Scenarios

The selection becomes a **pin**. It applies while the container runs an image of the repository it was made for. With an
applying pin a runtime scan evaluates the first matching rule (running digest, pin, and the registry's answer for the
pinned tag); neither the major-upgrade policy nor version order nor variant family restricts it.

| Rule | Situation | Status | Recommended | Summary; details |
| --- | --- | --- | --- | --- |
| P1 | The tag exists and the running digest equals its registry digest (the pinned digest when the registry reports none) | *Up to date* | none | `Running the pinned tag '<tag>'` |
| P2 | The tag exists and did not move | *Update available* | pinned tag + digest | `Pinned tag '<tag>' is the update target`; `Pinned by the user on <yyyy-MM-dd>`, for a lower version than the running one also `This is a downgrade from '<running tag>'` |
| P3 | The tag exists, but its registry digest differs from the pinned digest | *Manual review required* | pinned tag + new digest | `Pinned tag '<tag>' now points to a different digest`; old and new digest and the request to confirm by pinning it again |
| P4 | The registry answers *not found* for the tag | *Manual review required* | none | `Pinned tag '<tag>' is no longer available in the registry`; `Clear or change the pin` |
| P5 | The tag lookup fails otherwise | *Failed* | — | the registry's message |

- S1: Given a container running `16.3`, which the registry has not republished, with the update `16.4`, when the user
  clicks `Pin current tag` on its detail page and the next runtime scan runs, then it is *Up to date* (P1), has no
  update finding and no longer counts as an available update.
- S2: Given candidates in several majors, when the user clicks `Pin` on one and the next scan runs, then that tag is
  the recommended target (P2), also where the normal evaluation prefers another tag or defers the major. The finding
  lists the pinned target first, then the candidates of the normal evaluation, each with its own reason, so the user
  can change the pin by pinning another one.
- S3: Given a pin on a lower version than the running one, when a scan runs, then P2 recommends it with the downgrade
  note, and the detail page lists it although it is older than the running image.
- S4: Given the pinned tag was republished, when a scan runs, then P3 asks for a review; pinning the listed candidate
  again stores the new digest, and the next scan applies P1 or P2.
- S5: Given the pinned tag was deleted, when a scan runs, then P4 asks for a review and the pin stays.
- S6: Given a pin, when the user clicks `Clear pin`, then the next scan evaluates the container normally.
- S7: Given a pinned container that is replaced by a new container of the same name on the same Docker instance (the
  usual way to update an image), when the first scan finds the new container and no longer the old one, then the pin
  has moved to the new container, with its date, and is used for its evaluation (exact rule: E11).
- S8: The detail page shows `Pinned target: <reference>, pinned <date and time>.` or `Pinned target: none.`, then
  `Pinning a tag takes effect with the next runtime scan; it does not change or redeploy the container.`, and a chip
  with the state of the pin: `Pin applies` (P1, P2), `Pinned tag moved` (P3), `Pinned tag missing` (P4), `Pin does not
  apply` (E1) or `Pin not checked yet` (the latest scan did not evaluate the container
  with this pin: saved since, failed, or stored by an earlier version).
  The button and chip of a candidate read `Pinned` when it has the pin's tag and digest (its tag, when the pin has no
  digest); the moved tag of P3 therefore reads `Pin`.
- S9: Runtime Containers shows a `Pinned` marker beside the update status of every container whose pin applies.
- S10: Another part of the application (the later Portainer update action) can ask for a container's effective update
  target and gets tag and digest while its pin applies and the latest scan ended in P2, else nothing.

## Errors and edge cases

- E1: The container runs an image of another repository: the pin is kept, the evaluation is the normal one, and the
  page says `Pin for <repository> does not apply to the current image`.
- E2: P5 behaves like a failed tag lookup today: earlier findings stay active and the scan run is *partial*.
- E3: The repository's tag listing fails, finds no repository or is unsupported: the outcome is today's, pin or not.
- E4: The listing succeeds without any tag: the pin rules still apply; the only candidate is the pinned target.
- E5: The tag was deleted while the container still runs the pinned digest: P4, not P1, since the image can no longer
  be pulled by that tag.
- E6: The registry reports the tag without a digest: P3 cannot apply; the target is the pinned digest, or the tag
  alone when none is stored. Without any digest the target shows as the finding's recommendation, not as a candidate.
- E7: The running digest is unknown: P1 cannot match, P2 to P5 apply; `Pin current tag` is not offered, since the pin
  would report the running tag as its own update.
- E8: The downgrade note compares two version line tags of one variant family (`16.4`, `16.3`) by line, otherwise the
  versions of both tags, or those they resolve to, by today's ordering rules. Tags these rules do not order (another
  variant, an alias without a version) get no note.
- E9: The normal evaluation also lists the pinned target: it appears once, first; the list keeps its limit of 50.
- E10: In P1, and in P4 without other candidates, no candidate is stored; the empty list then says `No tag candidates
  are currently stored for this container. Clear the pin to see newer tags after the next runtime scan.`
- E11: A pin moves only in the first scan that records the new container, and only from its direct predecessor: the
  container of the instance most recently recorded under that name, if the scan no longer finds it. If that one has no
  pin, nothing moves, whatever older containers of the name still hold; a cleared pin therefore never comes back. A
  replacement under another name (a Swarm task) starts without a pin, and so does one whose first scan falls into the
  moment an update tool keeps old and new container side by side; the user pins again.
- E12: Saving or clearing fails: `Saving the pin failed: <reason>` or `Clearing the pin failed: <reason>`, the page
  stays usable, the stored pin is unchanged.
- E13: The user changes or clears a pin while a scan runs: the scan completes and stores its results, the user's change
  stays as made, and it takes effect with the next scan.

## Non-functional requirements

- N1: A scan reads the pins of a Docker instance with one query, not one per container, and sends at most one
  additional tag lookup per container with an applying pin, for the container's operating system and architecture;
  none when the pinned tag is the running tag, whose lookup is reused.
- N2: Evaluation stays free of I/O (guarantee in `.squad/project.md`).
- N3: Without a pin, evaluation results, findings and candidates are identical to today's.
- N4: No database migration and no configuration change. Selections stored by earlier versions become pins and take
  effect with the first runtime scan after the upgrade.
- N5: No scan changes a pin's tag, digest or date or deletes it; the move of E11 changes only the container it belongs
  to. No pin triggers a container action.

## Acceptance criteria

- AC1: P1 yields *Up to date* with its summary, no finding and no available update version (S1, E7).
- AC2: P2 yields *Update available* with its summary and details, whatever the major-upgrade policy, the version order
  or the variant family (S2, S3, E6).
- AC3: The downgrade note appears exactly when the pinned tag orders below the running one by E8: for a pair of semantic
  tags, of version line tags and of an alias with its resolved version, and not for another variant (S3, E8).
- AC4: P3 yields *Manual review required*, recommends the pinned tag with the new digest and names both digests;
  its candidate reads `Pin`, and pinning it ends the state with the next scan (S4).
- AC5: P4 yields *Manual review required* without a recommendation, also when the running digest is the pinned one, and
  the pin stays (S5, E5, N5).
- AC6: P5 yields *Failed* with the registry's message, keeps the earlier findings active and makes the scan run
  *partial*; a failed, not found or unsupported tag listing has today's outcome (E2, E3).
- AC7: P2 creates a *runtime image update* finding, P3 and P4 a *tag recommendation* finding. Their candidates are the
  pinned target first (the only *recommended* one, with the pinned summary as reason), then those of the normal
  evaluation with its summary, without duplicates, at most 50; a target without a digest is no candidate (S2, E4, E6,
  E9).
- AC8: In P2 and P3 the available update version is the version the pinned tag resolves to, or the pinned tag itself
  when it is a version or resolves to none; the resolved version is computed as today. The assessment message of P1 to P5 starts with `Pinned: ` (S2, S4).
- AC9: Without a pin, after clearing it, and with a pin for another repository, a scan gives today's result. Clearing is
  final: later scans and replacements restore no pin while older containers of the name still hold one (S6, E1, E11,
  N3).
- AC10: A scan of several pinned containers reads the pins once and sends at most one additional tag lookup per
  container, none for a pin on the running tag, with the container's operating system and architecture; the evaluation
  receives plain data only (N1, N2).
- AC11: The detail page shows the pinned target, the note on the next scan and the state chip of S8 for each state, and
  the text of E1 for a pin of another repository (S8, E1).
- AC12: The detail page offers `Pin current tag`, which stores the running tag and digest and is not shown while
  exactly these are pinned or the running digest is unknown; `Pin` or `Pinned` per candidate; `Clear pin` while a pin exists, also one that does not
  apply. An older pinned target is listed, and without candidates the text of E10 appears while a pin applies (S1, S2,
  S3, E7, E10).
- AC13: A failed save or clear shows the message of E12 (E12).
- AC14: Runtime Containers shows the `Pinned` marker for containers whose pin applies and for no others (S9).
- AC15: The query for the effective update target returns the recommended tag and digest in P2 and nothing in P1, P3,
  P4, P5, for a pin of another repository, for one not checked yet, and without a pin (S10). A pin
  stored before the upgrade with a snapshot evaluated without it is such an unchecked pin.
- AC16: The first scan that finds a replacement moves the predecessor's pin to it, unchanged, and evaluates with it.
  Nothing moves when a container with earlier snapshots has its own pin cleared while its gone predecessor still has
  one, when the direct predecessor has no pin but an older container of the name has, when the old container is still
  found, or under another name (S7, E11, N5).
- AC17: The database model has no pending change, and a selection stored before the upgrade is evaluated as a pin (N4).
- AC18: A pin changed or cleared during a scan neither fails the scan nor is overwritten or restored by it (E13).

## Out of scope

- Updating or recreating a container; the Portainer update action is
  [#474](https://github.com/LarsLaskowski/DockerUpdateGuard/issues/474).
- Entering an arbitrary tag by hand: only the running tag and the listed candidates can be pinned.
- A scan started by saving or clearing a pin, a pin marker on the dashboard, and pins for observed images.

## Open questions

- Which tags can the user pin, given that the running tag is no candidate? Answered: the issue's own scenario pins the
  running tag, so the page gets `Pin current tag`; candidates as before.
- Does P1 match a deleted tag whose pinned digest is running? Answered: no, P4 (E5); the issue's "registry digest is
  unknown" is read as "the tag exists without a reported digest".
- What if a pinned digest is stored and the registry reports none? Answered: P2 with the pinned digest (E6); nothing
  shows that the tag moved.
- Does the `Pinned: ` prefix also apply to P5? Answered: yes, in front of the registry's message, so a list shows
  which lookup failed.
- Does a pin follow a container that is replaced by a new one of the same name? The pin is stored per container ID, and
  every image update replaces the container and its ID. Answered: yes, by name (Product Manager): the first scan that
  finds the replacement, with the old container gone, moves the pin to it unchanged, without a migration; a
  replacement under another name starts without a pin (S7, E11, AC16).

## Area documents

- [Update detection](../../docs/areas/update-detection.md): *Manual tag selection* becomes the pin (when it applies, how
  it moves to a replacement container, what never changes it); a new section holds the rules P1 to P5; *Runtime container
  assessment* and *Update findings and tag candidates* get the pinned cases; the *Known gaps* entry goes.
- [Web UI](../../docs/areas/web-ui.md): the actions `Pin current tag`, `Pin` and `Clear pin` and their failure messages.
- [Detail pages](../../docs/areas/detail-pages.md): the *Available tag candidates* panel;
  [List pages](../../docs/areas/list-pages.md): the `Pinned` marker.
- [Container actions](../../docs/areas/container-actions.md): the effective update target a later action reads.

## Challenge

- M1 (a cleared or very old pin becomes active again): accepted. E11 moves a pin only from the direct predecessor and
  only in the first scan that records the new container; AC9 and AC16 hold both sequences. Superseded pins need no
  deletion, so N5 stays.
- m1 (downgrade note for version lines): accepted; E8 and AC3 compare version line tags by line.
- m2 (available version of an unresolvable pin): accepted; AC8 names the pinned tag itself.
- m3 (selections from before the upgrade): accepted; S8 and AC15 count them as not checked yet.
- m4 (which candidate reads `Pinned`): accepted; S8 and AC4. Without a stored digest the tag suffices.
- m5 (`Pin current tag` promises too much): accepted for an unknown running digest (button hidden, E7) and a republished
  tag (S1 excludes it, P3 applies). Rejected for a digest-only reference: the application records it as `latest` with
  its digest and cannot tell the two apart without a migration; the page shows that tag before and after pinning.
- m6 (lookups per tag or per container): accepted; AC10 follows N1, and the running tag's lookup is reused.
- m7 (old and new container found together): the loss is accepted (E11). It is rare and visible, and a later move would
  weaken the rule that a cleared pin stays cleared.
- m8 (pin changed during a scan): accepted; E13 and AC18.
