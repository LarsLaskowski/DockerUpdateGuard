# 0074: A Docker Engine stats or image inspect answer that is not a JSON object is an invalid response

- **Status:** Accepted
- **Date:** 2026-11-28
- **Area:** Docker instances
- **Source:** Issue #583
- **Supersedes:** —

## Context

The Docker Engine client reads three answers whose root is a JSON object: a container's stats, an image inspect and
the host info. It parsed them without checking the root's kind, so a stats or inspect body of another kind (an array,
a string, a number, `true`/`false`, `null`) made the reader throw `InvalidOperationException` at the first property
lookup, and the fixed reason ([0009](0009-integration-results-carry-fixed-failure-reasons.md)) was `unexpected error`:
the stats warning of a resource round ([0026](0026-a-failed-stats-request-drops-only-its-container-from-a-resource-round.md)),
the inspect warning of discovery and the failed inspect result. Since
[0073](0073-a-registry-answer-that-is-not-a-json-object-is-an-invalid-response-and-an-entry-that-is-not-one-is-left-out.md)
the registry clients refuse such a root where the body is parsed and answer `invalid response`, which names a malformed
answer; the same malformed Engine answer read differently. Only a broken or hostile Engine, or a proxy in front of it,
sends such a body. The host info already reads a non-object root as no total memory
([0068](0068-an-unreadable-docker-engine-stats-or-host-memory-number-counts-as-missing.md)), and the container list
and the image history are arrays ([0069](0069-a-docker-engine-list-item-that-is-not-a-json-object-is-left-out.md)).
The planning of #581 found the difference.

## Options considered

1. **Parse the stats and the image inspect answer as a JSON object where the body is parsed (chosen)** — the rule of
   0073 for the same kind of answer: the root is refused as malformed JSON is, so the existing handlers answer
   `invalid response` without a new check or message; the outcome (a container left out, a digest left empty, a failed
   inspect) is unchanged.
2. **Keep `unexpected error`** — two reasons for one malformed answer, depending on which kind of server sent it, and a
   reason that reads like an error of the application.
3. **Refuse a non-object host info answer too** — 0068 rejected it (its option 4): the collector takes a failed and a
   zero host memory alike as 0, so only a log entry would change.
4. **Refuse a container list or image history root that is not an array in the same change** — the same kind of
   defect, but a new parse rule for arrays beyond what the issue asks; decided by
   [0075](0075-a-docker-engine-container-list-or-image-history-that-is-not-a-json-array-is-an-invalid-response.md).
5. **Map the reader's `InvalidOperationException` to `invalid response`** — rejected by 0019 and 0029 for the misuse
   the runtime reports with the same type.

## Decision

Option 1: a stats body and an image inspect answer of the Docker Engine are parsed as a JSON object and refused as an
invalid response otherwise; the host info, the container list and the image history keep their rules. The reasons are
in [Docker instances](../areas/docker-instances.md) and
[Integration failures](../areas/integration-failures.md#fixed-failure-reasons).

## Consequences

- Warnings 3111 and 3112 and the failed inspect result read `invalid response` for such a body instead of
  `unexpected error`; which container or image is affected, and how, does not change.
- A container list or image history whose root is not an array reads `invalid response` by
  [0075](0075-a-docker-engine-container-list-or-image-history-that-is-not-a-json-array-is-an-invalid-response.md).