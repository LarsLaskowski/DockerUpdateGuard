# Spec: Optional forwarded-headers support behind a reverse proxy

Source: Issue #283
Status: Draft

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

## Errors and edge cases

- E1: The direct sender is not trusted: all three headers are ignored, and the request is handled as with the feature
  off. With an HTTPS port set, a proxy missing from the lists therefore causes an endless redirect in the browser; the
  documentation names this symptom and its fix.
- E2: `X-Forwarded-Host` is ignored when `AllowedHosts` is empty or does not cover the name; the other two headers of
  the same request still apply.
- E3: The headers list more hops than `ForwardLimit`: only that many, counted from the application outwards, are
  processed, and each further hop only when the previous address is trusted. With the default 1, an address a client
  put into `X-Forwarded-For` itself is not used.
- E4: A trusted IPv4 proxy that reaches the container's dual-stack listener as an IPv4-mapped IPv6 address
  (`::ffff:172.18.0.2`) is recognized by its IPv4 entry.
- E5: `Enabled: true` with both lists empty fails startup: `'DockerUpdateGuard:ForwardedHeaders:KnownProxies' or
  'DockerUpdateGuard:ForwardedHeaders:KnownNetworks' must be configured when forwarded headers are enabled`.
- E6: An invalid value fails startup, also with `Enabled: false`. The message names the key with the entry's position,
  never the value:
  - `'DockerUpdateGuard:ForwardedHeaders:KnownProxies:0' must be an IP address`
  - `'DockerUpdateGuard:ForwardedHeaders:KnownNetworks:0' must be a network in CIDR notation`
  - `'DockerUpdateGuard:ForwardedHeaders:ForwardLimit' must be between 1 and 10`
  - `'DockerUpdateGuard:ForwardedHeaders:AllowedHosts:0' must name a host` for a blank entry or one that stands for
    every host (`*`, `0.0.0.0`, `[::]`); a subdomain wildcard such as `*.example.lan` is valid.
- E7: The section changes while the application runs: the running behavior stays until a restart. The changed values
  are validated like every reloaded configuration.
- E8: `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` is set as well: with `Enabled: true`, the headers of an untrusted
  sender are still ignored.

## Non-functional requirements

- N1: New configuration, all optional, in `DockerUpdateGuard:ForwardedHeaders`: `Enabled` (`false`), `KnownProxies`
  (`[]`, IPv4 or IPv6 addresses), `KnownNetworks` (`[]`, CIDR), `ForwardLimit` (`1`, range 1–10), `AllowedHosts`
  (`[]`, names accepted from `X-Forwarded-Host`).
- N2: Security: nothing is trusted without explicit configuration, and forwarded values are applied before the
  application's error handling, HSTS, HTTPS redirect, not-found page and anti-forgery check use them. No sign-in is
  added.
- N3: The top-level `AllowedHosts` keeps checking the `Host` the proxy sends, never `X-Forwarded-Host`: a `Host` it
  does not list is still answered with 400.
- N4: The headers are processed in every environment. `Development` still has no HSTS and no HTTPS redirect, and the
  container still listens on plain HTTP on port 8080.
- N5: The documentation gives settings of DockerUpdateGuard and header lines for the nginx example already in
  `docs/areas/hosting.md`; it leads through no third-party page.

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
- AC8: No more than `ForwardLimit` hops are processed, and processing stops at the first untrusted address (E3).
- AC9: Validation rejects each case of E5 and E6 with exactly the message given there, reports several violations
  together, and accepts the defaults and a valid configuration (E5, E6, N1).
- AC10: A change of the section in a running application does not change how requests are processed, and an invalid
  change fails validation when the options are next read (E7).
- AC11: The top-level `AllowedHosts` answers 400 to a `Host` it does not list, also when a trusted sender's
  `X-Forwarded-Host` is allowed (N3).
- AC12: Through a TLS-terminating proxy with the feature on, the UI connection to `/_blazor` is established as a
  WebSocket and the controls react (S6).
- AC13: `appsettings.json` contains the section with the defaults of N1. The README configuration reference lists every
  key with its environment variable form and default. `INSTALL.md` has a short note on running behind a reverse proxy:
  enable, set `KnownNetworks` to the proxy's Docker network, set `ASPNETCORE_HTTPS_PORT` (N1, N5).
- AC14: `docs/areas/hosting.md` states the behavior as *Area documents* outlines and its *Known gaps* entry for #283 is
  gone; `docs/ARCHITECTURE.md` (*Configuration model*, *Security posture*) names the section and its trust rule
  (E1, E7, N2, N3).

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
- Are entries validated with `Enabled: false`? Answered: yes, the issue ties only the "at least one entry" rule to
  `Enabled`.

## Area documents

- `docs/areas/hosting.md`:
  - *Validation*: the rules of E5 and E6. *Configuration reload*: the section needs a restart.
  - *HTTP pipeline* and *Reverse proxy*: which headers are processed, from whom, how many hops; effect on HSTS, redirect
    and host; the three header lines in the nginx example.
  - *Security posture*: trust only the proxy. The gateway address of a Docker network can stand for other clients that
    reach the published port, so whoever trusts it must keep that port closed to them. The top-level `AllowedHosts`
    still checks `Host`.
  - *Troubleshooting*: the endless redirect of E1. Side effects to state: HSTS makes browsers use HTTPS for every
    port of that host name, and a set HTTPS port redirects direct access to port 8080 too.
  - *Known gaps*: the entry for #283 is removed.
- `docs/areas/telemetry.md`: `client.address` of incoming-request spans is the forwarded address when the feature is on;
  the other attributes stay those of the proxy's request.
