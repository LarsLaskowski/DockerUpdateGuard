# 0072: A registry string list item that is not a JSON string is left out

- **Status:** Accepted
- **Date:** 2026-11-28
- **Area:** Registries
- **Source:** Issue #578
- **Supersedes:** 0029 in part — it amends the consequence that a JSON value of an unexpected type where a client enumerates reads `unexpected error`, for the items of the two registry string lists named here; the rest of 0029 stands

## Context

The registry clients read two lists of strings item by item with `JsonElement.GetString`: the environment variables
of an image configuration (`config.Env`, both clients) and the tag names of an OCI tag listing page (`tags`). It
answers null for a JSON `null` (dropped like a blank item, or as an invalid tag) but throws for a number,
`true`/`false`, an object or an array. Under
[0029](0029-registry-calls-answer-every-error-but-the-callers-cancellation-as-failed.md) the wrapper of each client
then answers the whole call *failed* with `unexpected error`: one unreadable variable discards the readable variables,
the labels, the creation time, operating system and architecture, so base-image resolution stops for that image and
the derived runtime check keeps its earlier findings ([Base images](../areas/base-images.md)); one unreadable tag fails
the whole listing. 0029 accepted that as a consequence and rejected reading tolerantly (its option 4) because about 25
sites would need a kind check, one missed accessor throws again, and a body of another shape would read as an empty
success. The OCI image and distribution specifications define both lists as arrays of strings, so only a broken or
hostile registry sends another kind. [0071](0071-a-docker-engine-string-list-item-that-is-not-a-json-string-is-left-out.md)
left such items out for the Docker Engine and left the registry clients to issue #578.

## Options considered

1. **Leave the item out and read the others, in both lists, through the reader the Docker Engine already uses
   (chosen)** — the rule of 0071, of a `null` item, and of a label value that is not a string. It answers 0029's
   option 4 for these lists: the kind check sits in one shared reader, not at each accessor; and the shape of the body
   is still checked — a root or `config` that is not an object, or a list that is not an array, is handled as before,
   only an item inside a well-formed list is skipped, the way a `null` item already is.
2. **Keep failing the call, as 0029 states** — one item a real registry never sends still discards every readable
   value of the answer, the defect the issue reports, and the Engine follows another rule for the same kind of list.
3. **Only the environment variables, the OCI tags kept failing under 0029** — the issue names `Env` only, but one
   client would read two string lists by two rules, the inconsistency 0071 removed for the Engine.
4. **Read the list as empty when any item is not a string** — no partial list, but it discards readable values for
   no gain, as 0071 rejected.
5. **A kind filter in each client, the Engine's reader kept private** — the same rule written in several places,
   which the quality gate's duplication condition and a later fix in one copy only would punish.

## Decision

An item of the environment variables of a registry image configuration (OCI and Docker Hub client) or of the tag names
of an OCI tag listing page is read only when it is a JSON string; any other item is left out without a log entry and
the other items are still read. The rules are in [Registries](../areas/registries.md).

## Consequences

- An image configuration lookup or an OCI tag listing that failed only because of such an item now succeeds:
  base-image resolution goes on with the labels, the derived runtime check reads the remaining variables, and the
  listing keeps its other tags.
- The reader only filters on the kind: a string item that does not decode (a lone surrogate) still makes the call an
  `invalid response` ([0019](0019-remote-json-with-undecodable-strings-is-an-invalid-response.md)).
- A configuration blob or listing page whose root, or a manifest whose `config`, is not a JSON object, and a Docker
  Hub listing item that is not an object, are decided by
  [0073](0073-a-registry-answer-that-is-not-a-json-object-is-an-invalid-response-and-an-entry-that-is-not-one-is-left-out.md).
- The string lists of the Docker Engine and these registry lists share one reader, so a change of the rule changes all
  of them.