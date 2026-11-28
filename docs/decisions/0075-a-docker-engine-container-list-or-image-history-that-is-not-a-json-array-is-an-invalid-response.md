# 0075: A Docker Engine container list or image history that is not a JSON array is an invalid response

- **Status:** Proposed
- **Date:** 2026-11-28
- **Area:** Docker instances
- **Source:** Issue #585
- **Supersedes:** —

## Context

Discovery and resource sampling read the Engine's container list, the image history reads the list of history
entries; each answer is a JSON array, and each item that is not a JSON object is left out
([0069](0069-a-docker-engine-list-item-that-is-not-a-json-object-is-left-out.md)). The client enumerated the root
without checking its kind, so a root of another kind (an object, a string, a number, `true`/`false`, `null`) made the
reader throw `InvalidOperationException`, and the fixed reason
([0009](0009-integration-results-carry-fixed-failure-reasons.md)) of the failed discovery, resource collection or
history was `unexpected error`. Since
[0074](0074-a-docker-engine-stats-or-image-inspect-answer-that-is-not-a-json-object-is-an-invalid-response.md) a stats
or image inspect answer that is not a JSON object reads `invalid response`, so two malformed answers of the same Engine
read differently. Only a broken or hostile Engine, or a proxy in front of it, sends such a body. The planning of #583
found the difference.

## Options considered

1. **Parse the container list and the image history as a JSON array where the body is parsed (chosen)** — the rule of
   0074 and [0073](0073-a-registry-answer-that-is-not-a-json-object-is-an-invalid-response-and-an-entry-that-is-not-one-is-left-out.md)
   for the other root kind: the root is refused as malformed JSON is, so the existing handlers answer
   `invalid response` without a new handler; the outcome (a failed call) is unchanged.
2. **Keep `unexpected error`** — two reasons for one malformed Engine answer, depending on its root kind, and a reason
   that reads like an error of the application.
3. **Read a root that is not an array as an empty list, as 0069 does for an item** — discovery would succeed without
   containers, a resource round with no samples and a history without entries, so a malformed answer would read as an
   Engine without containers and derived runtime findings resting on history text could be deactivated; an item is left
   out because the other items still carry data, a root carries none.
4. **Check the root kind at each of the three call sites** — three copies of one check and its message where the
   object check of 0073 sits in one place, so a later call site could miss it.
5. **Map the reader's `InvalidOperationException` to `invalid response`** — rejected by
   [0019](0019-remote-json-with-undecodable-strings-is-an-invalid-response.md) and
   [0029](0029-registry-calls-answer-every-error-but-the-callers-cancellation-as-failed.md) for the misuse the runtime
   reports with the same type.

## Decision

Option 1: the Engine's container list, for discovery and for resource sampling, and its image history are parsed as a
JSON array and refused as an invalid response otherwise; the host info keeps the rule of
[0068](0068-an-unreadable-docker-engine-stats-or-host-memory-number-counts-as-missing.md). The reasons are in
[Docker instances](../areas/docker-instances.md) and
[Integration failures](../areas/integration-failures.md#fixed-failure-reasons).

## Consequences

- A failed discovery, resource collection or history caused by such a body reads `invalid response` instead of
  `unexpected error`, in its result and in a scan run's error message; the calls still fail as before, and warnings
  3104, 3107 and 3109 still name the instance, now with the refusal's fixed message `The remote response is not a JSON
  array` as their error.
- Every Engine answer the client reads as an object or an array now refuses the other kinds; only the host info reads
  any root.