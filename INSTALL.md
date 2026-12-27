# Installation via Docker

This guide walks through installing DockerUpdateGuard with Docker Compose. It
covers three setup tiers of increasing scope, all built around the same
container image (`networlddev/dockerupdateguard`) documented in
[DOCKER.md](DOCKER.md).

| Tier | Compose file | Contains |
| --- | --- | --- |
| Minimal | `docs/docker-compose.minimal.yml` | DockerUpdateGuard + PostgreSQL |
| Minimal + Trivy | `docs/docker-compose.trivy.yml` | Minimal setup + Trivy server for vulnerability scanning |
| Maximal | `docs/docker-compose.full.yml` | Trivy setup + full OpenTelemetry stack (Grafana, Loki, Tempo, Prometheus) |

Pick the tier that matches your needs; each file is fully self-contained, so
you only ever need to download one of them.

## Prerequisites

- Docker Engine 24+ with the Compose plugin (`docker compose version`)
- On Linux: a user allowed to access `/var/run/docker.sock`
- Outbound network access to Docker Hub (and, if used, your registry,
  Portainer, and OTLP endpoints)

## 1. Choose a directory

```bash
mkdir dockerupdateguard && cd dockerupdateguard
```

## 2. Download the compose file and environment template

Pick **one** of the three tiers below.

### Minimal

```bash
curl -fsSL -o docker-compose.yml \
  https://raw.githubusercontent.com/LarsLaskowski/DockerUpdateGuard/main/docs/docker-compose.minimal.yml
curl -fsSL -o .env \
  https://raw.githubusercontent.com/LarsLaskowski/DockerUpdateGuard/main/docs/.env.example
```

### Minimal + Trivy

```bash
curl -fsSL -o docker-compose.yml \
  https://raw.githubusercontent.com/LarsLaskowski/DockerUpdateGuard/main/docs/docker-compose.trivy.yml
curl -fsSL -o .env \
  https://raw.githubusercontent.com/LarsLaskowski/DockerUpdateGuard/main/docs/.env.example
```

### Maximal (Trivy + Telemetry)

```bash
curl -fsSL -o docker-compose.yml \
  https://raw.githubusercontent.com/LarsLaskowski/DockerUpdateGuard/main/docs/docker-compose.full.yml
curl -fsSL -o .env \
  https://raw.githubusercontent.com/LarsLaskowski/DockerUpdateGuard/main/docs/.env.example
```

The compose file is saved as `docker-compose.yml` so the plain `docker
compose` commands below work without `-f`. Keep the original filename instead
if you plan to switch tiers later and want to keep them side by side.

## 3. Configure `.env`

Open `.env` and set at least:

```env
POSTGRES_PASSWORD=change-me
```

Find the Docker socket's group id and add it to `.env` so the container can
read `/var/run/docker.sock`:

```bash
echo "DOCKER_GID=$(stat -c '%g' /var/run/docker.sock)" >> .env
```

If the socket is owned by `root:root` (common on Synology DSM and similar
appliances), `DOCKER_GID=0` — the `.env.example` default — already works and
this step can be skipped. See [DOCKER.md](DOCKER.md#linux-docker-socket-usage)
for background on why the container needs this.

Also set `AllowedHosts` (recommended): uncomment the line in `.env` and list
every host name and IP address you open the UI with, separated by `;` and
without port, e.g. `AllowedHosts=dockerupdateguard.example.lan;192.168.10.20;localhost;127.0.0.1`.
Requests with any other host name are answered with "Bad Request - Invalid
Hostname", which protects the UI against DNS rebinding. Left unset, every
name is accepted. Do not leave the line empty: an empty value accepts every
name. See [Security posture](docs/areas/hosting.md#security-posture).

Optionally set `DOCKERHUB_USERNAME` / `DOCKERHUB_PAT` for authenticated
Docker Hub API access (higher rate limits, private repositories).

## 4. Start the stack

```bash
docker compose up -d
```

Open http://localhost:8080. On the Maximal tier, Grafana is available at
http://localhost:3000 (default login `admin` / `admin`) with
DockerUpdateGuard's logs, metrics, and traces already flowing in through the
bundled OpenTelemetry Collector.

## 5. Check status and logs

```bash
docker compose ps
docker compose logs -f dockerupdateguard
```

The application applies its database migrations automatically on startup;
give it a few seconds after `up -d` before the UI responds.

## Updating

```bash
docker compose pull
docker compose up -d
```

Before updating from a version older than 1.3.10, check your `appsettings.json` (or the environment variable
`DockerUpdateGuard__DockerHub__Registry`): `DockerHub:Registry` must now be a plain host such as `docker.io`, not a URL
such as `https://hub.docker.com`; otherwise the container stops at startup with the message `'DockerUpdateGuard:DockerHub:Registry' must be a
Docker Hub registry host`. An absolute URL there that changed the web API address belongs in `DockerHub:ApiBaseUrl`.

If your `docker-compose.yml` still names `postgres:16-alpine`, `pull` and
`up -d` keep it on PostgreSQL 16; do not replace it with a newly downloaded
compose file: follow
[Upgrading from PostgreSQL 16](#upgrading-from-postgresql-16) instead, or the
new stack starts with an empty database.

## Upgrading from PostgreSQL 16

The compose files run PostgreSQL 18 with its data in the new volume
`dockerupdateguard-postgresql-data`. An installation whose
`docker-compose.yml` still names `postgres:16-alpine` keeps its data in the
volume `dockerupdateguard-postgres-data`, which PostgreSQL 18 cannot read, so
the data is dumped from the 16 database and restored into the 18 one. The 16
volume is not written to and stays as a fallback until the last step below.
The image's documentation is at <https://hub.docker.com/_/postgres>.

Run the commands in the directory of your `docker-compose.yml`. Replace the
file name in the first `curl` with the one of your tier (`docker-compose.minimal.yml`,
`docker-compose.trivy.yml` or `docker-compose.full.yml`, see step 2 above) and
paste the whole block at once: every line ends in `&&`, so the first command
that fails stops the rest.

```bash
grep -q 'postgres:16-alpine' docker-compose.yml && \
test ! -e dockerupdateguard-pg16.dump && \
test ! -e docker-compose.pg16.yml && \
curl -fsSL -o docker-compose.pg18.yml \
  https://raw.githubusercontent.com/LarsLaskowski/DockerUpdateGuard/main/docs/docker-compose.minimal.yml && \
docker compose stop dockerupdateguard && \
(umask 077 && docker compose exec -T postgres sh -c 'pg_dump -U "$POSTGRES_USER" -d "$POSTGRES_DB" --format=custom' > dockerupdateguard-pg16.dump) && \
docker compose down && \
mv docker-compose.yml docker-compose.pg16.yml && \
mv docker-compose.pg18.yml docker-compose.yml && \
docker compose up -d --wait postgres && \
docker compose exec -T postgres sh -c 'pg_restore -U "$POSTGRES_USER" -d "$POSTGRES_DB" --no-owner --single-transaction' < dockerupdateguard-pg16.dump && \
docker compose up -d
```

The first three commands make the block safe to run once only: it refuses to
start when `docker-compose.yml` no longer names `postgres:16-alpine` (the move
already happened, so a second run would replace the good dump with a dump of
the empty 18 database) or when the dump or `docker-compose.pg16.yml` already
exists, so neither is overwritten.

The dump holds the whole database, that is the inventory of your containers
and images and their vulnerability findings. It is created readable only by
its owner; like `.env`, keep it out of backups and shares you do not control.

If a command fails, nothing after it runs and the 16 volume is untouched:

- Failure before `docker compose down` (the download, the dump): fix the cause,
  delete the incomplete `dockerupdateguard-pg16.dump` and
  `docker-compose.pg18.yml`, run `docker compose up -d` to restart the old
  stack, and start the block again.
- Failure after it (the restore, the start): either fix the cause and run the
  remaining lines of the block from the failed one on (the restore is a single
  transaction and leaves the 18 database as it was when it fails), or go back to
  the old setup with `docker compose down`,
  `mv docker-compose.pg16.yml docker-compose.yml` and `docker compose up -d`. To try again from the old
  setup, delete `dockerupdateguard-pg16.dump` and start the block again; if its
  restore line then fails because the 18 database is not empty, recreate the
  database as described below and run the remaining lines from the restore line
  on.

If an 18 stack was already started with an empty database (for example after
replacing the compose file without this procedure), first go back to the old
stack: run `docker compose down`, put the old settings back in
`docker-compose.yml` (the image `postgres:16-alpine`, the mount
`dockerupdateguard-postgres-data:/var/lib/postgresql/data` and the entry
`dockerupdateguard-postgres-data:` under `volumes:`), run `docker compose up -d`
and check in the UI that your earlier data is there. Then run the block above.
Its restore line fails because the 18 database is not empty; stop the
application and recreate the database, then run the remaining lines of the
block from the restore line on:

```bash
docker compose stop dockerupdateguard
docker compose exec -T postgres sh -c 'dropdb -U "$POSTGRES_USER" --force "$POSTGRES_DB" && createdb -U "$POSTGRES_USER" "$POSTGRES_DB"'
```

Open the UI and check that your earlier data is there. Only then remove the old
volume, as a separate step. List the volumes and find the one named
`<project>_dockerupdateguard-postgres-data`:

```bash
docker volume ls | grep dockerupdateguard
```

> **Warning:** the new volume `<project>_dockerupdateguard-postgres`**ql**`-data`
> differs from the old one only by the letters `ql`. Removing the new one deletes
> the migrated database. Copy the name of the old one exactly, without `ql`:

```bash
docker volume rm <project>_dockerupdateguard-postgres-data
```

The dump `dockerupdateguard-pg16.dump` and `docker-compose.pg16.yml` can then
be deleted as well.

## Stopping / removing

```bash
docker compose down        # stop and remove containers, keep volumes
docker compose down -v     # also remove volumes (deletes the database!)
```

## Beyond the quick start

The compose files configure DockerUpdateGuard entirely through environment
variables (`DockerUpdateGuard__...`, `ConnectionStrings__...`,
`Telemetry__...`, `AllowedHosts`), following the standard ASP.NET Core configuration
convention where `__` maps to a JSON path segment. For advanced options not
covered by the tiers above — TLS-secured Docker engines, client
certificates, Portainer integration, DockerScout instead of Trivy, custom
scan intervals — mount an `appsettings.json` instead and see the full
configuration reference in [DOCKER.md](DOCKER.md) and the [README](README.md#configuration-reference).
With a mounted `appsettings.json`, an `AllowedHosts` value in `.env` wins over
the file's `AllowedHosts`; without one, the file decides.
An internal CA is trusted by mounting its PEM file into `/app/certs` (read-only), also with the default
non-root user; see [DOCKER.md](DOCKER.md).

## Behind a reverse proxy

A reverse proxy that terminates TLS must forward WebSocket connections and set the headers
([Reverse proxy](docs/areas/hosting.md#reverse-proxy) has the requirements and an nginx example). The application
believes its `X-Forwarded-For`, `X-Forwarded-Proto` and `X-Forwarded-Host` only when you enable
`DockerUpdateGuard:ForwardedHeaders` and name the address the proxy connects from. Which address that is, and how to
keep others from arriving with it, depends on where the proxy runs:

| Proxy runs | Address to trust | Keeping others out |
| --- | --- | --- |
| as a container on the application's Docker network | the proxy's own fixed address in `KnownProxies`, or a network only the two share in `KnownNetworks` | do not publish port 8080 |
| on the Docker host | the gateway address of the application's Docker network, in `KnownProxies` | publish the port on the host's loopback only (`127.0.0.1:8080:8080`) |
| on another machine | that machine's address, in `KnownProxies` (the expected case; confirm it in the log) | let only that machine reach the port (firewall) |

The log names every sender whose headers were ignored, not only the proxy: trust an address from it only when it is
the proxy's, or the gateway address in the setup on the Docker host. If a proxy on another machine shows up with the
gateway address, every client of the published port does, so trust it only when no one else can reach that port.
Docker's published ports usually bypass host firewall rules such as those of `ufw`; filter them in the `DOCKER-USER`
chain or on a firewall in front of the host, and test it from a third machine.

To see the address the application really sees, set this line under `environment:` of `dockerupdateguard`, run
`docker compose up -d`, open the UI through the proxy and read `docker compose logs dockerupdateguard` for
`Unknown proxy: <address>:<port>`:

```yaml
      Logging__LogLevel__Microsoft.AspNetCore.HttpOverrides: "Debug"
```

An address shown as `::ffff:172.18.0.1` is entered as `172.18.0.1`. Remove the line afterwards and run
`docker compose up -d` again: at `Debug` the log holds client addresses.

The settings go under `environment:` of the application's service, `dockerupdateguard`, in your `docker-compose.yml`.
`ASPNETCORE_HTTPS_PORT` is the port of the proxy's HTTPS address; with it, the application redirects plain HTTP
requests there.

### Proxy container on the same Docker network

Remove the `ports:` block of `dockerupdateguard`: a published port lets clients reach the application past the proxy.
Then add the following lines to your `docker-compose.yml`. Pick a subnet that no other network on your host uses.
`dockerupdateguard` stays on `default`, where it reaches PostgreSQL and the other services of your tier; the proxy is
on `proxy` only.

```yaml
services:
  dockerupdateguard:
    networks:
      - default
      - proxy
    environment:
      DockerUpdateGuard__ForwardedHeaders__Enabled: "true"
      DockerUpdateGuard__ForwardedHeaders__KnownProxies__0: "172.30.83.10"
      ASPNETCORE_HTTPS_PORT: "443"

  proxy:
    image: nginx:alpine
    restart: unless-stopped
    ports:
      - "443:443"
    volumes:
      - ./nginx.conf:/etc/nginx/conf.d/default.conf:ro
      - ./certs:/etc/nginx/certs:ro
    networks:
      proxy:
        ipv4_address: 172.30.83.10

networks:
  proxy:
    ipam:
      config:
        - subnet: 172.30.83.0/24
```

`nginx.conf` holds what is inside the `http { }` block of the
[nginx example](docs/areas/hosting.md#reverse-proxy), with `proxy_pass http://dockerupdateguard:8080;` in both
locations, and `./certs` holds its certificate and key.

### Proxy on the Docker host

```yaml
    ports:
      - "127.0.0.1:8080:8080"
    environment:
      DockerUpdateGuard__ForwardedHeaders__Enabled: "true"
      DockerUpdateGuard__ForwardedHeaders__KnownProxies__0: "172.18.0.1" # gateway of your network, see the log
      ASPNETCORE_HTTPS_PORT: "443"
```

Replace the `ports:` block with this one, and point the proxy at `http://127.0.0.1:8080`.

### Proxy on another machine

```yaml
    environment:
      DockerUpdateGuard__ForwardedHeaders__Enabled: "true"
      DockerUpdateGuard__ForwardedHeaders__KnownProxies__0: "192.168.10.5" # the proxy machine, see the log
      ASPNETCORE_HTTPS_PORT: "443"
```

Keep the published port, and let only the proxy machine reach it.

### Apply and check

Run `docker compose up -d` to apply. If the browser then reports too many redirects, the application does not believe
the proxy; see [Troubleshooting](docs/areas/hosting.md#troubleshooting). With `AllowedHosts` set in `.env`, list the
name the proxy sends as `Host`. If the proxy sends another `Host` than the browser's and passes that one in
`X-Forwarded-Host`, also set `DockerUpdateGuard__ForwardedHeaders__AllowedHosts__0` to the browser's name. HSTS makes
browsers use HTTPS for every port of that host name, and a set HTTPS port redirects direct access to port 8080 too.

## Security notes

- Mounting `/var/run/docker.sock` grants the container root-equivalent
  access to the Docker host. Only run these compose files on trusted hosts.
- Set a strong, unique `POSTGRES_PASSWORD`; do not commit your `.env` file.
- The UI has no sign-in unless you switch on [sign-in at an OpenID Connect provider](docs/areas/sign-in.md), which is
  off by default. With it, the database holds the keys that protect the sessions, unencrypted: whoever can read the
  database or a backup of it can take over a session. The sign-in also needs the name of the role that may start, stop and
  restart containers (`DockerUpdateGuard__Authentication__ContainerActionRole`); without it the application does not start. The
  provider has to put that role into the ID token ([Sign-in](docs/areas/sign-in.md#the-role-for-container-actions)).
- Without `AllowedHosts` the UI accepts every host name,
  which leaves it open to DNS rebinding from a page opened inside your
  network; see [Security posture](docs/areas/hosting.md#security-posture).
- Pin image tags (e.g. `networlddev/dockerupdateguard:1.2.3` instead of
  `:latest`) for reproducible, auditable deployments once you move past the
  initial evaluation.

## Troubleshooting

See [DOCKER.md](DOCKER.md#troubleshooting) for common issues, including
`appsettings.json` permission errors and Docker socket access on NAS
appliances, and the
["Bad Request - Invalid Hostname"](DOCKER.md#bad-request---invalid-hostname)
page that `AllowedHosts` produces. If pages load behind a reverse proxy but no
control reacts, see [Troubleshooting in the hosting document](docs/areas/hosting.md#troubleshooting). For
"Trivy scan timed out after N seconds", keep the volume `dockerupdateguard-trivy-cache` of the Trivy server and see
[the entry in DOCKER.md](DOCKER.md#trivy-scan-timed-out-after-n-seconds).
