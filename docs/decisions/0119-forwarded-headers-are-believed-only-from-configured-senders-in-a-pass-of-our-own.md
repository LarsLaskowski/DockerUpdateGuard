# 0119: Forwarded headers are believed only from configured senders, in a pass of our own

- **Status:** Proposed
- **Date:** 2026-12-26
- **Area:** Hosting and configuration
- **Source:** Issue #283
- **Supersedes:** 0065 (amends only its consequence that forwarded headers are not supported; its decision stands)

## Context

Behind a proxy that terminates TLS the application sees plain HTTP from the proxy's address, so HSTS, the redirect to
HTTPS and the client address in traces are wrong. The headers that carry the original values can be sent by anyone who
reaches the port, so believing them is a trust decision. The platform's own switch,
`ASPNETCORE_FORWARDEDHEADERS_ENABLED`, clears the list of known proxies and believes every sender. When it is set, the
platform also adds a pass of its own over the options registered in the container; measured on ASP.NET Core 11.0.1, a
second pass over the same options processes twice the configured number of hops.

The platform's parsers are lenient: `172.18` is read as `172.0.0.18`, `010.0.0.1` as `8.0.0.1` and `172.18.0.5/16` as the
whole network. An unknown IPv6 zone is dropped. Host names are normalized before the wildcard check, so a full-width
`0.0.0.0` accepts every forwarded host.

## Options considered

1. **An options instance of our own, the registered options neutralized** — the switch can add neither a hop nor an
   address; the registered options no longer show the effective settings.
2. **Configure the registered options and add the platform's middleware** — the usual way, but with the switch set two
   passes run.
3. **As 2, skipping our pass when the switch is set** — rests on reading the switch exactly as the platform does.
4. **Document the platform's switch** — no code, but it believes every sender.
5. **Trust the container's own network by default** — no configuration, but the network's gateway can stand for any client
   of the published port.
6. **Accept every address form the platform parses** — familiar, but a typo silently trusts another, even public, address.

## Decision

The application processes forwarded headers only when `DockerUpdateGuard:ForwardedHeaders:Enabled` is set, only from the
configured senders and loopback, in one middleware pass with options of its own, and it switches off the registered
platform options in that case. Entries are accepted only in their complete, unambiguous form. The rules are in
[Hosting and configuration](../areas/hosting.md#reverse-proxy).

## Consequences

- No deployment changes behavior on upgrade, and one that sets only the platform's switch keeps what it had.
- The operator has to know the address the proxy connects from; the platform's debug log names every ignored sender,
  not only the proxy.
- With an HTTPS port set and the proxy missing from the lists, browsers end in an endless redirect.
- An allowed host is checked in the platform's normalized form as well, so the check follows the platform's own call and
  has to be looked at again when that changes.
- The platform's own middleware (host filter, automatic cross-site request check) still runs before the pass and sees
  the proxy's request.
- Host bits in a network are rejected, although many tools print an address that way.
- Code that needs the effective settings reads the application's section, not `IOptions<ForwardedHeadersOptions>`.
- The top-level `AllowedHosts` still checks the `Host` the proxy sends, as in 0065.
