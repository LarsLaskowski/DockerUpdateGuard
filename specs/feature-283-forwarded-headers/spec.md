# Spec: Optional forwarded-headers support behind a reverse proxy

Source: Issue #283
Status: Approved by Product Manager

## Problem

Operators run DockerUpdateGuard behind a reverse proxy that terminates TLS. The application ignores
`X-Forwarded-For`, `X-Forwarded-Proto` and `X-Forwarded-Host`, so it takes every request for plain HTTP from the
proxy: outside `Development` it never sends `Strict-Transport-Security` (HSTS), its redirect to HTTPS cannot tell an
HTTPS request from an HTTP one, and traces name the proxy as the client. The sign-in planned in #751 needs the
original scheme and host too. The platform's switch `ASPNETCORE_FORWARDEDHEADERS_ENABLED` trusts every sender and is
no answer.

## Scenarios

The section is `DockerUpdateGuard:ForwardedHeaders` (N1). A *trusted sender* is a direct sender whose address is in
`KnownProxies` or `KnownNetworks`, or loopback. S2 to S6 have `Enabled: true` and run outside `Development`.

- S1: Given a configuration without the section, or with `Enabled: false`, when the application is upgraded, then every
  request is answered as before, whatever forwarded headers it carries.
- S2: Given a trusted sender, when it forwards a request with `X-Forwarded-Proto: https`, then the page is served
  without a redirect and with `Strict-Transport-Security`.
- S3: Given a trusted sender and an HTTPS port set through `ASPNETCORE_HTTPS_PORT` or `HTTPS_PORT`, when it forwards a
  request with `X-Forwarded-Proto: http`, then the browser is redirected (307) to the same path and query at
  `https://{host}:{port}`, without `:{port}` when the port is 443. Without an HTTPS port the page is served over HTTP.
- S4: Given a trusted sender and `AllowedHosts` with `updates.example.lan`, when a request carries
  `X-Forwarded-Host: updates.example.lan`, then the application uses that name as the request's host, for example in the
  redirect of S3. Without such a header, or with it ignored (E2), the host is the `Host` the proxy sent.
- S5: Given a trusted sender, when it forwards `X-Forwarded-For: 203.0.113.7`, then the application sees that address
  as the client's, and the request's trace span carries it as `client.address`.
- S6: Given a proxy set up as documented, when a user opens the application through it, then the page becomes
  interactive as it does with the feature off.
- S7: Given one of these setups, when the operator follows `INSTALL.md`, then the note says which address to trust, how
  to keep other clients from arriving with it, and where the settings go:

  | Proxy runs | Address to trust | Keeping others out |
  | --- | --- | --- |
  | as a container on the application's Docker network | the proxy's own fixed address in `KnownProxies`, or a network only the two share in `KnownNetworks` | do not publish port 8080 |
  | on the Docker host | the gateway address of the application's Docker network, in `KnownProxies` | publish the port on the host's loopback only (`127.0.0.1:8080:8080`) |
  | on another machine | that machine's address, in `KnownProxies` | let only that machine reach the port (firewall) |

  In every setup the operator can find the address the application really sees in its log (N6), among those of all
  senders whose headers were ignored; the note says which of them to trust.

## Errors and edge cases

- E1: The direct sender is not trusted: all three headers are ignored, and the request is handled as with the feature
  off. With an HTTPS port set, a proxy missing from the lists therefore causes an endless redirect in the browser; the
  documentation names this symptom and its fix.
- E2: `X-Forwarded-Host` is ignored when `AllowedHosts` is empty or does not cover the name; the other two headers of
  the same request still apply.
- E3: The headers list more hops than `ForwardLimit`: only that many, counted from the application outwards, are
  processed, and each further hop only when the previous address is trusted. With the default 1, an address a client
  put into `X-Forwarded-For` itself is not used, even when the client's own address is trusted.
- E4: A trusted IPv4 proxy that reaches the container's dual-stack listener as an IPv4-mapped IPv6 address
  (`::ffff:172.18.0.2`) is recognized by its IPv4 entry.
- E5: `Enabled: true` with both lists empty fails startup: `'DockerUpdateGuard:ForwardedHeaders:KnownProxies' or
  'DockerUpdateGuard:ForwardedHeaders:KnownNetworks' must be configured when forwarded headers are enabled`.
- E6: An invalid value fails startup, also with `Enabled: false`. The message names the key with the entry's position,
  never the value. A trusted address must be complete, so that a typo never trusts another address:
  - `'DockerUpdateGuard:ForwardedHeaders:KnownProxies:0' must be an IP address` unless it is an IPv4 address of four
    decimal parts without leading zeros or an IPv6 address without brackets and port (rejected: `172.18`, `1`,
    `010.0.0.1`, `[::1]:80`, and an address with a zone the system does not know, such as `2001:db8::1%typo`)
  - `'DockerUpdateGuard:ForwardedHeaders:KnownNetworks:0' must be a network in CIDR notation without host bits`
    unless it is such an address, `/` and a prefix length, with no bit set after the prefix (rejected: `172.18.0.0`,
    `172.18/16`, `172.18.0.5/16`)
  - `'DockerUpdateGuard:ForwardedHeaders:ForwardLimit' must be between 1 and 10`
  - `'DockerUpdateGuard:ForwardedHeaders:AllowedHosts:0' must name a host without scheme, port or path` for a blank
    entry, one with a scheme, port or path, or one that stands for every host (`*`, `0.0.0.0`, `[::]`),
    also when it does so only once the platform has normalized it (full-width digits, for example). A host name, an
    IPv4 address, an IPv6 address in brackets and a subdomain wildcard such as `*.example.lan` are valid.
- E7: The section changes while the application runs: the running behavior stays until a restart. The changed values
  are validated like every reloaded configuration.
- E8: `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` is set as well: with `Enabled: true`, the headers of an untrusted
  sender are still ignored and no more than `ForwardLimit` hops are processed in total.

## Non-functional requirements

- N1: New configuration, all optional, in `DockerUpdateGuard:ForwardedHeaders`: `Enabled` (`false`), `KnownProxies`
  (`[]`, IPv4 or IPv6 addresses), `KnownNetworks` (`[]`, CIDR), `ForwardLimit` (`1`, range 1–10), `AllowedHosts`
  (`[]`, names accepted from `X-Forwarded-Host`).
- N2: Security: nothing is trusted without explicit configuration, and forwarded values are applied before the
  application's own error handling, HSTS, HTTPS redirect, not-found page and anti-forgery validation use them. No sign-in is
  added.
- N3: The top-level `AllowedHosts` keeps checking the `Host` the proxy sends, never `X-Forwarded-Host`: a `Host` it
  does not list is still answered with 400.
- N4: The headers are processed in every environment. `Development` still has no HSTS and no HTTPS redirect, and the
  container still listens on plain HTTP on port 8080.
- N5: The documentation gives settings of DockerUpdateGuard and Docker Compose, and header lines for the nginx example
  already in `docs/areas/hosting.md`; it leads through no third-party page. The compose files stay unchanged: `INSTALL.md`
  shows the lines to add under `environment:` of the application's service.
- N6: With the log level of `Microsoft.AspNetCore.HttpOverrides` set to `Debug`, the log names the address of a sender
  whose headers were ignored as not trusted; the documentation says so, and to set the level back afterwards.

## Acceptance criteria

- AC1: With `Enabled: false` or no section, a request with forwarded headers keeps its scheme, host and client address,
  also with `X-Forwarded-Proto: https` from loopback (S1).
- AC2: A trusted sender's request with `X-Forwarded-Proto: https` is not redirected and its response carries
  `Strict-Transport-Security` outside `Development`; in `Development` its scheme is `https` and the header is absent
  (S2, N2, N4).
- AC3: A trusted sender's request with `X-Forwarded-Proto: http` is redirected with 307 to `https://{host}:{port}` plus
  path and query when an HTTPS port is set, without the port for 443, and is not redirected when none is set (S3).
- AC4: `X-Forwarded-Host` replaces the request's host, also in the redirect of AC3, only when `AllowedHosts` covers it;
  otherwise the host stays as sent while the forwarded scheme and client address apply (S4, E2).
- AC5: A trusted sender's `X-Forwarded-For` address becomes the request's client address and the `client.address` of its
  trace span (S5).
- AC6: Headers of a sender outside `KnownProxies` and `KnownNetworks` change neither scheme, host nor client address,
  also when `ASPNETCORE_FORWARDEDHEADERS_ENABLED` is `true` (E1, E8).
- AC7: A sender is trusted through a `KnownProxies` entry, a `KnownNetworks` entry (IPv4 and IPv6 each), an IPv4 entry
  matched by its IPv4-mapped address, or as loopback (E4).
- AC8: No more than `ForwardLimit` hops are processed, also when the next address is trusted, with
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED` unset and `true`; below the limit, processing stops at the first untrusted
  address (E3, E8).
- AC9: Validation rejects each case and example of E5 and E6 with exactly the message given there, reports several
  violations together, and accepts the defaults, a valid configuration and every form E6 calls valid. Through the
  application's own service registration, an invalid `KnownNetworks` entry fails startup with that message, not with a
  parse error (E5, E6, N1).
- AC10: A change of the section in a running application does not change how requests are processed, and an invalid
  change fails validation when the options are next read (E7).
- AC11: The top-level `AllowedHosts` answers 400 to a `Host` it does not list, also when a trusted sender's
  `X-Forwarded-Host` is allowed (N3).
- AC12: Through a TLS-terminating proxy container set up with the lines of `INSTALL.md`, the UI connection to
  `/_blazor` is established as a WebSocket and the controls react (S6).
- AC13: `appsettings.json` contains the section with the defaults of N1. The README configuration reference lists every
  key with its environment variable form and default. `INSTALL.md` has a note on running behind a reverse proxy: the
  three setups of S7 with the address to trust and the measure that keeps others out, the log setting of N6, and the
  compose lines that enable the feature, name the proxy and set `ASPNETCORE_HTTPS_PORT` (S7, N1, N5, N6).
- AC14: `docs/areas/hosting.md` and `docs/areas/telemetry.md` state the behavior as *Area documents* outlines. The
  *Known gaps* entry for #283 is gone, and no sentence of `hosting.md` calls forwarded headers unsupported, leaves
  HSTS and the redirect to the proxy alone or points to that entry; `docs/ARCHITECTURE.md` (*Configuration model*,
  *Security posture*) names the section and its trust rule (E1, E7, N2, N3).

## Out of scope

- Sign-in, roles and the Keycloak example (#751, #752, #753); TLS inside the container.
- `X-Forwarded-Prefix` (serving under a path prefix) and the `Forwarded` header of RFC 7239.
- Documenting `ASPNETCORE_FORWARDEDHEADERS_ENABLED` as a solution, or changing what it does with `Enabled: false`.
- Changing the HSTS duration or the platform's exceptions for `localhost`, `127.0.0.1` and `[::1]`.
- Rejecting very wide networks such as `0.0.0.0/0`: valid CIDR, the operator's explicit choice; the documentation warns.

## Open questions

- Does the client address reach the traces? Answered: yes, `client.address` follows it (measured on ASP.NET Core
  11.0.1). `network.peer.address` stays the proxy, and `url.scheme` and `server.address` stay as the proxy sent them,
  since they are recorded before the headers are processed.
- Does the issue's "logs" name an existing output? Answered: no log message of the application carries a client
  address, so no log line changes.
- May `AllowedHosts` contain `*`? Answered: no (E6). The issue accepts the header only for hosts the list names; `*`
  would accept any name the header carries.
- Which proxy setups count? Answered: the three of S7, an assumption the pull request names for the Product Manager. The
  behavior does not depend on it: any setup works once the address from the log (N6) is trusted.
- Are entries validated with `Enabled: false`? Answered: yes, the issue ties only the "at least one entry" rule to
  `Enabled`.

## Area documents

- `docs/areas/hosting.md`:
  - *Validation*: the rules of E5 and E6. *Configuration reload*: the section needs a restart.
  - *HTTP pipeline* and *Reverse proxy*: which headers are processed, from whom, how many hops; effect on HSTS, redirect
    and host. The nginx example, which reaches the published port, gets the header lines and says which rows of S7 it
    fits.
  - *Security posture*: trust only the proxy, not a shared subnet. The gateway address of a Docker network, which lies
    in its subnet, can stand for other clients that reach the published port, so whoever trusts it must keep that port
    closed to them. The top-level `AllowedHosts`
    still checks `Host`.
  - *Troubleshooting*: the endless redirect of E1. Side effects to state: HSTS makes browsers use HTTPS for every
    port of that host name, and a set HTTPS port redirects direct access to port 8080 too.
  - *Known gaps*: the entry for #283 is removed.
- `docs/areas/telemetry.md`: `client.address` of incoming-request spans is the forwarded address when the feature is on;
  the other attributes stay those of the proxy's request.

## Challenge

- M1 (one proxy setup documented): accepted. S7 lists three setups with the address to trust and how to keep others out,
  N6 gives the way to find the address, and AC13 requires both. The proxy's own address or a dedicated network replaces
  the issue's "proxy's Docker network". N5 says where the settings go; the compose files do not change, because list
  entries passed through from `.env` would need a fixed count and a blank one fails startup. The setups are recorded as
  an assumption, not escalated, since the behavior is the same in each.
- m1 (hop limit doubled by the platform switch): accepted. E3, E8 and AC8 hold the limit with the switch set.
- m2 (`AllowedHosts` entry with a port): accepted. E6 rejects scheme, port and path, with a message that says so.
- m3 (short and odd addresses): accepted. E6 asks for complete addresses, also in a CIDR. Host bits are rejected:
  `172.18.0.5/16` may mean one proxy or 65,536 addresses, and a trust setting should not guess.
- m4 (parse error before validation): accepted. AC9 checks startup through the service registration.
- m5 (documents left out): accepted. AC14 covers `telemetry.md` and every sentence of `hosting.md` that denies the
  feature.
- After the plan reviews, clarified without changing a criterion's words: E6 names normalized wildcards and unknown
  zones, N2 speaks of the application's own steps, N6 and S7 say what the log lists.
