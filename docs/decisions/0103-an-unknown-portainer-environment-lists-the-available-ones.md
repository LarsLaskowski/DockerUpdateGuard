# 0103: An unknown configured Portainer environment lists the available ones

- **Status:** Proposed
- **Date:** 2026-12-22
- **Area:** Container actions
- **Source:** Issue #706
- **Supersedes:** 0010 (amends it: a configured `EndpointId` no longer always skips the environment list; the list is
  requested when Portainer does not know that environment)

## Context

[0010](0010-portainer-environment-is-used-only-when-unambiguous.md) lists the environments to choose from only when
`EndpointId` is empty, and its consequences say that a configured `EndpointId` skips the list request. A wrong
`EndpointId` is the more common mistake, and its message left the operator to find the right ID outside the
application.

## Options considered

1. **Request the list only after the configured environment proved unknown, under the bound of the environment check,
   and append it to the message** — a working configuration sends no extra request, and the environment check and the
   list together never take longer than the one bound a single request has. Chosen.
2. **Give the list request a bound of its own, as every other Portainer request has** — simpler to describe, but a slow
   Portainer would make the operator wait up to twice as long for a message that is complete without the list.
3. **Request the list first and look the configured ID up in it** — one request instead of two, but it changes the
   requests of every successful check and action, and a list Portainer cuts short would make a valid ID look unknown.
4. **Report a failed list request in the message** — a second error beside the actual one, the wrong ID, distracts from
   it; the failure is logged instead.
5. **Use a single listed environment in place of the unknown one** — contradicts 0010: the action could run on a host
   the operator did not choose.

## Decision

When Portainer does not know the configured `EndpointId`, the client requests the environment list once, under the bound
of the environment check, and appends the available environments to the message; it never uses one of them. If the list
cannot be used, the message stays as it is without the list. The rules are in
[Container actions](../areas/container-actions.md#capability-check).

## Consequences

- The rule of 0010 stays: no environment is chosen without the operator.
- The environment check and the list are the one pair of Portainer requests that share a bound; a check that needs
  almost all of it leaves no time for the list.
- Environment names reach the message, and with it the recorded action run, in this case too.
- An environment resolved from the list that then proves unknown gets no second list.
