# 0104: A timed-out image configuration lookup names its step and its setting

- **Status:** Proposed
- **Date:** 2026-12-22
- **Area:** Registries
- **Source:** Issue #703
- **Supersedes:** 0029 in part — it amends the message format `<failure message of the call>: <fixed reason>` for a request timeout of the image configuration lookup; the rest of 0029 stands

## Context

An own image's scan failed with `Image configuration lookup failed for '<reference with digest>': timed out after 30
seconds`. The operator could not tell which of the application's timeouts elapsed, which of the lookup's requests ran
into it, or what to change, and took it for the Trivy timeout shown on the same page. The lookup sends a token request,
one or two manifest requests and a configuration blob request, each bounded on its own by
`DockerHub:RequestTimeoutSeconds` ([0039](0039-a-registry-request-and-the-read-of-its-response-body-share-one-deadline.md)).
Messages may carry only fixed text, configuration names and masked URLs beside a fixed reason
([0009](0009-integration-results-carry-fixed-failure-reasons.md)).

## Options considered

1. **Mark a timeout with its step where the step runs, by one exception type that is still a `TimeoutException`, and
   compose the message for this lookup only** — both clients share one mechanism and one text; every other call maps
   the exception to the same reason as before. Chosen.
2. **Pass the current step through the OCI client's methods** — the token request sits below the code tag lookups and
   listings share, so four signatures grow, two of them to the limit of seven parameters, for a value one caller reads.
3. **Name the setting without the step** — the least change, but the token service and the registry are different hosts,
   and the operator still cannot tell which one did not answer.
4. **Extend the fixed reason itself** — changes the message of every integration, whose timeouts have other settings.
5. **For the guidance: store the kind of failure with the scan run** — robust against a changed wording, but needs a
   column and a migration for one line of help.
6. **For the guidance: recognize the message by its fixed start and end, in the type that composes it** — no stored
   state; the dashboard's configuration hint works the same way. Chosen.
7. **Shorten the digest instead of leaving it out** — a parsed reference always has a tag, so the short digest adds
   nothing the page does not show; the log entry names the full reference.

## Decision

A request timeout of the image configuration lookup of either registry client is reported with the reference without
its digest, the fixed reason, the step that did not finish and the name of the setting that bounds it. The image detail
pages recognize that message and add one fixed line of guidance. The texts are stated in
[Registries](../areas/registries.md#limits-and-errors) and [Detail pages](../areas/detail-pages.md#image-detail-pages).

## Consequences

- An operator who searches logs or scan runs for the old text no longer finds new timeouts of this lookup with it.
- A run stored before the change keeps its old message and shows no guidance until the image is scanned again.
- A changed wording of the message also changes what the pages recognize: runs stored with the earlier wording lose the
  guidance.
- The log entry of a timed-out step carries the marking exception with the original one inside.
- Other failures of the lookup, and timeouts of other registry calls, keep their format and the full reference.
