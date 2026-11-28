# 0076: The .NET release index is parsed as a remote JSON object, and an entry that is not one is left out

- **Status:** Accepted
- **Date:** 2026-11-28
- **Area:** Base images
- **Source:** Issue #587
- **Supersedes:** 0019 — amends its consequence that the release feeds keep reporting a body with a string that does not decode as `unexpected error`: the .NET release index now reads `invalid response` for it.

## Context

The .NET release feed's `releases-index.json` is a JSON object whose `releases-index` array holds one object per
channel. `DotNetReleaseMetadataService` parsed it with `ExternalJson` and read its properties without checking the kind
of the root or of an entry, so a root that is not an object, an entry that is not one, or a string that does not decode
made the reader throw `InvalidOperationException`, and the fixed reason
([0009](0009-integration-results-carry-fixed-failure-reasons.md)) was `unexpected error`. The Docker Hub, OCI and Docker
Engine clients answer `invalid response` for such a body
([0073](0073-a-registry-answer-that-is-not-a-json-object-is-an-invalid-response-and-an-entry-that-is-not-one-is-left-out.md),
[0074](0074-a-docker-engine-stats-or-image-inspect-answer-that-is-not-a-json-object-is-an-invalid-response.md),
[0019](0019-remote-json-with-undecodable-strings-is-an-invalid-response.md)) and leave a non-object entry out
([0069](0069-a-docker-engine-list-item-that-is-not-a-json-object-is-left-out.md)). 0019 left the release feeds out
because their text reaches no message. The feed's message reaches no page or scan run either: a failure only suppresses
the runtime finding and is logged as warning 2101. The planning of #585 found the difference.

## Options considered

1. **Parse the index with `RemoteJsonDocument.ParseObjectAsync` and leave out an entry that is not an object (chosen)**
   — the rule of 0073-0075 through the one helper that holds it; a malformed root and an undecodable string read
   `invalid response` as in every other `JsonDocument` client.
2. **Check the root and answer the existing message for a missing `releases-index` array** — true for such a root,
   but that message describes a well-formed index without the field, differs from the other clients' reason, and
   leaves undecodable strings at `unexpected error`.
3. **A root check of its own that throws `JsonException`, without decoding the strings** — keeps tolerating an
   undecodable string in a field the service never reads, but not in one it reads, and copies a check
   `RemoteJsonDocument` holds once ([0075](0075-a-docker-engine-container-list-or-image-history-that-is-not-a-json-array-is-an-invalid-response.md), option 4).
4. **Keep `unexpected error`** — two reasons for one malformed body, and a reason that reads like an error of the
   application (0074, option 2).
5. **Map `InvalidOperationException` to `invalid response`** — rejected by 0019 and
   [0029](0029-registry-calls-answer-every-error-but-the-callers-cancellation-as-failed.md) for the misuse the runtime
   reports with the same type.
6. **Refuse the whole index for an entry that is not an object** — the other entries still carry data (0069, 0073).

## Decision

Option 1: the .NET release index is parsed as a remote JSON object and refused as an invalid response otherwise or
when one of its strings does not decode; an entry of `releases-index` that is not a JSON object is left out. The rules
are in [Base images](../areas/base-images.md#release-feeds-and-runtime-findings) and
[Integration failures](../areas/integration-failures.md#fixed-failure-reasons).

## Consequences

- The feed's failed result reads `invalid response` instead of `unexpected error` for such a body, and warning 2101
  logs the refusal's fixed message; the runtime finding is suppressed as before.
- One undecodable string anywhere in the index, also in a field the service never reads, now fails the whole index,
  where before only one in a field it reads did; Microsoft's feed is conforming JSON, so this is accepted.
- A malformed entry no longer hides the other channels of the index.
