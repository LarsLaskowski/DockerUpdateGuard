# Base images

## Scope

Which images an observed image is built on, and what follows from that: the observed-image scan that resolves the
base-image chain from image labels, the base-image relationship graph it stores, the shared base images view that shows
which observed images and running containers depend on the same base, and the derived runtime detection that recognizes
a .NET or nginx runtime inside an image and compares it with the upstream release feeds. Users rely on it to see where
a base-image update or vulnerability reaches; vulnerability refreshes and the dashboard rely on the stored graph.

## Behavior

### Observed-image scan

- An observed-image scan works on the observed image's current image version ([Image catalog](image-catalog.md)) in
  three steps, each reading registry data as described in [Registries](registries.md):
  1. **Tag refresh** — a tag lookup for the current version. On success its publication time and tag metadata are
     stored on the version. Otherwise the scan becomes *failed* (outcome *failed*) or *partial* (any other outcome).
  2. **Base-image resolution** — described below.
  3. **Derived runtime check** — described below.
- The scan ends *succeeded* when no step reported a problem, *partial* or *failed* as the steps decide (*failed* is
  never lowered to *partial*). An unexpected error in any step makes the scan *failed*. The messages of all steps are
  stored on the scan run, each distinct message once. When scans run, overlap rules and scan-run bookkeeping:
  [Scan engine](scan-engine.md).

### Resolving the chain

- Base images are resolved only for observed images. Running containers are not resolved themselves; a container
  joins an observed image's chain only when it runs the exact image version — tag and digest — of that observed image.
  A container on another digest of the same tag has no base images.
- The source is the image configuration's labels: `org.opencontainers.image.base.name` names the base image (parsed as
  an image reference, see [Image catalog](image-catalog.md)); `org.opencontainers.image.base.digest` supplies its
  digest (lowercased) when the name carries none. Both values have their control characters replaced by spaces before
  they are parsed ([Integration failures](integration-failures.md#remote-text-fields)). The same rule applies to Docker Hub and to every other registry.
- A name that cannot be parsed as an image reference, or whose registry, repository or tag is outside the reference
  grammar ([Image catalog](image-catalog.md#image-references)), counts as no label: the chain ends at that depth and the
  chain found so far is kept. A digest outside the digest grammar is dropped and the base image is kept without it.
- The chain is followed by reading each base image's own configuration and labels. Depth 1 is the direct base; the
  chain ends at depth 5, at an image without the label, or at a base whose configuration cannot be read (the chain
  found so far is kept).
- An image without the label has an empty chain; that is a successful resolution.
- When the observed image's own configuration cannot be read, resolution is unavailable: the stored chain is left
  unchanged and the scan becomes *failed* (outcome *failed*) or *partial* (any other outcome).
- Only base-image relationships exist.

### Storing the chain

- A successful resolution replaces the stored base-image relationships of the current version: the previous ones are
  removed and the new chain (possibly empty) is recorded. Relationships belong to the image version, so those of an
  earlier current version remain when the observed image moves to a new version.
- For each base image a tag lookup refreshes the exact base. Its stored tag is:
  - the label's tag when it is a specific version tag (semantic or year-prefixed, see
    [Update detection](update-detection.md)) or when no digest is known;
  - otherwise (a floating tag such as `latest` with a digest) the specific version tag of the same repository that
    points at the same digest, searched among at most 150 tags — restricted to the floating tag's version line unless
    it is `latest`, and to tags published since the floating tag itself; when none is found, the label's tag.
- The base image's catalog entry is the stored tag plus the digest. When the tag lookup succeeded, its publication
  time and tag metadata are stored on that entry; when it did not, the relationship is still recorded and the scan
  becomes *partial* (unless already *failed*) with the lookup's message.
- A relationship records the child (the observed image's current version), the base, the depth, the source reference
  (the image whose label named this base: the observed image for depth 1, the previous base for deeper levels) and the
  scan run that recorded it (cleared when that run is deleted). The source reference is stored cut to 500 characters
  with a trailing `…`; a valid reference with parts near their limits can be longer than that, and the cut is
  deterministic, so the grouping stays stable.
- A relationship is unique per child, base, depth and type; depth is greater than zero and child and base differ.

### Shared base images

- A base image's users are its consuming observed images — enabled observed images whose current image version has the
  base in its chain, at every depth — and the current containers (the latest runtime scan per Docker instance) that
  run one of those current versions, stopped containers included. The usage count is the number of consuming observed
  images plus those containers. `/base-images` lists a base as shared when its usage count is at least 2; a disabled
  observed image and a non-current version of an observed image contribute nothing.
- Entries are grouped case-insensitively: a base with a digest by `registry/repository@digest` (tags that resolve to
  the same digest merge); a base without a digest by `registry/repository:tag` together with its source reference.
- Each entry shows the number of distinct consuming observed images, the references of their current versions, the
  current containers running one of those versions, and a vulnerability summary of the base
  ([Vulnerabilities](vulnerabilities.md)); every figure is computed from the consumers only.
- Entries are ordered by number of containers, then number of observed images (both descending), then by reference.
- The detail pages' base image chain and the deduplicated-base gauge ([Telemetry](telemetry.md)) still cover every
  recorded base, shared or not.

### Derived runtime detection

- Recognizes the .NET or nginx runtime an image is built on, also without base-image labels. One runtime per image.
- Inputs: for observed images the environment variables of the image configuration from the registry; for running
  containers the environment of the local image and its build history (each entry's command and comment) from the
  Docker Engine ([Docker instances](docker-instances.md)). Registry images have no build history, so the
  history-based signals apply to running containers only.
- Signals, strongest first; on equal strength environment variables win over history, and earlier history entries
  over later ones:

  | Strength | Signal |
  | -------- | ------ |
  | 0 | Environment variable `DOTNET_VERSION` |
  | 1 | Environment variable `NGINX_VERSION`; `DOTNET_VERSION` in history |
  | 2 | Environment variable `ASPNET_VERSION`; `NGINX_VERSION` in history |
  | 3 | `ASPNET_VERSION` in history |
  | 4 | A history reference to `mcr.microsoft.com/dotnet/aspnet`, `runtime`, `runtime-deps` or `sdk` with tag `x.y.z` |

- Variable names are matched case-insensitively; in history the name must be followed by `=`, `:` or whitespace and a
  version. The version is the first `major.minor.patch` in the value (anything after it is ignored); a value without
  three numeric parts is no signal. The channel is `major.minor`.
- The detection result carries only the runtime kind, version, channel and signal source, never the raw environment
  entry or history text it was read from.

### Release feeds and runtime findings

- **.NET:** `releases-index.json` under `DockerUpdateGuard:ReleaseMetadata:DotNetBaseUrl` (default
  `https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/`). Per channel (`channel-version`) the latest
  runtime (`latest-runtime`) and whether that release is a security release (`security`). An entry of `releases-index`
  that is not a JSON object is left out; the other entries still count.
- **nginx:** the `download/` page under `DockerUpdateGuard:ReleaseMetadata:NginxBaseUrl` (default
  `https://nginx.org/`). Every `nginx-x.y.z.tar.gz` link counts; a channel's latest is its highest version.
- Both URLs are fixed at startup and must be absolute `http`/`https` URLs without an `@` outside their user info ([Hosting](hosting.md)). A feed is loaded at
  most once per scan and not kept between scans. A channel missing from the feed gives no finding.
- A runtime is outdated when the feed's latest version of the same channel is higher than the detected one. Only
  patch updates within the channel are reported; a newer channel is never suggested.
- An outdated runtime yields an update finding of type *derived base runtime update*:
  - on an observed image: summary "Own image uses an outdated .NET base runtime" (discovered image) or "Observed image
    uses an outdated .NET base runtime" (manual image), likewise for NGINX. The details name the detected and the
    latest version, add for .NET that the latest release includes security fixes when it does, and advise to rebuild
    and republish (own image) or that the upstream publisher must rebuild (manual image);
  - on a running container: the same check, made only when the container's update evaluation completed
    ([Update detection](update-detection.md)); when the tag lookup failed, or processing the container raised an error after
    its new snapshot was recorded, the previous derived findings stay active and move to that snapshot
    ([Update detection](update-detection.md#update-findings-and-tag-candidates));
    the summary says "Own image …" when the container runs a discovered
    image's repository (an *Ignored* one excepted), otherwise "A linked image uses an outdated … base runtime".
- On an observed image the previous findings are replaced: with no runtime detected they are removed; with a runtime
  detected and the feed available they are removed and a new one is added if still outdated; when the configuration
  or the feed cannot be read they stay as they are.
- On a running container the previous derived findings are replaced by the runtime check, not by the container's
  update evaluation: when the image inspect, the image history and the feed were read they are deactivated and a new
  one is added if still outdated; with no runtime detected they are deactivated; when the image inspect, the image
  history or the feed cannot be read (a channel missing from the feed included) they stay active and move to the
  container's new snapshot, which the pages read, so the alert survives a transient failure.

## Limits and errors

- Chain depth is capped at 5; base-tag resolution searches at most 150 tags.
- Registry outcomes other than *succeeded* never abort the scan; they set *partial* or *failed* and add the registry's
  message (status code and an excerpt of the response body, see [Integration failures](integration-failures.md#excerpts-of-remote-text)).
- Feed failures (non-success status, missing `releases-index` array, unreadable content: malformed JSON, a string that does not decode, or a root that is
  not a JSON object) only suppress the runtime
  finding and keep the previous one (observed image and running container); they do not change the scan status.
  Unreadable content is logged as a warning.

## Related decisions

- [0076: The .NET release index is parsed as a remote JSON object, and an entry that is not one is left out](../decisions/0076-the-dotnet-release-index-is-parsed-as-a-remote-json-object-and-an-entry-that-is-not-one-is-left-out.md)
- [0054: A base image is shared from two users among enabled observed images and their containers](../decisions/0054-a-base-image-is-shared-from-two-users-among-enabled-observed-images-and-their-containers.md)
- [0042: A runtime container keeps its derived runtime finding while its runtime check cannot be completed](../decisions/0042-a-runtime-container-keeps-its-derived-runtime-finding-while-its-runtime-check-cannot-be-completed.md)

## Not here

- Reading configurations, tags and labels from registries, and their timeouts: [Registries](registries.md); retry:
  [Integration failures](integration-failures.md).
- Parsing references and the catalog entries: [Image catalog](image-catalog.md).
- Tag formats, version lines and update recommendations: [Update detection](update-detection.md).
- Vulnerabilities of base images: [Vulnerabilities](vulnerabilities.md).
- Schedules, overlap rules and scan-run retention: [Scan engine](scan-engine.md).
- Page layout of `/base-images` and the detail pages: [Web UI](web-ui.md).
