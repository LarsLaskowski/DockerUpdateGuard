# Hosting and configuration

## Scope

How the application is configured, how it starts, how it serves HTTP and how its container image is built to run.
It covers loading and validating configuration, resolving the database connection, the startup sequence up to the
point where requests are served, configuration reload, the HTTP-level pipeline and error pages, the reverse proxy
requirements, the container image
and the security posture the deployment must provide. Operators rely on it to deploy and configure the application;
every feature area relies on it for validated configuration and a migrated database.

## Behavior

### Configuration sources

- Configuration is read from, in increasing precedence: `appsettings.json`, `appsettings.{Environment}.json`,
  environment variables and command-line arguments. Environment variables use `__` as the
  section separator (`DockerUpdateGuard__Scanning__RetryCount`).
- The application reads four top-level sections: `DockerUpdateGuard` (application settings), `Telemetry` (see
  [Telemetry](telemetry.md)), `ConnectionStrings` and `Logging`, and the top-level key `AllowedHosts` (see
  [Security posture](#security-posture)). The key-by-key reference with defaults and ranges is
  the configuration reference in `README.md`; what each feature key means is stated in the feature's area document.
- The environment defaults to `Production`. Only `Development` changes behavior here (see *HTTP pipeline*).
- Secrets (database password, Docker Hub PAT, Portainer password or API token, private registry passwords) are
  ordinary configuration values; any of the sources above may supply them. There is no further secret-store integration.

### Validation

- The whole `DockerUpdateGuard` section is validated as one unit. All rule violations are collected and reported
  together, each naming the offending key (for example `'DockerUpdateGuard:Database:MigrationRetryDelaySeconds' must be
  greater than zero`). Messages name keys and, at most, configured instance names, a configured client-certificate
  path and a configured registry host that occurs twice; they never echo connection strings, passwords, tokens or file
  contents.
- Docker instance names are trimmed before validation, so messages name the trimmed name (see
  [Docker instances](docker-instances.md), *Configured instances*). The registry of each Trivy registry credential is
  trimmed too ([Vulnerabilities](vulnerabilities.md#configuration)).
- Validation reads the configured client-certificate file (`CertificatePath`) of each enabled Docker instance, at
  startup and on every reload (none when it is blank or its extension is not `.pfx`/`.p12`); it reads no other file.
  The rules are in [Docker instances](docker-instances.md), *TLS options* and *Limits and errors*.
- The shipped `appsettings.json` passes validation once a connection string is supplied; its connection string is
  deliberately empty.
- Any violation fails startup: the process exits before the database is contacted and before any request is served.
- The `Telemetry` section is validated even earlier, while services are registered; see [Telemetry](telemetry.md).
- Rules owned by this area (`Authentication`: [Sign-in](sign-in.md#settings)):
  - the forwarded headers settings `DockerUpdateGuard:ForwardedHeaders:*` (see *Reverse proxy*). A trusted address is
    complete, so that a typo never trusts another one, and an invalid value fails startup also with `Enabled: false`.
    Each failure names the key, with the position of a list entry, and never the value:
    - with `Enabled: true` and both lists empty: `'DockerUpdateGuard:ForwardedHeaders:KnownProxies' or
      'DockerUpdateGuard:ForwardedHeaders:KnownNetworks' must be configured when forwarded headers are enabled`;
    - `'DockerUpdateGuard:ForwardedHeaders:KnownProxies:0' must be an IP address`: an entry is an IPv4 address of four
      decimal parts without leading zeros, or an IPv6 address without brackets and port (rejected: `172.18`,
      `010.0.0.1`, `[::1]:80`, and an address with a zone the system does not know);
    - `'DockerUpdateGuard:ForwardedHeaders:KnownNetworks:0' must be a network in CIDR notation without host bits`: such
      an address, `/` and a prefix length written without leading zeros, with no bit set after the prefix (rejected:
      `172.18.0.0`, `172.18/16`, `172.18.0.5/16`);
    - `'DockerUpdateGuard:ForwardedHeaders:ForwardLimit' must be between 1 and 10`;
    - `'DockerUpdateGuard:ForwardedHeaders:AllowedHosts:0' must name a host without scheme, port or path`: an entry is
      a host name, an IPv4 address, an IPv6 address in brackets or a subdomain wildcard such as `*.example.lan`;
      rejected are a blank entry, one with a scheme, port or path, and one that stands for every host (`*`, `0.0.0.0`,
      `[::]`), also when it does so only once the platform has normalized it;
  - a connection string must resolve to a non-blank value (see *Database connection*);
  - `DockerUpdateGuard:Database:MaxConnectionRetryCount`, `MaxConnectionRetryDelaySeconds`,
    `MigrationStartupTimeoutSeconds`, `MigrationRetryDelaySeconds`, `MigrationLockTimeoutSeconds` and
    `MigrationCommandTimeoutSeconds` must each be greater than zero.
- A configured URL must not have an `@` outside its user info. A value has one when it contains `@` and either
  contains more than one `@` or parses with an empty user info; a user info that is present must therefore be the
  one `@`-terminated part of the authority. The rule applies to the URL keys of the `DockerUpdateGuard` section
  (Docker instance `BaseUrl`, Portainer `BaseUrl`, `DockerHub:ApiBaseUrl`, `ReleaseMetadata:DotNetBaseUrl` and
  `NginxBaseUrl`, `Vulnerabilities:TrivyBaseUrl`, `DockerScoutLoginUrl` and `DockerScoutBaseUrl`); the
  `Telemetry:OtlpEndpoint` rule is in [Telemetry](telemetry.md). It is checked after the existing configured,
  absolute and scheme rules, so a value gets at most one of these failures, and it replaces the Portainer
  plaintext-HTTP failure. The failure is exactly `<subject> has an '@' that does not end its user info; percent-encode '@', '#', '?' and '/' in a user name or password`, where the subject is `'<key>'` with the full configuration path as key, or `'<key>' of Docker instance '<Name>'` for a key inside a Docker instance, and never the
  value. The reason: the URI parser ends the authority at the first `/`, `?` or `#`, so
  `https://admin#secret@portainer.example` would send the credentials to host `admin`. Percent-encode `@`, `#`, `?`
  and `/` in a user name or password to keep such a URL working.
- A failure about a key inside a Docker instance entry names the key relative to the entry and the instance by its
  configured name, as `'<key>' of Docker instance '<Name>'`, for example `'Portainer:BaseUrl' of Docker instance
  'Production' must be configured when Portainer is enabled`, because configuration addresses the entries by list
  position, not by name. An entry without a name is reported as `'Name' must be configured for every entry of
  'DockerUpdateGuard:DockerInstances'`. See [decision 0013](../decisions/0013-docker-instance-keys-are-named-relative-to-the-instance.md).
- The rules for feature keys (Docker Hub, release metadata, vulnerabilities, scanning, Docker instances, Portainer)
  are part of the respective area documents; they are enforced by the same validation step.

### Database connection

- The database is PostgreSQL. The connection string is resolved in this order:
  1. `DockerUpdateGuard:ConnectionString`, trimmed, when it is not blank;
  2. otherwise `ConnectionStrings:{name}`, where `{name}` is `DockerUpdateGuard:ConnectionStringName`
     (default `DockerUpdateGuard`).
- Validation and the database registration use the same resolution, so the validated connection string is always
  the one in use.
- During normal operation, a database command that fails transiently is retried up to
  `DockerUpdateGuard:Database:MaxConnectionRetryCount` times (default `8`) with a back-off of at most
  `DockerUpdateGuard:Database:MaxConnectionRetryDelaySeconds` seconds (default `30`) between attempts.
- The documented compose files run PostgreSQL 18 with its data in the volume `dockerupdateguard-postgresql-data` at
  `/var/lib/postgresql`, where the image keeps a major-specific subdirectory. An installation of PostgreSQL 16 is moved
  by dump and restore as described in [`INSTALL.md`](../../INSTALL.md#upgrading-from-postgresql-16).

### Startup sequence

Startup runs these steps in order; requests are served and background jobs start only after all of them have
succeeded.

1. **Configuration** is bound and validated (see *Validation*).
2. **Remove leftover Trivy scan directories** ([Vulnerabilities](vulnerabilities.md#trivy)); a failure only warns.
3. **Wait for the database.** The application opens and closes a connection. A transient failure (a database error
   the driver reports as transient, a socket error or a timeout, also when wrapped in another error) is retried every
   `DockerUpdateGuard:Database:MigrationRetryDelaySeconds` seconds (default `5`) until
   `DockerUpdateGuard:Database:MigrationStartupTimeoutSeconds` (default `120`) have elapsed since the first attempt.
   Each retry is logged with its attempt number. A non-transient failure, or a transient one after the deadline, is
   logged and fails startup.
4. **Apply migrations.** Pending schema migrations are applied automatically. On PostgreSQL the application first
   takes the session-scoped advisory lock with key `5410320540103205` on the same connection that runs the
   migrations, so instances starting concurrently against one database apply migrations one at a time; the others
   wait for the lock and then find nothing left to apply. The lock is polled without blocking: every
   `DockerUpdateGuard:Database:MigrationRetryDelaySeconds` seconds the application tries to take it, so the 30-second
   database command timeout does not bound the wait. Each failed attempt is logged with the attempt number and the
   seconds waited. The wait ends at the deadline `DockerUpdateGuard:Database:MigrationLockTimeoutSeconds` seconds
   (default `900`) after it started: an attempt at or after the deadline that fails is logged with the key name and
   fails startup. Taking the lock and migrating form one unit: if a transient fault forces a retry, both are
   repeated together, but the deadline is not restarted. The wait runs before the host starts, so the host's
   shutdown signal handling is not active during it and a termination signal ends the process. The lock is released
   afterwards; a failed release is logged and does not change the outcome, because the lock also ends with the
   session. A failed migration is logged and fails startup.
   Each statement of the migration runs under the command timeout
   `DockerUpdateGuard:Database:MigrationCommandTimeoutSeconds` seconds (default `900`) instead of the database command
   timeout; it replaces any `Command Timeout` of the connection string for these statements, so an operator who set a
   longer one there sets this key to match. The previous command timeout of the context is restored afterwards, and
   the lock queries and the commands after the migration keep the database command timeout. A statement that exceeds
   the timeout fails like a transient fault, so lock and migration are retried as described above. A migration that
   runs longer than `MigrationLockTimeoutSeconds` needs that key raised for the instances waiting for the lock.
5. **Synchronize configured Docker instances** into the database (see [Docker instances](docker-instances.md)).
6. **Reconcile interrupted container actions.** Every container action run still *requested* or *running* from the
   previous process becomes *failed* with an interruption message (see [Container actions](container-actions.md#action-runs));
   the number of reconciled runs is logged when it is above zero.
7. **Move tracked image references to canonical catalog entries.** The current version of every observed image and
   every container tag selection that still names a non-canonical Docker Hub spelling moves to the canonical entry
   (see [Image catalog](image-catalog.md#moving-tracked-state-to-canonical-entries)); the number of moved rows is
   logged when it is above zero.
8. **Seed the inventory gauges** from the database (see [Telemetry](telemetry.md)).

Only local work runs on this path. Work that needs the network, such as Docker Hub account image
discovery, runs in the background jobs after startup (see [Scan engine](scan-engine.md)), so an unreachable
registry never delays or prevents startup.

### Configuration reload

- `appsettings.json` and `appsettings.{Environment}.json` are watched; a change is picked up without a restart.
  Values that are read on use take effect at their next use; the feature areas state which of their keys do, and the
  [Scan engine](scan-engine.md) states when job intervals change.
- These values are read once at startup and need a restart to change:
  - the connection string, `DockerUpdateGuard:ConnectionStringName` and all `DockerUpdateGuard:Database:*` keys;
  - `DockerUpdateGuard:DockerHub:ApiBaseUrl`, `DockerUpdateGuard:DockerHub:RequestTimeoutSeconds` (also the request
    timeout for generic registries and release-metadata feeds) and `DockerUpdateGuard:ReleaseMetadata:*`;
  - the `DockerUpdateGuard:ForwardedHeaders` and `:Authentication` sections;
  - the whole `Telemetry` section.
- A reloaded configuration is validated by the same rules as at startup when it is next read; a reload that fails
  validation raises an error where it is read: the host keeps running, the background jobs keep their last known
  interval ([Scan engine](scan-engine.md#background-jobs)), and other reads fail where they are made and are logged
  by their run or page. Because validation reads the client-certificate
  files again, a certificate file deleted or broken while the application runs makes the reloaded configuration
  invalid.

### HTTP pipeline

- The application serves only its interactive web UI and static assets; there is no separate HTTP API.
- In every environment, with `DockerUpdateGuard:ForwardedHeaders:Enabled`, the headers of a trusted sender replace
  the request's scheme, host and client address before the application's own error handling, HSTS, HTTPS redirect,
  not-found page and anti-forgery validation use them (see *Reverse proxy*). The platform's own steps before these,
  such as the check of `AllowedHosts`, see the request as the proxy sent it.
- Outside `Development`:
  - an unhandled exception while processing a request renders the `/error` page with a generic message
    ("Unexpected error"); no exception details, stack traces or configuration values are shown;
  - HSTS is applied to HTTPS requests, and HTTP requests are redirected to HTTPS (status 307) when an HTTPS port is
    known to the server, for example through `ASPNETCORE_HTTPS_PORT` or `HTTPS_PORT`. The redirect keeps path and query
    and leaves out port 443. The container listens on plain HTTP, so behind a proxy a request counts as HTTPS only
    when a trusted proxy says so.
- In `Development`, the platform's developer exception page is shown instead and there is no HSTS or HTTPS
  redirection.
- In every environment, a response with an error status code and no body (such as `404`) is re-rendered as the
  `/not-found` page, and an unknown route inside the UI shows the same page. Both pages are described in
  [Web UI](web-ui.md).
- Form posts are protected by anti-forgery validation. With [sign-in](sign-in.md), authentication follows the status
  pages.

### Reverse proxy

Every page is interactive over a connection to `/_blazor`. A reverse proxy in front of the application must:

- forward `/_blazor` as a WebSocket, over HTTP/1.1 with the `Upgrade` and `Connection` headers;
- use a read timeout above 90 seconds, SignalR's long-polling poll timeout (example: 300 seconds), for the
  long-polling fallback;
- not buffer the responses of `/_blazor`;
- send all requests to one application instance, because a connection's state lives in that process;
- when `DockerUpdateGuard:ForwardedHeaders` is enabled, set `X-Forwarded-For` and `X-Forwarded-Proto` itself on every
  request, and `X-Forwarded-Host` too when its `AllowedHosts` is used, replacing or appending to what the client sent:
  a value the proxy passes through unchanged is believed as if it were the proxy's own.

The proxy adds no login: without [sign-in](sign-in.md), keep the perimeter of
*Security posture*. TLS is the proxy's. HSTS and the redirect to HTTPS are the application's only when it processes
the proxy's headers; otherwise it sees plain HTTP, and they are left to the proxy. The proxy forwards `Host`, so the
top-level `AllowedHosts`, when set, lists the name in the browser's address bar.

Forwarded headers are off by default, and then `X-Forwarded-*` headers change nothing, unless the platform's own
switch `ASPNETCORE_FORWARDEDHEADERS_ENABLED` is set, which the application leaves as it is. With
`DockerUpdateGuard:ForwardedHeaders:Enabled: true`:

- `X-Forwarded-For` (client address) and `X-Forwarded-Proto` (scheme) are processed only when the direct sender is
  *trusted*: its address is in `KnownProxies` or `KnownNetworks`, or is loopback. An IPv4 entry also matches the
  IPv4-mapped IPv6 form of the address. From any other sender all headers are ignored.
- `X-Forwarded-Host` replaces the request's host only when the section's `AllowedHosts` covers its name; otherwise it
  is ignored and the other headers still apply. Only the name is checked; a port in the header is taken as sent. The
  top-level `AllowedHosts` still checks the `Host` the proxy sends, never `X-Forwarded-Host`.
- At most `ForwardLimit` hops (default `1`, up to `10`) are processed, counted from the application outwards, and each
  further one only when the previous address is trusted. With `1`, an address a client put into `X-Forwarded-For`
  itself is not used.
- `ASPNETCORE_FORWARDEDHEADERS_ENABLED` then adds nothing: no further hop and no trust of other senders.

Which address to trust, and how to keep other clients from arriving with it, depends on where the proxy runs;
[`INSTALL.md`](../../INSTALL.md#behind-a-reverse-proxy) has the three setups and the compose lines.

nginx, with a certificate of your own. It reaches the published port, so it fits a proxy on the Docker host (with the
port published on `127.0.0.1` and `proxy_pass http://127.0.0.1:8080`) or on another machine. The three
`X-Forwarded-*` lines are for forwarded headers:

```nginx
http {
    map $http_upgrade $connection_upgrade {
        default upgrade;
        ''      close;
    }

    server {
        listen 443 ssl;
        server_name dockerupdateguard.example.lan;

        ssl_certificate     /etc/nginx/certs/dockerupdateguard.crt;
        ssl_certificate_key /etc/nginx/certs/dockerupdateguard.key;

        # 1.1 is the default only from nginx 1.29.7 on
        proxy_http_version 1.1;
        proxy_set_header Host       $host;
        proxy_set_header X-Forwarded-For   $remote_addr;
        proxy_set_header X-Forwarded-Proto $scheme;
        proxy_set_header X-Forwarded-Host  $host;
        proxy_set_header Upgrade    $http_upgrade;
        proxy_set_header Connection $connection_upgrade;

        location / {
            proxy_pass http://docker-host.example.lan:8080;
        }

        location /_blazor {
            proxy_pass http://docker-host.example.lan:8080;
            proxy_read_timeout 300s;
            proxy_buffering off;
        }
    }
}
```

Other proxies:

- **Caddy** (`reverse_proxy`) forwards WebSocket connections and `Host` without further configuration, and sets no
  read timeout by default.
- **Traefik** forwards WebSocket connections without further configuration.
- **Proxy managers** such as Nginx Proxy Manager have a switch for it (*Websockets Support*); turn it on.
- **Synology DSM reverse proxy:** add the custom headers `Upgrade: $http_upgrade` and
  `Connection: $connection_upgrade` to the rule.

### Container image

- The runtime image is based on the Alpine variant of the ASP.NET Core runtime (`mcr.microsoft.com/dotnet/aspnet`,
  `11.0-alpine` by default). The base image name and digest are recorded as the OCI labels
  `org.opencontainers.image.base.name` and `org.opencontainers.image.base.digest`; a release build fills both from the
  same image, the Dockerfile's `BASE_RUNTIME` default, and writes the digest in its bare form (`sha256:` followed by
  64 hex digits) as the OCI annotation defines it; a release whose base digest has another form fails.
- The application listens on plain HTTP on port `8080` on all interfaces. TLS is not terminated inside the container.
- The process runs as UID `64000` in the root group (GID `0`), never as UID `0`. `/app` is owned by `64000:0` with
  group permissions equal to owner permissions, so the application also works when started with another UID in
  group `0`. Membership in group `0` keeps a `root:root` Docker socket readable where the socket grants group access.
- The Trivy CLI is bundled at `/usr/local/bin/trivy` (taken from the digest-pinned `aquasec/trivy` image of v0.76.2,
  by default), so Trivy client mode works without extra installation (see [Vulnerabilities](vulnerabilities.md)). The
  deployment tiers of the documented compose files run the Trivy server of the same version.
- Scan results and the vulnerability database stay with the Trivy server, in its `/root/.cache`: keep that directory in
  a volume. A server that loses it downloads the database again, and every layer is analyzed again.
- The client cache directory `/tmp/trivy` needs no volume. It holds the Java DB and, during a background download of
  it, the directory `dockerupdateguard-java-db` ([Vulnerabilities](vulnerabilities.md#trivy)). A recreated container
  loses the Java DB; a volume there saves downloading it again. The running UID must be able to write it: a new named volume is `root:root` with mode `0755`, so Java scans
  fail until it is given to that UID (`chown 64000:0` for the default user).
- `/tmp` also takes the temporary files of a scan, among them the Java DB download (about 1.0 GB), which is still there
  while the database is unpacked; without a volume on `/tmp/trivy` that is about 2.6 GB (2026-12-22), in memory when
  `/tmp` is a tmpfs. A scan's files lie in a directory of its own under `/tmp`
  ([Vulnerabilities](vulnerabilities.md#trivy)), removed when the scan ends; the next start removes a leftover.
- A background download of the Java DB keeps its archive in the cache directory, not in `/tmp` itself. With an outdated
  Java DB in place it needs up to about 4.2 GB there (archive 1.0, new database 1.6, old database 1.6; 2026-12-22). A
  staging directory left by a killed application is removed at the next start.
- The image sets `TRIVY_SKIP_VERSION_CHECK=true` and `TRIVY_DISABLE_TELEMETRY=true`, so Trivy sends no update check
  or usage data to `check.trivy.dev` and contacts only the Trivy server, the Docker Engine at `/var/run/docker.sock`
  when it is mounted there, and the registries, including Trivy's Java DB repository when an image contains Java
  archives. Setting either to `false` brings the request back, and a Trivy run
  outside the image needs both set by the operator
  ([0016](../decisions/0016-the-bundled-trivy-skips-its-update-check-and-telemetry.md)).
- The image sets `DockerUpdateGuard__DisplayVersion` to the version it was built with.
- CA certificates are installed so outbound TLS connections can be verified.
- Before the application starts, the entrypoint:
  1. checks that `/app/appsettings.json` and `/app/appsettings.{Environment}.json`, if present, are readable by the
     running user; if one exists but is not readable, it prints the UID/GID and how to fix the host permissions,
     and exits with code `1`;
  2. trusts the CA certificates mounted into `/app/certs`, for any UID, root included: every complete PEM
     certificate block of the `.crt` and `.pem` files (other file names are skipped with a message; files in
     subdirectories and dotfiles are ignored) is written to its own file in a new private directory under `/tmp`
     (mode `0700`, owned by the running user), and that directory is appended to `SSL_CERT_DIR`, after a pre-set
     value (a message names it) or else after `/etc/ssl/certs`. The application, its database driver and the bundled
     Trivy read `SSL_CERT_DIR`, so they trust the mounted certificates in addition to the system CA certificates. The
     system trust store, `SSL_CERT_FILE` and `update-ca-certificates` are never used or changed. Only blocks whose
     marker lines are exactly `-----BEGIN CERTIFICATE-----` and `-----END CERTIFICATE-----` (not indented, label
     `CERTIFICATE` only, so neither `TRUSTED CERTIFICATE` nor DER files are accepted) around at least one base64
     body line are taken; a byte order mark and CRLF line endings are tolerated, and the files written hold the
     standard markers and the body lines only, so a private key in the same file is never copied. A block that is
     well-formed PEM but no certificate is counted and then ignored by the TLS libraries without affecting the
     other files. When no file yields a block, or `/tmp` is not writable, a message is printed, only the system CA
     certificates apply and the container starts; certificate handling never stops the container. A read-only root
     filesystem therefore needs a writable `/tmp` (for example `--tmpfs /tmp`). `/tmp` should not be shared between
     containers, and certificate directories of earlier starts are not removed.

### Security posture

These properties hold today and must be provided for by the deployment:

- **No authentication or authorization without [sign-in](sign-in.md) (the default).** The sign-in is the recommended
  protection ([steps](../../INSTALL.md#sign-in-with-keycloak-example)). Without it every page and action is available
  to anyone who can reach port `8080`, so run the application behind a trusted perimeter: a private network, a VPN or a
  reverse proxy that authenticates users.
- **Enabling Portainer for a Docker instance lets UI users start, stop and restart its containers** through the
  configured Portainer credentials: everyone who reaches the UI, or with [sign-in](sign-in.md) only holders of the
  configured role ([Container actions](container-actions.md)).
- **Forwarded headers are trusted only by configuration.** Whoever can send requests from a trusted address can set
  the client address, the scheme and, within the section's `AllowedHosts`, the host. Trust the proxy's own address, not
  a subnet that other clients share; a very wide network such as `0.0.0.0/0` trusts everyone. The gateway address of a
  Docker network lies in its subnet and can stand for other clients that reach the published port, so whoever trusts
  it must keep that port closed to them. No sign-in is added.
- **Host names are accepted unrestricted unless `AllowedHosts` is set.** `AllowedHosts` (top-level key, environment
  variable `AllowedHosts`) lists the host names, `;`-separated, that requests may carry in `Host`; unset, empty or
  containing `*`, every name is accepted, which is the default.
  - With a list, a request with any other host name is answered with 400 ("Bad Request - Invalid Hostname") before
    any page, asset or UI connection is served. The port is not part of the comparison, case does not matter, and an
    entry `*.example.lan` covers its subdomains but not `example.lan`. IP addresses are not exempt: every address the
    browser uses must be listed like a name, `localhost` and `127.0.0.1` included, IPv6 in brackets (`[::1]`).
  - It is the deployment's protection against DNS rebinding, recommended for every deployment: set it to every name
    and address the browser's address bar uses for the UI; behind a reverse proxy, to the `Host` the proxy forwards
    to the application: it checks that `Host`, never `X-Forwarded-Host`. A change in `appsettings.json`
    applies to the next request without a restart.
  - The documented compose files take it from `AllowedHosts` in `.env` and leave it unset without one. A value set
    there is an environment variable and wins over a mounted `appsettings.json`; an empty value does too and accepts
    every name, so the line is commented out, never left empty.
  - Example: `"AllowedHosts": "dockerupdateguard.example.lan;192.168.10.20"` in `appsettings.json`, or
    `AllowedHosts=dockerupdateguard.example.lan;192.168.10.20` in the compose `.env`
    ([decision 0065](../decisions/0065-allowed-host-names-stay-open-by-default-and-optional-in-the-compose-files.md)).
- **No health-check endpoint and no rate limiting.**
- **Docker socket access is root-equivalent on the host.** Mounting the host's Docker socket gives the application,
  and anyone who controls it, the power of root on that host. This is inherent to the feature.
- **Single instance.** Several instances may share one database for migrations (see *Startup sequence*), but the
  background jobs do not coordinate across instances (see [Scan engine](scan-engine.md)).
- That secrets never appear in logs or telemetry is stated in [Telemetry](telemetry.md); that the UI never shows
  them is stated in [Web UI](web-ui.md).

## Limits and errors

| Situation | Result |
| --- | --- |
| Invalid `DockerUpdateGuard` configuration at startup | Startup fails; every violation is reported with its key. |
| `Enabled: true` for forwarded headers with no trusted address, or an invalid value of the section | Startup fails with the message of *Validation*. |
| Forwarded headers from a sender that is not trusted | All are ignored; the request is handled as with the feature off. |
| `X-Forwarded-Host` that the section's `AllowedHosts` does not cover | Ignored; the other forwarded headers still apply. |
| More forwarded hops than `ForwardLimit` | Only that many, counted from the application outwards, are processed. |
| No connection string resolves | Startup fails: `'DockerUpdateGuard:ConnectionString' or 'ConnectionStrings:{name}' must be configured`. |
| Invalid `Telemetry` configuration | Startup fails before the host is built (see [Telemetry](telemetry.md)). |
| Database unreachable within `MigrationStartupTimeoutSeconds` | The attempts are logged; startup fails. |
| Non-transient database error while waiting | Startup fails immediately. |
| Migration fails | Logged; startup fails. |
| Migration lock not acquired within `MigrationLockTimeoutSeconds` | Logged with the key; startup fails. |
| A migration statement exceeds `MigrationCommandTimeoutSeconds` | Retried with lock and migration up to `MaxConnectionRetryCount` times, so that statement alone can hold startup for the timeout × (`MaxConnectionRetryCount` + 1), plus the retry back-off and the migration's other statements; then logged and startup fails. |
| Advisory lock cannot be released | Logged; the migration outcome stands. |
| Mounted settings file not readable by the container user | Entrypoint exits with code `1` and a fix-it message. |
| No usable certificate in `/app/certs` (missing directory, no files, nothing that is a PEM certificate block) | A message is printed; only the system CA certificates apply; the container starts. |
| `/tmp` not writable when certificates are mounted | A message is printed; the mounted certificates are not used; the container starts. |
| Unhandled exception in a request (non-Development) | The `/error` page with a generic message. |
| Unhandled error in an interactive page | The [circuit error notice](layout-navigation.md#circuit-error-notice) with a reload link; before the first interactive render, a page with a [connection notice](layout-navigation.md#connection-notice) shows that one instead. |
| Unknown URL or bodyless error status | The `/not-found` page. |
| Request whose host name a restricted `AllowedHosts` does not list | 400 Bad Request ("Invalid Hostname"); nothing is served. |

### Troubleshooting

**Pages render, but no control reacts.**

- *Symptom:* the page looks complete, buttons and the dark-mode toggle do nothing, and after 10 seconds the
  [connection notice](layout-navigation.md#connection-notice) appears. The browser console may show a failed
  WebSocket connection and `/_blazor` requests ending with `504`.
- *Cause:* the connection to `/_blazor` never delivers the first render: typically a reverse proxy does not forward
  the WebSocket upgrade, and the long-polling fallback fails too.
- *Check:* open the application directly on port `8080`; if the controls react there, the proxy is the cause. In the
  browser's network tools, a working WebSocket request to `/_blazor` has status `101`.
- *Fix:* apply the [reverse proxy requirements](#reverse-proxy): forward the upgrade headers and set the read
  timeout above 90 seconds.

**The browser reports too many redirects behind a reverse proxy.**

- *Symptom:* every page ends in an endless redirect to the same HTTPS address.
- *Cause:* an HTTPS port is set, and the application sees plain HTTP: the proxy's address is missing from `KnownProxies`
  and `KnownNetworks`, forwarded headers are not enabled, or the proxy does not send `X-Forwarded-Proto: https`.
- *Check:* set the log level of `Microsoft.AspNetCore.HttpOverrides` to `Debug`; `Unknown proxy: <address>:<port>`
  names a sender whose headers were ignored (see
  [`INSTALL.md`](../../INSTALL.md#behind-a-reverse-proxy)).
- *Fix:* trust the proxy's address, or have the proxy send the header, and restart the application.

Two side effects of HTTPS behind a proxy: HSTS makes browsers use HTTPS for every port of that host name, and a set
HTTPS port redirects direct access to port `8080` too.

### Known gaps

None.

## Related decisions

- [0007](../decisions/0007-client-certificates-are-validated-as-pkcs12-at-startup.md): client certificates are
  validated as PKCS#12 at startup, so validation reads a file.
- [0011](../decisions/0011-mounted-ca-certificates-use-a-private-cert-dir.md): mounted CA certificates are trusted
  through a private directory appended to `SSL_CERT_DIR`, so no write access to the system trust store is needed.
- [0012](../decisions/0012-configured-urls-are-rejected-when-an-at-sign-is-not-their-user-info-separator.md):
  configured URLs are rejected when an `@` is not their user-info separator.
- [0016](../decisions/0016-the-bundled-trivy-skips-its-update-check-and-telemetry.md): the bundled Trivy skips its
  update check and telemetry through the image's environment.
- [0051](../decisions/0051-the-bundled-trivy-and-the-compose-trivy-servers-move-to-v0-76-2.md): the bundled Trivy and
  the compose Trivy servers move to v0.76.2, measured again.
- [0032](../decisions/0032-the-migration-lock-is-awaited-by-polling-against-its-own-deadline.md): the migration lock
  is polled against its own deadline instead of blocking under the command timeout.
- [0033](../decisions/0033-migration-statements-run-under-a-command-timeout-of-their-own.md): the migration
  statements run under a command timeout of their own, set around the migration and restored afterwards.
- [0050](../decisions/0050-the-compose-files-move-postgresql-to-a-new-volume-carried-over-by-dump-and-restore.md):
  the compose files run PostgreSQL 18 in a new volume, and an existing 16 installation is carried over by dump and
  restore.
- [0065](../decisions/0065-allowed-host-names-stay-open-by-default-and-optional-in-the-compose-files.md): the
  allowed host names stay open by default and are optional in the compose files, passed through from `.env`.
- [0119](../decisions/0119-forwarded-headers-are-believed-only-from-configured-senders-in-a-pass-of-our-own.md): forwarded
  headers are believed only from configured senders and loopback, in one pass of the application's own.

## Not here

- What each feature key means and its valid range: the feature areas ([Docker instances](docker-instances.md),
  [Registries](registries.md), [Base images](base-images.md), [Update detection](update-detection.md),
  [Vulnerabilities](vulnerabilities.md), [Container actions](container-actions.md), [Scan engine](scan-engine.md)).
- The complete configuration key reference: `README.md`, *Configuration reference*.
- Retry of outbound HTTP calls: [Integration failures](integration-failures.md).
- Logs, traces, metrics and the rule that credentials stay out of them: [Telemetry](telemetry.md).
- Pages and what they show: [Web UI](web-ui.md).
- Building, testing, CI and releasing the image: `docs/CONTRIBUTING.md`.
- Compose files and the walkthrough for the deployment tiers: `INSTALL.md`.
