# Plan: Optional forwarded-headers support behind a reverse proxy

Source: Issue #283 | [spec.md](spec.md)
Tier: security — the change adds the guard that decides whose forwarded scheme, host and client address are believed.
Security areas touched: Forwarded headers trust (new entry), Host names the UI answers (the top-level `AllowedHosts` stays the check of `Host`), Logging and telemetry of external data (`client.address` of request spans)

## Problem / root cause

See [spec.md](spec.md): `Program.cs` processes no forwarded header, so scheme, host and client address are the proxy's.

## Verified facts

"Probe" is a scratch application on ASP.NET Core 11.0.1 whose server is replaced by one that hands requests with a
chosen sender address to the complete pipeline, startup filters included.

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The pipeline outside `Development` is exception handler, HSTS, HTTPS redirect; nothing handles forwarded headers | `src/DockerUpdateGuard/Program.cs`; search of `src/` | confirmed |
| 2 | `UseForwardedHeaders(options)` with loopback, a listed network or an IPv4-mapped sender address gives scheme `https`, HSTS and no redirect; an unlisted sender gets the redirect | probe: senders `127.0.0.1`, `10.0.0.1`, `::ffff:10.0.0.7`, `192.0.2.1` | confirmed |
| 3 | The redirect is 307, keeps path and query, takes the forwarded host and leaves out port 443 | probe with `HTTPS_PORT` 443 and 8443 | confirmed |
| 4 | With the platform switch on, the platform adds a pass of its own over the options registered in the container, so a pass of the application over the same options doubles `ForwardLimit` | probe and the challenge's measurement: limit 1, `9.9.9.9, 10.0.0.5`, both passes run | confirmed |
| 5 | With the registered options set to `ForwardedHeaders.None` in a post-configure step and the application's pass over an instance of its own, the switch changes nothing: one hop, untrusted sender ignored | probe: seen address `10.0.0.5`, untrusted sender redirected | confirmed |
| 6 | The host filter of the top-level `AllowedHosts` runs before the application's middleware and sees the `Host` the proxy sent | probe: 400 for an unlisted `Host` beside an allowed `X-Forwarded-Host` | confirmed |
| 7 | `client.address` of the request span follows the forwarded address | probe, reading the tag when the request's activity stopped | confirmed |
| 8 | The platform normalizes each `AllowedHosts` entry with `new HostString(entry).ToUriComponent()` and then accepts every forwarded host for `*`, `0.0.0.0` or `[::]`, so full-width digits (U+FF10), ideographic stops (U+3002), a soft hyphen (U+00AD) or a full-width asterisk (U+FF0A) reach the same result | Security's review; probe with the real middleware: each such entry let `evil.test` through, and the rule below rejects each | confirmed |
| 9 | `IPAddress.TryParse` accepts `172.18`, `1`, `010.0.0.1`, `0xac.18.0.2`, `[::1]` and `[::1]:80`; `IPNetwork.TryParse` accepts `172.18/16` (as `172.0.0.0/16`), `010.0.0.0/8`, `172.18.0.5/16` and `172.18.0.0/016` | probe | confirmed |
| 10 | `Uri.CheckHostName` answers `Unknown` for a port, scheme, path, blank, `*` or surrounding space, `Dns` for names with `_` and for IDN names, `IPv6` with and without brackets | probe | confirmed |
| 11 | `IOptions<T>.Value` is computed once, so it ignores a reload, and throws `OptionsValidationException` with the validator's messages | the tests of AC9 (service registration) and AC10 (reload) pass in the stamped suite | confirmed |
| 12 | At `Debug`, `Microsoft.AspNetCore.HttpOverrides` logs `Unknown proxy: <address>:<port>` | probe (spec phase) | confirmed |
| 13 | The production files and test file the plan edits carry no diagnostic today | *Analyzer gate* in a scratch worktree with each of them touched: 0 diagnostics | confirmed |
| 14 | A proxy on the Docker host reaches the container with the network's gateway address | *Sandbox run* variant A, step 7: a host-network nginx on the Docker host appeared as the gateway `172.18.0.1` | confirmed |
| 15 | A proxy on another machine reaches the container with its own address | to verify: no second machine here; the documentation tells the operator to confirm it in the log and states it as the expected case only (Dev, step 6) | unverified |
| 16 | An unknown IPv6 zone is dropped: `2001:db8::1%typo` and `fd00::%eth9/8` parse with `ScopeId` 0, `fe80::1%1` with 1 | probe | confirmed |
| 17 | Only the name of `X-Forwarded-Host` is compared with `AllowedHosts`, never its port | probe: `ext.example:8443` accepted for `ext.example` | confirmed |
| 18 | At `Debug` the platform also logs an unparsable address of a trusted sender's header as raw text | Security's review | confirmed |
| 19 | ASP.NET Core 11 runs its automatic cross-site request check before the application's middleware | measured by the Devil's Advocate and Security | confirmed |
| 20 | Published ports bypass `ufw`; `DOCKER-USER` is the chain for the operator's own rules | docs.docker.com, *Packet filtering and firewalls* and its iptables page, read in this session | confirmed |
| 21 | The dotted variable `Logging__LogLevel__Microsoft.AspNetCore.HttpOverrides` survives the image's `/bin/sh` entrypoint | *Sandbox run* variant A, step 7: the Compose variable produced `Unknown proxy: 172.30.83.10` in the image's log | confirmed |

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `ApplicationPipelineExtensionsDisabledLoopbackHttpsProtoKeepsSchemeHostAndClient`, `ApplicationPipelineExtensionsWithoutSectionKeepsSchemeHostAndClient`, `ApplicationPipelineExtensionsDisabledLeavesPlatformSwitchAlone` (switch `true`: the forwarded `https` still becomes the scheme) | `ApplicationPipelineExtensionsTests.cs` |
| AC2 | `ApplicationPipelineExtensionsTrustedProxyHttpsProtoSendsHstsWithoutRedirect`, `ApplicationPipelineExtensionsDevelopmentTrustedProxyHttpsProtoSendsNoHsts` | `ApplicationPipelineExtensionsTests.cs` |
| AC3 | `ApplicationPipelineExtensionsTrustedProxyHttpProtoRedirectsToHttpsPort` (rows 443 and 8443), `ApplicationPipelineExtensionsTrustedProxyHttpProtoWithoutHttpsPortIsServed` | `ApplicationPipelineExtensionsTests.cs` |
| AC4 | `ApplicationPipelineExtensionsAllowedForwardedHostIsUsedInRedirect`, `ApplicationPipelineExtensionsForwardedHostNotListedKeepsHostAndAppliesProtoAndFor` (rows: empty list, other name); `ForwardedHeadersConfigurationWithoutAllowedHostsDoesNotForwardHost`, `ForwardedHeadersConfigurationAllowedHostsForwardHost` | `ApplicationPipelineExtensionsTests.cs`; `ForwardedHeadersConfigurationTests.cs` |
| AC5 | `ApplicationPipelineExtensionsTrustedProxyForwardedForBecomesClientAddressOfRequestAndSpan` | `ApplicationPipelineExtensionsTests.cs` |
| AC6 | `ApplicationPipelineExtensionsUntrustedSenderIgnoresHeaders` (rows: platform switch unset and `true`) | `ApplicationPipelineExtensionsTests.cs` |
| AC7 | `ApplicationPipelineExtensionsTrustedSenderFormsAreRecognized` (rows: IPv4 and IPv6 proxy, IPv4 and IPv6 network, IPv4-mapped sender of a listed proxy and of a listed network, loopback); `ForwardedHeadersConfigurationKnownNetworksMapToKnownIPNetworks`, `ForwardedHeadersConfigurationKnownProxiesMapToKnownProxies` | `ApplicationPipelineExtensionsTests.cs`; `ForwardedHeadersConfigurationTests.cs` |
| AC8 | `ApplicationPipelineExtensionsForwardLimitHoldsWithTrustedNextHop` (rows: switch unset and `true`; client `9.9.9.9` behind trusted `10.0.0.5`, limit 1), `ApplicationPipelineExtensionsHigherForwardLimitStopsAtUntrustedAddress` | `ApplicationPipelineExtensionsTests.cs` |
| AC9 | `DockerUpdateGuardOptionsValidatorForwardedHeadersEnabledWithoutProxiesFails`, `DockerUpdateGuardOptionsValidatorForwardedHeadersInvalidEntryFailsWithKey` (a row per case of E6, enabled and disabled), `DockerUpdateGuardOptionsValidatorForwardedHeadersReportsAllViolations`, `DockerUpdateGuardOptionsValidatorForwardedHeadersValidFormsPass`, `DockerUpdateGuardOptionsValidatorShippedForwardedHeadersDefaultsPass`; `ServiceCollectionExtensionsInvalidKnownNetworkFailsStartupWithValidationMessage`; `ForwardedHeaderEntryParser…` (a row per form of *Accepted forms*) | `DockerUpdateGuardOptionsValidatorForwardedHeadersTests.cs`; `ServiceCollectionExtensionsTests.cs`; `ForwardedHeaderEntryParserTests.cs` |
| AC10 | `ApplicationPipelineExtensionsReloadedSectionKeepsStartupTrust`; `ServiceCollectionExtensionsReloadedInvalidForwardedHeadersFailValidationOnRead` | `ApplicationPipelineExtensionsTests.cs`; `ServiceCollectionExtensionsTests.cs` |
| AC11 | `ApplicationPipelineExtensionsUnlistedHostIsRejectedDespiteAllowedForwardedHost` | `ApplicationPipelineExtensionsTests.cs` |
| AC12 | `manual: the orchestrator, step 7, on the image or publish of the stamped branch head` (*Sandbox run*) | — |
| AC13 | `DockerUpdateGuardOptionsValidatorShippedForwardedHeadersDefaultsPass` pins `appsettings.json`; `check: the Reviewer compares README and INSTALL.md with N1, N6 and S7` | `DockerUpdateGuardOptionsValidatorForwardedHeadersTests.cs` |
| AC14 | `check: the Reviewer reads the area documents and docs/ARCHITECTURE.md against the outline and searches hosting.md for "forwarded" and "Known gaps"` | — |

Each guard has an input only it rejects: the canonical-form check `010.0.0.1`, the bracket check `[::1]`, the host-bit
check `172.18.0.5/16`, the prefix check `172.18.0.0/016`, the address check inside a network `172.18/16`, the wildcard
check `0.0.0.0` and `[::]`, the normalization before it the four entries of fact 8, the zone check
`2001:db8::1%typo` and `fd00::%eth9/8`, the neutralized platform pass the switch row of AC8, the pass's position before the redirect
AC2 with an HTTPS port set. The rows of fact 8 build their character from its code point at run time (`char.ConvertFromUtf32`), and the test asserts it is there.

## Approach

**Options.** `ForwardedHeaderTrustOptions` holds N1's keys; `DockerUpdateGuardOptions.ForwardedHeaders` binds them with
the section. The name differs from the platform's `ForwardedHeadersOptions` on purpose.

**One parser for validator and pipeline.** `ForwardedHeaderEntryParser` decides whether an entry is valid and yields its
value, so nothing the validator accepts is read differently later. *Accepted forms*:

- Address: `IPAddress.TryParse` succeeds, the value contains no `[` or `]`, and an IPv4 result written back
  (`ToString()`) equals the value. This rejects short, octal, hexadecimal and whitespace forms. A value with `%`
  whose parsed `ScopeId` is 0 is rejected, because the platform drops an unknown zone and keeps the address.
- Network: `IPNetwork.TryParse` succeeds, the part before `/` is an address as above and equals `BaseAddress` (no host
  bits), and the part after it equals `PrefixLength` written out.
- Host: the value and its normalization `new HostString(value).ToUriComponent()`, the platform's own, must both pass:
  not blank, not `*`, `0.0.0.0` or `[::]`, and after a leading `*.` is taken off `Uri.CheckHostName` answers `Dns` or
  `IPv4`, or `IPv6` for a value in brackets. An entry whose normalization throws (`ArgumentException`) is invalid.
  Non-ASCII names stay valid, as E6 allows every host name.

**Validation.** `DockerUpdateGuardOptionsValidator` gets one private method for the section, called from `Validate`,
with E5's and E6's texts and `ValidateRange` for the limit. Only E5 depends on `Enabled`.

**Mapping.** `ForwardedHeadersConfiguration.CreateOptions` builds a platform options instance: `XForwardedFor` and
`XForwardedProto`, plus `XForwardedHost` only with a non-empty `AllowedHosts`; `ForwardLimit`; the entries added to
`KnownProxies` and `KnownIPNetworks`, whose loopback defaults stay. The obsolete `KnownNetworks` is not used.

**Pipeline.** `UseDockerUpdateGuardRequestPipeline` takes over the first block of `Program.Main` so that its order is
testable: it reads `IOptions<DockerUpdateGuardOptions>.Value`, adds `UseForwardedHeaders(options)` first when enabled, in
every environment, then the exception handler, HSTS and HTTPS redirect outside `Development`, unchanged. `Program`
calls it first and keeps the rest. Reading `IOptions` gives the values of the start (E7) and raises the validator's
messages instead of a parse error (AC9); nothing is parsed while services are registered. The platform places middleware of its
own before the application's (fact 19), so no text or XML comment claims that the headers apply before every
middleware or every anti-forgery check: they apply before the application's own error handling, HSTS, redirect,
not-found page and anti-forgery validation.

**Platform switch.** `AddDockerUpdateGuardHost` post-configures the registered `ForwardedHeadersOptions` to
`ForwardedHeaders.None` when `Enabled` is `true`, so the pass the platform adds for
`ASPNETCORE_FORWARDEDHEADERS_ENABLED` does nothing. With `Enabled: false` it is left alone (AC1, *Out of scope*).
The registration goes into a private method of its own, so `AddDockerUpdateGuardHost` grows by one line.

**Test harness.** `Helper/InMemoryServer.cs` replaces `IServer`: it takes a request with a chosen sender address through
the complete pipeline (host filter, platform switch, request span) without a socket. `Helper/RequestPipelineHarness.cs`
builds the application with `AddDockerUpdateGuardHost`, removes the background services it registered
(`RemoveAll<IHostedService>()` before `Build`, which adds the web host's own), and calls
`UseDockerUpdateGuardRequestPipeline`. Configuration values, the switch and the HTTPS port included, are passed as
configuration, never as process environment.

**Sandbox run (AC12, dry run).** By the orchestrator in step 7, before the documentation is reviewed; it logs what it ran.
Common steps: TLS with a self-signed certificate, headless `google-chrome`, a click on a control that reacts, the
`/_blazor` request with status 101, `Strict-Transport-Security` on the page, and one round with the proxy's address left
out, which must show the endless redirect and the log line of N6.

- *Variant A, Docker runs:* image of the branch head, PostgreSQL and an nginx container, with the lines of `INSTALL.md`
  exactly as written over `docker-compose.minimal.yml`, and the nginx example of `hosting.md`. It proves setup 1 with
  its compose lines and AC12, and settles fact 21: without `Unknown proxy` in the log, the Dev documents
  `--Logging:LogLevel:Microsoft.AspNetCore.HttpOverrides=Debug` under `command:` instead, and the run repeats it. A second round with the proxy as a host process and the port on `127.0.0.1` settles fact 14.
- *Variant B, dockerd does not start or images cannot be pulled:* the publish of *Image build check*, the local
  PostgreSQL 16, and a TLS proxy process (nginx if it installs, else a small Node.js script). The proxy connects
  to the machine's non-loopback address, so trust comes from `KnownProxies` and not from loopback. It proves the
  WebSocket, HSTS, the trust decision, the variable names and the log line. `dotnet DockerUpdateGuard.dll` is started
  directly, not through a shell that may drop the dotted variable. It cannot prove the compose lines, which the log then
  names as unproven, the addresses Docker shows (fact 14), fact 21 (the `command:` form is documented then) or, with the script, the nginx example.
- After variant B, AC12 ("proxy container") is not fully met: the orchestrator asks the Product Manager whether the
  result suffices, and the documentation words setup 2 like setup 3. In both variants setup 3 and the Product Manager's
  real setup stay untested, which the pull request says.

Early draft PR: no

## Options considered

1. **An options instance of our own for the application's pass, the registered options neutralized** — chosen: the
   platform switch cannot add a hop or an address, whatever order the options are configured in (fact 5).
2. **Configure the registered options and call `UseForwardedHeaders()`** (the issue's note) — with the switch on, two
   passes run and `ForwardLimit` doubles (fact 4).
3. **As 2, but skip the application's pass when the switch is on** — rests on reading the switch exactly as the platform
   does; a difference brings the second pass back, or leaves none.
4. **Document `ASPNETCORE_FORWARDEDHEADERS_ENABLED`** — trusts every sender; ruled out by the issue.
5. **Derive `KnownNetworks` from the container's own network** — needs no configuration, but trusts the gateway and every
   container beside the application.
6. **Pass the keys through the compose files** — a list needs a fixed number of entries, and a blank one fails startup.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| `DockerUpdateGuard` | `Configuration/ForwardedHeaderTrustOptions.cs` | new: the section |
| `DockerUpdateGuard` | `Configuration/DockerUpdateGuardOptions.cs` | new property |
| `DockerUpdateGuard` | `Configuration/ForwardedHeaderEntryParser.cs` | new: strict entry parser |
| `DockerUpdateGuard` | `Configuration/ForwardedHeadersConfiguration.cs` | new: mapping to the platform's options |
| `DockerUpdateGuard` | `Configuration/DockerUpdateGuardOptionsValidator.cs` | validates the section |
| `DockerUpdateGuard` | `ApplicationPipelineExtensions.cs` | new: first part of the pipeline |
| `DockerUpdateGuard` | `ServiceCollectionExtensions.cs` | neutralizes the registered platform options |
| `DockerUpdateGuard` | `Program.cs` | calls the extension |
| `DockerUpdateGuard` | `appsettings.json` | the section with N1's defaults, after `ConnectionStringName` |

`appsettings.json` is a content item: the Dev runs the *Image build check*.

## Signatures (for the Dev's skeleton)

All in `src/DockerUpdateGuard/`. The options class and the property are real in the skeleton; the other bodies throw.
The entry point, the validator, the registration and the shipped settings stay as they are until step 6. Properties are
public with getter and setter.

- `public class ForwardedHeaderTrustOptions`
- `Enabled` — bool, default false
- `KnownProxies` — list of strings (IList), default empty
- `KnownNetworks` — list of strings (IList), default empty
- `ForwardLimit` — int, default 1
- `AllowedHosts` — list of strings (IList), default empty
- `DockerUpdateGuardOptions.ForwardedHeaders` — the options class above, default a new instance
- `public static class ForwardedHeaderEntryParser`
- `public static bool TryParseAddress(string? value, [NotNullWhen(true)] out IPAddress? address)`
- `public static bool TryParseNetwork(string? value, out IPNetwork network)` (the type of the System.Net namespace)
- `public static bool IsSingleHost(string? value)`
- `public static class ForwardedHeadersConfiguration`
- `public static ForwardedHeadersOptions CreateOptions(ForwardedHeaderTrustOptions trust)`
- `public static class ApplicationPipelineExtensions`
- `public static WebApplication UseDockerUpdateGuardRequestPipeline(this WebApplication application)`

## Test files

Under `src/Tests/DockerUpdateGuard.Tests/`: new `ApplicationPipelineExtensionsTests.cs`,
`ForwardedHeadersConfigurationTests.cs`, `ForwardedHeaderEntryParserTests.cs`,
`DockerUpdateGuardOptionsValidatorForwardedHeadersTests.cs`, `Helper/InMemoryServer.cs` and
`Helper/RequestPipelineHarness.cs`; extended `ServiceCollectionExtensionsTests.cs`. The existing validator tests stay
unchanged: the defaults pass.

Existing test code that calls a changed signature: none.

Files of the change no unit test can cover: `Program.cs`, one changed line in `Main`, which needs a database. No
exclusion: the gate passes without that line, and the *Sandbox run* exercises it.

## Areas

- `docs/areas/hosting.md` (+800 words): the spec's outline; no split, it stays below the limit.
- `docs/areas/telemetry.md` (+50 words): `client.address` under *Traces*.

## Documentation updates

By the Dev, once the code is green:

- `docs/areas/hosting.md`: *Validation* (the rules join "Rules owned by this area"), *Configuration reload* (the
  section joins the values read once), *HTTP pipeline*, *Reverse proxy* (the sentence that leaves TLS, HSTS and the
  redirect to the proxy; the bullet of S3 below; S7's setups; that only the name of a forwarded host is checked, its
  port is taken as sent; three `proxy_set_header` lines in the nginx example, which fits setups 2 and 3),
  *Security posture* (the sentence "forwarded headers are not supported"), the *Limits and errors* table, *Troubleshooting*
  (endless redirect), *Known gaps* (the only entry goes, the section says "None"), *Related decisions* (0119).
- `docs/areas/telemetry.md`: the span attribute, and that the other attributes stay those of the proxy's request.
- `docs/ARCHITECTURE.md`: §3 (what `Program.cs` delegates), §4 (the section is fixed until restart), §11 (trust rule,
  record 0119).
- `README.md`: a subsection `DockerUpdateGuard:ForwardedHeaders` in the configuration reference with key, environment
  variable form (`DockerUpdateGuard__ForwardedHeaders__KnownProxies__0`), default and description; a pointer in the
  reverse-proxy bullet of the deployment notes.
- `DOCKER.md`: a row in *Common JSON paths* and an entry in its *Troubleshooting* for the endless redirect, both links.
- `INSTALL.md`: a section *Behind a reverse proxy* after *Beyond the quick start*: S7's table; for setup 1 the YAML that
  removes `ports:`, defines a network `proxy` with its own `ipam` subnet, lists **both** `default` and `proxy` for
  `dockerupdateguard` (on `proxy` alone it loses `Host=postgres`), puts the proxy container on `proxy` only, with the
  fixed `ipv4_address` that `KnownProxies__0` names, and sets `Enabled` and `ASPNETCORE_HTTPS_PORT` under
  `environment:`; below the table the text of S4; the log setting of N6 and setting it back afterwards; that a set HTTPS port redirects direct access to
  8080 too; `docker compose up -d` to apply. It is no shell procedure: a line left out leaves the application
  stricter, never more open, except the published port, which the section names as a warning.

Verbatim, in *Reverse proxy* of `hosting.md`, in the requirements list (S3):

```markdown
- when `DockerUpdateGuard:ForwardedHeaders` is enabled, set `X-Forwarded-For` and `X-Forwarded-Proto` itself on every
  request, and `X-Forwarded-Host` too when its `AllowedHosts` is used, replacing or appending to what the client sent:
  a value the proxy passes through unchanged is believed as if it were the proxy's own.
```

Verbatim, below the setup table of `INSTALL.md` (S4):

```markdown
The log names every sender whose headers were ignored, not only the proxy: trust an address from it only when it is
the proxy's, or the gateway address in the setup on the Docker host. If a proxy on another machine shows up with the
gateway address, every client of the published port does, so trust it only when no one else can reach that port.
Docker's published ports usually bypass host firewall rules such as those of `ufw`; filter them in the `DOCKER-USER`
chain or on a firewall in front of the host, and test it from a third machine.
```

By the Tester: `docs/UNIT_TESTS.md` (Test doubles +30 words): one row for `InMemoryServer`.

By the orchestrator from the Dev's text: `.squad/project.md` (+35 words), a new entry under *Security areas*:
"**Forwarded headers trust:** whose `X-Forwarded-*` headers are believed", with the parser, `ForwardedHeadersConfiguration`,
`ApplicationPipelineExtensions` and the link to `hosting.md`, *Security posture*.

There is no changelog file; the pull request carries the release-notes label for a feature.

## Architecture check

"No authentication or authorization in the app" stays: nothing here admits or refuses a user. Startup and dependency
wiring stay in the host project. Validation still fails startup before the database is contacted.

## Security considerations

- [x] Every byte or length limit on parsed input: no limits of our own. The parsed values are configuration; the
  headers are parsed by the platform, bounded by `ForwardLimit` and the server's header limits.
- [x] Every exception that can reach a user-visible message: only `OptionsValidationException` at startup, with E5's and
  E6's fixed texts, which carry the key and position, never the value.
- Off by default. Enabled, it adds no trusted address beyond the configured ones and the platform's loopback default.
- An attacker inside a trusted network, or behind a gateway address that is trusted while the port is published, can set
  scheme and client address. The documentation prefers the proxy's own address and closes the port in each setup.
- The name of a forwarded host must be covered by `AllowedHosts`; its port is not checked, so a trusted proxy can send
  `updates.example.lan:9999`. The check of the real `Host` is unchanged.
- The client address enters traces as `client.address` once the operator enables the feature. At the
  default log level no line carries it; at `Debug` the platform logs the address of ignored senders and the raw text of
  an address it cannot parse. The documentation has the level set back after the check.

## Decision records

- `docs/decisions/0119-forwarded-headers-are-believed-only-from-configured-senders-in-a-pass-of-our-own.md` (Proposed);
  it amends 0065, which is released (v1.3.11) and stays unedited.

## Challenge

No major objection; the minor ones:

- m1 (normalized wildcards): accepted, with S1.
- m2 ("before every middleware" is untrue): accepted. *Approach* fixes the wording for every document and XML comment,
  spec N2 speaks of the application's own steps, #751 gets the note.
- m3 (nothing pins that the switch is left alone): accepted. AC1 has `ApplicationPipelineExtensionsDisabledLeavesPlatformSwitchAlone`.
- m4 (port of the forwarded host): accepted, with S5.
- m5 (setup 1 loses the database network): accepted. *Documentation updates* names both networks and the fixed address;
  variant A starts exactly these lines, and after variant B the log names them as unproven.
- m6 (dotted variable lost in a shell): accepted. Fact 21, settled by variant A, with the `command:` form as the
  replacement; variant B starts the application without a shell.

## Security review

- S1 (wildcard check bypassed by normalization, blocking): fixed. `IsSingleHost` applies the platform's own
  normalization and holds the value and the result to the same rule; an entry that throws there is invalid. Rejecting all
  non-ASCII entries was the other way, but the approved spec allows every host name. The whole list was checked again
  against the real middleware: no entry the rule accepts opened the list, internationalized names and `*.` forms stay
  valid, and a full-width colon or slash is rejected. Test rows: fact 8.
- S2 (unknown zone dropped): fixed for addresses and networks, a row each; the wrong sentence is gone.
- S3 (the proxy must set the headers itself): taken verbatim into *Documentation updates*.
- S4 (address from the log, firewall): taken verbatim; the Docker statement is confirmed by Docker's documentation
  (fact 20). Spec S7 says that the log lists every ignored sender.
- S5 (two inaccurate sentences): both corrected above. `hosting.md` states that the port is not checked, and `INSTALL.md`
  that the log level is set back.

## Out of scope / follow-ups

- #751: its plan covers two things that run before the application's middleware, and so before the forwarded headers:
  `UseAuthentication()`, which the platform inserts itself unless the application calls it, and the automatic
  cross-site request check, which compares `Origin` with the unforwarded scheme. An `IStartupFilter` is the measured way
  to get ahead of both.
