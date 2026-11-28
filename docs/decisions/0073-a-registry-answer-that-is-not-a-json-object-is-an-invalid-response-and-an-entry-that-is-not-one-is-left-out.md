# 0073: A registry answer that is not a JSON object is an invalid response, and an entry that is not one is left out

- **Status:** Accepted
- **Date:** 2026-11-28
- **Area:** Registries
- **Source:** Issue #581
- **Supersedes:** 0029 in part — it amends the consequence that a JSON value of an unexpected kind as the root of a body or as a list item reads `unexpected error`, for the registry answers, the manifest's `config`, the image index entries and their `platform`, and the Docker Hub listing items named here; the rest of 0029 stands

## Context

Every answer the Docker Hub and OCI registry clients read is a JSON object: a tag listing page, a manifest or image
index, an image configuration blob, a token answer, a Docker Hub tag, repository or user record. The clients looked up
properties on the root of each answer, on a manifest's `config`, on each entry of an image index and its `platform`
([0062](0062-both-registry-clients-choose-a-platform-manifest-by-one-shared-rule.md)), and on each item of a Docker
Hub tag or repository listing page without checking that the value is an object. For any other kind (an array, a
string, a number, `true`/`false`, `null`) the JSON reader throws, and under
[0029](0029-registry-calls-answer-every-error-but-the-callers-cancellation-as-failed.md) the wrapper of each client
answers the whole call *failed* with `unexpected error`, a reason that does not say the registry sent a malformed
answer. One unreadable listing item discards every readable item of the listing. Only a broken or hostile registry
sends such values. The image configuration's own `config` and Docker Hub's platform images were already checked; the
string lists were settled by [0072](0072-a-registry-string-list-item-that-is-not-a-json-string-is-left-out.md), and
the Docker Engine's list items by [0069](0069-a-docker-engine-list-item-that-is-not-a-json-object-is-left-out.md).
The planning of #578 found the defect.

## Options considered

1. **By position (chosen): a root that is not an object is refused where the body is parsed, as malformed JSON is,
   so the call answers `invalid response`; a `config` or `platform` that is not an object is a mistyped field and
   reads as absent; an index entry or listing item that is not an object is left out** — each position follows a rule
   the clients already apply to its kind of value: malformed JSON, the documented "mistyped fields are unknown values",
   and the left-out items of 0069 and 0072. The root check sits in one place, so no call site can miss it.
2. **Check the root at each of the fourteen call sites and answer a failed result there** — the same outcome written
   fourteen times with fourteen messages and no shared warning, which one later read site would miss again.
3. **Read a root that is not an object as empty** — the answer 0029 rejected (its option 4): a tag listing page that
   is an array would read as a listing without tags, a success instead of a failure.
4. **Map the reader's `InvalidOperationException` to `invalid response`** — rejected by 0019 and 0029 for the misuse
   the runtime reports with the same type, a disposed client included.
5. **A new fixed reason for an answer of the wrong shape** — `invalid response` already names a malformed answer, and
   every fixed reason is listed where callers and pages rely on it.
6. **A `config` or `platform` that is not an object fails the call as an invalid response** — a second rule for a
   mistyped field, beside the configuration blob's `config`, which already reads as absent.
7. **Fail the listing or the lookup at an item or entry that is not an object, or leave index entries as 0062 left
   them** — one item a real registry never sends discards every readable one (0069, option 2), and one answer would
   follow two rules for the same kind of item.
8. **Refuse a root that is not an object for every remote body, the Docker Engine's included** — the Engine's
   container list and image history are arrays; its non-object bodies are its own area's decision
   ([0074](0074-a-docker-engine-stats-or-image-inspect-answer-that-is-not-a-json-object-is-an-invalid-response.md)).

## Decision

Option 1: every Docker Hub and OCI registry answer is parsed as a JSON object and refused as an invalid response
otherwise; a manifest's `config` and an index entry's `platform` that are not objects read as absent; an image index
entry and a Docker Hub tag or repository listing item that is not an object is left out without a log entry. The rules
are in [Registries](../areas/registries.md) and
[Integration failures](../areas/integration-failures.md#fixed-failure-reasons).

## Consequences

- Such answers read `invalid response` instead of `unexpected error`, with one warning as before; a listing still
  fails as a whole, an OCI tag whose own manifest is affected is listed by name only, and a configuration blob read only
  for a tag's publication time leaves the time unknown.
- A manifest whose `config` is not an object names no configuration blob: the image configuration lookup answers *not
  found*, and an OCI tag keeps no publication time from its configuration.
- An index entry whose `platform` is not an object is chosen like an entry without `platform`, which can now make a
  lookup succeed that failed before.
- A left-out repository item counts as not listed, as one with a blank name does, so account discovery disables the
  observed image it would have named until a later listing names it again.
- The Docker Engine's stats and image inspect answers follow the same rule by
  [0074](0074-a-docker-engine-stats-or-image-inspect-answer-that-is-not-a-json-object-is-an-invalid-response.md).