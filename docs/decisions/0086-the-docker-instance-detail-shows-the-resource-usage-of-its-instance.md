# 0086: The Docker Instance detail shows the resource usage of its instance

- **Status:** Accepted
- **Date:** 2026-12-02
- **Area:** Detail pages
- **Source:** Issue #613
- **Supersedes:** —

## Context

The Docker Instance detail loads the instance's current usage and its 24-hour resource history, but since commit
`64f8ffc` it shows neither: that commit moved the instance's usage cells and charts to the Docker Instances list, which
shows them only while exactly one instance is configured. With two or more instances the stored instance history is
shown on no page, although the README promises resource usage over time for Docker instances. The flat refresh (#459)
specified a *Resource usage* panel for the detail page only "when the page shows usage for the instance today", so the
page was left without one.

## Options considered

1. **Show a *Resource usage* panel on the detail page** — the history the page already loads becomes visible for every
   instance, as on the Runtime Container detail. With one instance the list and the detail show the same cells.
2. **Drop the history from the detail page's load** — saves one query of at most 48 rows and the history in the
   page's persisted state, but the single-instance panel of the list still needs it, so the service needs a second
   method or a flag, and with two or more instances the history stays invisible.
3. **Leave it as it is** — keeps a load whose result no page of that route uses and the gap for several instances.

## Decision

The Docker Instance detail shows the instance's current usage and history in a *Resource usage* panel before the
*Containers* panel. Its cells are one shared component, which the Runtime Container detail and the Docker Instances
list use too ([Detail pages](../areas/detail-pages.md#docker-instance-detail)).

## Consequences

- The detail page and the Docker Instances list read the same service method; nothing is loaded that no page shows
  except the detail's scan status, scan time, Portainer flag and container count (follow-up issue).
- The usage cells, their `n/a` values and the empty note change in one place for all three pages.
