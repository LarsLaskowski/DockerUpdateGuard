# Contributing

<!-- project:begin getting-started -->
## Getting started

### Machine setup

To begin you'll need Git, the .NET SDK, and a PostgreSQL instance set up on your machine.

The `DockerUpdateGuard` repository uses Git as its source control system. If you haven't already installed it, you can download it [here](https://git-scm.com/downloads) or, if you prefer a GUI-based approach, try [GitHub Desktop](https://desktop.github.com/).

Once Git is installed, you'll also need a .NET 11 SDK at least as new as the one `global.json` names (currently `11.0.100`; a later feature band of .NET 11 works too) for the solution's target framework `net11.0`. Instructions and downloads for your preferred OS can be found [here](https://dotnet.microsoft.com/download).

The application connects to a PostgreSQL database at runtime and applies EF Core migrations automatically on startup. A local PostgreSQL instance (native or via Docker) is enough for development.

Format checks rely on `reihitsu-format`, a .NET tool. Install it once with:

```shell
dotnet tool install -g Reihitsu.Cli
```

> [!IMPORTANT]
> The above steps are a one-time setup for your machine and do not need to be repeated after the initial configuration.

### Cloning the repository

Now that your machine is set up, you can clone the `DockerUpdateGuard` repository. Open a terminal and run this command:

```shell
git clone https://github.com/LarsLaskowski/DockerUpdateGuard.git
```

Cloning via SSH:

```shell
git clone git@github.com:LarsLaskowski/DockerUpdateGuard.git
```

### Installing and building

From within the folder where you've cloned the repo, restore, format, and build the solution with the following commands:

```shell
dotnet restore DockerUpdateGuard.slnx
reihitsu-format ./
dotnet build DockerUpdateGuard.slnx -c Release --no-restore
```

### Running tests

```shell
dotnet test DockerUpdateGuard.slnx -c Release --no-build
```

Coverage, single-test and analyzer commands are listed in [`.squad/stack.md`](../.squad/stack.md).

For detailed rules on how unit tests should be structured and named, see [`UNIT_TESTS.md`](UNIT_TESTS.md).
<!-- project:end getting-started -->

## Submitting a pull request

Nothing is ever committed or pushed directly to `main` — every change goes through a separate branch and
a pull request.

Pull requests are merged with **Squash and merge**: the PR title becomes the single commit subject on
`main` and the description its body, so the commits on the branch are working history and need not be
curated. Keep the branch up to date by merging the current `main` into it (no force-push needed); do not
use the plain *Create a merge commit* or *Rebase and merge* buttons (see the process decisions in
[`decisions/process.md`](decisions/process.md)).

For PR naming use the following convention: `[area] Description` (no period at the end).

- For the area, use one of the areas listed below, capitalized. Issue titles use the same `[area]` prefix.
- For the description, do not reference an issue number in there. A clear, short summary of what
  the change entails is enough; there is room to elaborate in the description.

<!-- project:begin areas -->
Areas: `Data`, `Telemetry`, `UI`, `Scanning`, `Host`, `Tests`, `Docker`, `CI`, `Docs` — the affected project or
feature. Use before/after screenshots in the PR description when a change affects the UI.
<!-- project:end areas -->

When a PR is related to an issue, use the `Closes #issuenumber` syntax so the issue links to the
PR automatically and closes when the PR is merged.

The PR's label decides its section in the generated release notes: `.github/release.yml` lists the sections and
their labels, a PR with none of them is listed under *Other changes*, and `ignore-for-release` leaves it out.

Follow the PR template in [`.github/pull_request_template.md`](../.github/pull_request_template.md).

## Contributions from outside

Issues and pull requests from forks are welcome. Changes in this repository are spec-driven: what a feature does
is agreed as acceptance criteria before it is built, and the maintainers own those criteria.

- **Bug fixes and documentation** may come as a pull request directly. Describe how to reproduce the bug, or
  link an issue that does.
- **Features and changes of behavior start with an issue** (the feature request template). A maintainer answers
  with the proposed scenarios and acceptance criteria; open a pull request once you agree on them, and link the
  issue with `Closes #…`. A feature pull request without an agreed issue is put on hold until there is one.
- **Out of scope for an outside pull request:** the AI squad and agent instructions (`.squad/` except
  `stack.md` and `project.md`, `.claude/`, `AGENTS.md`, `CLAUDE.md`, `.github/copilot-instructions.md`), the
  text outside the `<!-- project:… -->` blocks of the template's marked files, and the workflows under
  `.github/workflows/`. The first two come from a shared template and are changed there, the workflows are the
  repository's own; the *Fork scope* check fails on the first two. Open an issue instead.
- **Checks on a fork:** pull requests from forks run without repository secrets, so the analysis that needs one
  (e.g. SonarQube Cloud) does not run there; a maintainer runs it before merging. Run the quality gates below
  locally so the pull request arrives clean. The CI run of a first-time contributor's fork waits for a maintainer's
  approval before it starts.
- Maintainers may push to your branch ("Allow edits by maintainers") or carry the change on in a branch of their
  own; you stay credited as co-author of the squashed commit.

## Quality gates

Code-style rules are documented in [`AGENTS.md`](../AGENTS.md) and in
[`.squad/stack.md`](../.squad/stack.md), and are binding for all contributions. Before opening a pull
request, run the commands from `stack.md`: *Format*, *Build*, the *Analyzer gate* (no analyzer diagnostic
of any severity in a changed file) and the *Coverage gate* (new or changed production code with the branch conditions
its report records, line coverage overall, thresholds in [`UNIT_TESTS.md`](UNIT_TESTS.md#code-coverage)). A pull request is
expected to arrive clean (see the process decisions in [`decisions/process.md`](decisions/process.md)).

<!-- project:begin releases -->
## Versioning and releases

Only the Product Manager creates releases, by hand: no AI agent creates or pushes a `v*` tag or creates a GitHub
release, not even with approval. The release's `v*.*.*` tag, set on `main`, starts
`.github/workflows/release.yml`, which builds and tests, pushes the Docker image (version and `latest`) to Docker Hub
(`networlddev/dockerupdateguard`) and writes the generated notes into the GitHub Release: it replaces notes entered
by hand, and creates the release when only the tag was pushed. Merging a PR by itself
never publishes a release (see [`ARCHITECTURE.md`](ARCHITECTURE.md), *Build, CI, and deployment*).

The [GitHub milestones](https://github.com/LarsLaskowski/DockerUpdateGuard/milestones) are the release plan: one
milestone is one release, due when its last open issue has been closed.

### Updating the bundled Trivy

Dependabot does not read the images of the Dockerfile (it names them through build arguments) and leaves
`aquasec/trivy` of the example compose files alone (`.github/dependabot.yml`), so the Trivy CLI the image bundles (the
`TRIVY_IMAGE` build argument in `src/DockerUpdateGuard/Dockerfile`, pinned by digest) and the compose Trivy servers are
updated by hand, together. Decision records
[0015](decisions/0015-the-trivy-scan-target-follows-an-end-of-options-marker.md),
[0016](decisions/0016-the-bundled-trivy-skips-its-update-check-and-telemetry.md),
[0116](decisions/0116-each-trivy-scan-gets-its-own-temporary-directory-and-the-java-db-stays-with-the-scan.md),
[0117](decisions/0117-the-java-db-is-downloaded-in-the-background-into-a-staging-directory-after-a-scan-timed-out-on-it.md) and
[0118](decisions/0118-private-registry-credentials-reach-trivy-through-a-docker-configuration-of-the-scan.md)
rest on measurements and the source of the bundled
version, so every new version is measured again before it is bundled, and the results go into the pull request:

1. Take the digest of the new version's multi-arch image index (`docker buildx imagetools inspect
   aquasec/trivy:<version>`, line `Digest:`) and check that `docker pull aquasec/trivy@<digest>` succeeds.
2. Check that Aqua Security published that index: a digest proves which bytes were fetched, not who published them.
   With cosign v3 or later, which reads the signature that Trivy's release attaches to the index as an OCI referrer,
   run

   ```shell
   cosign verify aquasec/trivy@<digest> \
     --certificate-oidc-issuer https://token.actions.githubusercontent.com \
     --certificate-identity https://github.com/aquasecurity/trivy/.github/workflows/reusable-release.yaml@refs/tags/v<version>
   ```

   and check that it reports the signature as verified. The identity names Trivy's release workflow at the new
   version's tag, not the pattern on
   [Trivy's signature verification page](https://github.com/aquasecurity/trivy/blob/main/docs/getting-started/signature-verification.md),
   which accepts any workflow of the repository. Put the command and its output in the pull request; if the
   verification fails, stop the update.
3. Extract `/usr/local/bin/trivy` from that image (`docker create`, `docker cp`) and check that `trivy --version`
   names the new version and that `file` reports the binary as statically linked, since the runtime image is
   Alpine-based.
4. With `TRIVY_SERVER` pointing at an unreachable server (for example `http://127.0.0.1:9`), re-run the cases of
   #367 with the provider's argument list ([Vulnerabilities](areas/vulnerabilities.md#trivy)): without `--`, the
   target `--config=x.y/z:latest` is read as an option; after `--`, the targets `--config=…`, `--input=…` and `-a/b`
   are taken as image names, the run exits non-zero and opens no file they name (for example checked with
   `strace -f -e trace=open,openat`); `-- library/alpine:3.20` takes the normal scan path and fails on the
   unreachable server, which shows that `TRIVY_SERVER` is read.
5. Run one scan with `TRIVY_SKIP_VERSION_CHECK=true` and `TRIVY_DISABLE_TELEMETRY=true` and a control run without
   them, watching the process's DNS lookups and connections: the first reaches no destination other than those
   [Hosting](areas/hosting.md#container-image) lists, and never `check.trivy.dev`; the control run shows the request
   to `check.trivy.dev`, so the observation is known to see it.
6. With `TRIVY_CACHE_DIR` and `TMPDIR` set to empty directories, run `trivy image --download-java-db-only` and kill it
   (SIGKILL) during the download: the only file under `TMPDIR` is `trivy-*/oci-download-*/javadb.tar.gz`. Run it again
   to the end: exit 0, `java-db` in the cache directory, `TMPDIR` empty. Then check what the background download
   relies on ([Vulnerabilities](areas/vulnerabilities.md#trivy)):
   - with a cache directory that holds only that current `java-db/metadata.json`, the same command downloads nothing;
   - against a reachable Trivy server, a scan of an image with Java archives with `TRIVY_SKIP_JAVA_DB_UPDATE=true` and
     an empty cache directory exits non-zero and its error output names `--skip-java-db-update`;
   - `tar tzf` on the Java DB archive (pull it with `oras pull` from the repository Trivy's log names) lists
     `trivy-java.db` before `metadata.json`.
7. Check that registry credentials reach only their registry ([Vulnerabilities](areas/vulnerabilities.md#trivy)).
   Run a private registry stand-in on `127.0.0.1` that serves a small image with a `.jar` file and a second stand-in
   on `localhost` as Java DB host that answers 401 with a Bearer challenge, and log the `Authorization` header of both.
   Scan with `trivy image --format cyclonedx --image-src remote <registry>/<repository>:<tag>` and
   `TRIVY_JAVA_DB_REPOSITORY=<java-db-host>/aquasecurity/trivy-java-db:1`; every case exits non-zero, because the
   stand-in serves no database or the registry refuses:
   - registry asking for Basic, `DOCKER_CONFIG` with a password holding a comma, a colon, spaces and `#`: the registry gets the
     credentials and the image is pulled, the Java DB host gets no `Authorization`, and the error output holds neither
     password, `auth` value nor user name;
   - control, the same with `TRIVY_USERNAME` and `TRIVY_PASSWORD` instead and a password without a comma, because Trivy
     splits both variables at commas: the Java DB host gets the Basic header, so the observation is known to see a
     leak;
   - registry answering with a Bearer challenge and a token address, `DOCKER_CONFIG`: the token address gets Basic, the
     registry then Bearer, the Java DB host no `Authorization`, and the error output holds none of the three values;
   - the same with a wrong password and a token address that answers `account <user> rejected`: record whether the
     error output holds the user name (it did with v0.76.2), which is why the output of such a scan is withheld.
8. Change together: the `TRIVY_IMAGE` default and the version in its comment in the Dockerfile, the
   `aquasec/trivy:<version>` image of both Trivy servers in `docs/docker-compose.trivy.yml` and
   `docs/docker-compose.full.yml` (client and server stay on one version), and the bundled version named in
   [Hosting](areas/hosting.md#container-image) and in records 0005, 0015 and 0016: in place while a record is
   unreleased, through a new record that amends it once it is released ([Decision records](decisions/README.md)).
   A version named as the one a past measurement was made with (v0.58.1) stays.

### Updating the Keycloak example

Patch versions of `keycloak/keycloak` in `docs/docker-compose.keycloak.yml` come from Dependabot, which is told to
leave minor and major versions alone (`.github/dependabot.yml`). Keycloak fixes vulnerabilities only in its current
minor version and Dependabot does not report a new one, so look for one before every release. For a new minor or major
version, go through [the steps](../INSTALL.md#sign-in-with-keycloak-example) with the new image, correct the labels and
the version they name, and change the compose file and `INSTALL.md` together.
<!-- project:end releases -->

<!-- project:begin stability -->
## Stability policy

An essential consideration in every pull request is its impact on the system. Avoid introducing unnecessary
breaking changes, performance or functional regressions, or negative impacts on usability. In particular,
preserve the guarantees listed in [`.squad/project.md`](../.squad/project.md) (*Guarantees*) and described in
[`ARCHITECTURE.md`](ARCHITECTURE.md) unless a change explicitly intends to alter one.
<!-- project:end stability -->

## Reporting security issues

Do not report security vulnerabilities through public GitHub issues. See
[`SECURITY.md`](../SECURITY.md) for the private reporting process.

## License

<!-- project:begin license -->
By contributing to this project, you agree that your contributions will be licensed under the same
[MIT License](../LICENSE.md) that covers the project.
<!-- project:end license -->
