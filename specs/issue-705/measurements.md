# Measurement: what the bundled Trivy client keeps in its cache directory

2026-12-22, orchestrator, in the session container (Docker 29.10.1, `dockerd --iptables=false --bridge=none`, through the
session's HTTPS proxy). Client: Trivy **0.76.2** from the Dockerfile's `TRIVY_IMAGE` digest
(`aquasec/trivy@sha256:8f6bb947dbc528902e11f2f5be52f7b519f6a39d5d148f41166f2040499768fb`), `--user 64000:0`, run in that
image (not in the DockerUpdateGuard image), with the provider's arguments and `--timeout 1800s`. Server:
`aquasec/trivy:0.76.2`. Scan images are read from the registry (no Docker socket in the client).

## Commands

The script both runs were sourced from (`$CA` is the proxy CA bundle):

```bash
IMG=aquasec/trivy@sha256:8f6bb947dbc528902e11f2f5be52f7b519f6a39d5d148f41166f2040499768fb
NET="--network host -e HTTPS_PROXY=$HTTPS_PROXY -e HTTP_PROXY=$HTTPS_PROXY -e NO_PROXY=127.0.0.1 -e SSL_CERT_FILE=/ca.crt -v $CA:/ca.crt:ro"
CENV="-e TRIVY_CACHE_DIR=/tmp/trivy -e TRIVY_SKIP_VERSION_CHECK=true -e TRIVY_DISABLE_TELEMETRY=true -e TRIVY_SERVER=http://127.0.0.1:4954"
server() { docker run -d --name tsrv $NET -e TRIVY_SKIP_VERSION_CHECK=true -e TRIVY_DISABLE_TELEMETRY=true -v tsrv-cache:/root/.cache aquasec/trivy:0.76.2 server --listen 127.0.0.1:4954 >/dev/null; for i in $(seq 1 120); do docker logs tsrv 2>&1 | grep -q 'Listening' && break; sleep 2; done; docker logs tsrv 2>&1 | tail -4; }
reset_server() { docker rm -f tsrv >/dev/null 2>&1; docker volume rm tsrv-cache >/dev/null 2>&1; server; }
LIST='echo "--- id"; id; echo "--- find /tmp/trivy /tmp/trivy-*"; find /tmp/trivy /tmp/trivy-* -exec ls -ldn {} \; 2>&1; echo "--- du"; du -sh /tmp/trivy /tmp/trivy-* 2>&1'
SCAN='trivy image --format json --quiet --scanners vuln --pkg-types os,library --timeout 1800s -- "$T" >/tmp/out.json 2>/tmp/err.txt'
client() { # image, extra docker args
  local t=$1; shift
  docker run --rm --user 64000:0 $NET $CENV -e T="$t" "$@" --entrypoint sh $IMG -c "s=\$(date +%s); $SCAN; rc=\$?; echo \"exit=\$rc duration=\$((\$(date +%s)-s))s out=\$(wc -c </tmp/out.json)B\"; head -c 600 /tmp/err.txt; $LIST"
}
```

M1-M3: `server; client library/alpine:3.20; client library/tomcat:11-jre21; client library/tomcat:11-jre21`
(a fresh client container each time, so the client directory starts empty).
M4: `reset_server; client library/tomcat:11-jre21`, then `du`/`find` on the server's `/root/.cache`.
M5: M4 with `-v cli-vol:/tmp/trivy` (new named volume), then again after `chown 64000:0`.
M1v: M1 with a volume on `/tmp/trivy` owned by 64000, server reset.
M6: M4 with the client process killed (`kill -9`) once `/tmp` held more than 100 MB.

## Output M1-M3

```text
2026-12-22T18:11:44Z	INFO	[vulndb] Downloading vulnerability DB...
2026-12-22T18:11:44Z	INFO	[vulndb] Downloading artifact...	repo="mirror.gcr.io/aquasec/trivy-db:2"
2026-12-22T18:11:48Z	INFO	[vulndb] Artifact successfully downloaded	repo="mirror.gcr.io/aquasec/trivy-db:2"
2026-12-22T18:11:48Z	INFO	Listening 127.0.0.1:4954...
=== M1
exit=0 duration=0s out=26551B
--- id
uid=64000 gid=0(root) groups=0(root)
--- find /tmp/trivy /tmp/trivy-*
find: /tmp/trivy: No such file or directory
find: /tmp/trivy-*: No such file or directory
--- du
du: /tmp/trivy: No such file or directory
du: /tmp/trivy-*: No such file or directory
=== M2
exit=0 duration=17s out=1252865B
--- id
uid=64000 gid=0(root) groups=0(root)
--- find /tmp/trivy /tmp/trivy-*
drwxr-xr-x    3 64000    0             4096 Dec 22 18:12 /tmp/trivy
drwxr-xr-x    2 64000    0             4096 Dec 22 18:12 /tmp/trivy/java-db
-rw-r--r--    1 64000    0        1612406784 Dec 22 00:59 /tmp/trivy/java-db/trivy-java.db
-rw-r--r--    1 64000    0              153 Dec 22 18:12 /tmp/trivy/java-db/metadata.json
find: /tmp/trivy-*: No such file or directory
--- du
1.5G	/tmp/trivy
du: /tmp/trivy-*: No such file or directory
=== M3
exit=0 duration=1s out=1252865B
--- id
uid=64000 gid=0(root) groups=0(root)
--- find /tmp/trivy /tmp/trivy-*
find: /tmp/trivy: No such file or directory
find: /tmp/trivy-*: No such file or directory
--- du
du: /tmp/trivy: No such file or directory
du: /tmp/trivy-*: No such file or directory
```

## Output M4-M6

```text
=== M4
2026-12-22T18:12:19Z	INFO	[vulndb] Downloading vulnerability DB...
2026-12-22T18:12:19Z	INFO	[vulndb] Downloading artifact...	repo="mirror.gcr.io/aquasec/trivy-db:2"
2026-12-22T18:12:24Z	INFO	[vulndb] Artifact successfully downloaded	repo="mirror.gcr.io/aquasec/trivy-db:2"
2026-12-22T18:12:24Z	INFO	Listening 127.0.0.1:4954...
exit=0 duration=20s out=1252865B
--- id
uid=64000 gid=0(root) groups=0(root)
--- find /tmp/trivy /tmp/trivy-*
drwxr-xr-x    3 64000    0             4096 Dec 22 18:12 /tmp/trivy
drwxr-xr-x    2 64000    0             4096 Dec 22 18:12 /tmp/trivy/java-db
-rw-r--r--    1 64000    0        1612406784 Dec 22 00:59 /tmp/trivy/java-db/trivy-java.db
-rw-r--r--    1 64000    0              153 Dec 22 18:12 /tmp/trivy/java-db/metadata.json
find: /tmp/trivy-*: No such file or directory
--- du
1.5G	/tmp/trivy
du: /tmp/trivy-*: No such file or directory
--- server cache
1.8G	/root/.cache
drwxr-xr-x    3 0        0             4096 Dec 22 18:12 /root/.cache
drwx------    4 0        0             4096 Dec 22 18:12 /root/.cache/trivy
drwx------    2 0        0             4096 Dec 22 18:12 /root/.cache/trivy/fanal
-rw-------    1 0        0          2097152 Dec 22 18:12 /root/.cache/trivy/fanal/fanal.db
drwxr-xr-x    2 0        0             4096 Dec 22 18:12 /root/.cache/trivy/db
-rw-r--r--    1 0        0              153 Dec 22 18:12 /root/.cache/trivy/db/metadata.json
-rw-r--r--    1 0        0        1962463232 Dec 22 13:43 /root/.cache/trivy/db/trivy.db
=== M5a new named volume, unchanged
2026-12-22T18:12:47Z	INFO	[vulndb] Downloading vulnerability DB...
2026-12-22T18:12:47Z	INFO	[vulndb] Downloading artifact...	repo="mirror.gcr.io/aquasec/trivy-db:2"
2026-12-22T18:12:53Z	INFO	[vulndb] Artifact successfully downloaded	repo="mirror.gcr.io/aquasec/trivy-db:2"
2026-12-22T18:12:53Z	INFO	Listening 127.0.0.1:4954...
exit=1 duration=10s out=0B
2026-12-22T18:13:04Z	FATAL	Fatal error	run error: image scan error: scan error: scan failed: failed analysis: analyze error: pipeline error: failed to analyze layer (sha256:a5906c871821e1010daaf3a8ea28cdb2a92852e179eda8cf25f824958302b00e): post analysis error: post analysis error: Unable to initialize the Java DB: Java DB open error: failed to mkdir: mkdir /tmp/trivy/java-db: permission denied
--- id
uid=64000 gid=0(root) groups=0(root)
--- find /tmp/trivy /tmp/trivy-*
drwxr-xr-x    2 0        0             4096 Dec 22 18:12 /tmp/trivy
find: /tmp/trivy-*: No such file or directory
--- du
4.0K	/tmp/trivy
du: /tmp/trivy-*: No such file or directory
=== M5b after chown 64000:0
2026-12-22T18:13:05Z	INFO	[vulndb] Downloading vulnerability DB...
2026-12-22T18:13:05Z	INFO	[vulndb] Downloading artifact...	repo="mirror.gcr.io/aquasec/trivy-db:2"
2026-12-22T18:13:11Z	INFO	[vulndb] Artifact successfully downloaded	repo="mirror.gcr.io/aquasec/trivy-db:2"
2026-12-22T18:13:11Z	INFO	Listening 127.0.0.1:4954...
WARNING: IPv4 forwarding is disabled. Networking will not work.
drwxr-xr-x    2 0        0             4096 Dec 22 18:12 /v
drwxr-xr-x    2 64000    0             4096 Dec 22 18:12 /v
exit=0 duration=21s out=1252864B
--- id
uid=64000 gid=0(root) groups=0(root)
--- find /tmp/trivy /tmp/trivy-*
drwxr-xr-x    3 64000    0             4096 Dec 22 18:13 /tmp/trivy
drwxr-xr-x    2 64000    0             4096 Dec 22 18:13 /tmp/trivy/java-db
-rw-r--r--    1 64000    0        1612406784 Dec 22 00:59 /tmp/trivy/java-db/trivy-java.db
-rw-r--r--    1 64000    0              153 Dec 22 18:13 /tmp/trivy/java-db/metadata.json
find: /tmp/trivy-*: No such file or directory
--- du
1.5G	/tmp/trivy
du: /tmp/trivy-*: No such file or directory
=== M1v alpine with mounted volume
WARNING: IPv4 forwarding is disabled. Networking will not work.
2026-12-22T18:13:34Z	INFO	[vulndb] Downloading vulnerability DB...
2026-12-22T18:13:34Z	INFO	[vulndb] Downloading artifact...	repo="mirror.gcr.io/aquasec/trivy-db:2"
2026-12-22T18:13:40Z	INFO	[vulndb] Artifact successfully downloaded	repo="mirror.gcr.io/aquasec/trivy-db:2"
2026-12-22T18:13:40Z	INFO	Listening 127.0.0.1:4954...
exit=0 duration=2s out=26551B
--- id
uid=64000 gid=0(root) groups=0(root)
--- find /tmp/trivy /tmp/trivy-*
drwxr-xr-x    2 64000    0             4096 Dec 22 18:13 /tmp/trivy
find: /tmp/trivy-*: No such file or directory
--- du
4.0K	/tmp/trivy
du: /tmp/trivy-*: No such file or directory
=== M6 kill during Java DB download
2026-12-22T18:13:44Z	INFO	[vulndb] Downloading vulnerability DB...
2026-12-22T18:13:44Z	INFO	[vulndb] Downloading artifact...	repo="mirror.gcr.io/aquasec/trivy-db:2"
2026-12-22T18:13:49Z	INFO	[vulndb] Artifact successfully downloaded	repo="mirror.gcr.io/aquasec/trivy-db:2"
2026-12-22T18:13:49Z	INFO	Listening 127.0.0.1:4954...
exit=137
Killed
--- id
uid=64000 gid=0(root) groups=0(root)
--- find /tmp/trivy /tmp/trivy-*
find: /tmp/trivy: No such file or directory
drwx------    7 64000    0             4096 Dec 22 18:13 /tmp/trivy-2386164196
drwx------    2 64000    0             4096 Dec 22 18:13 /tmp/trivy-2386164196/oci-download-3102870968
-rw-r--r--    1 64000    0         91873259 Dec 22 18:13 /tmp/trivy-2386164196/oci-download-3102870968/javadb.tar.gz
drwx------    2 64000    0             4096 Dec 22 18:13 /tmp/trivy-2386164196/image-layers-3503550000
drwx------    2 64000    0             4096 Dec 22 18:13 /tmp/trivy-2386164196/analyzer-composite-518444186
drwx------    2 64000    0             4096 Dec 22 18:13 /tmp/trivy-2386164196/analyzer-composite-1979972229
drwx------    2 64000    0             4096 Dec 22 18:13 /tmp/trivy-2386164196/analyzer-composite-1391450536
--- du
du: /tmp/trivy: No such file or directory
100.5M	/tmp/trivy-2386164196
find: invalid number '1M'
[73 analyzer-file-* lines elided]
```

## Results

| Case | Result |
| ---- | ------ |
| M1 | alpine, no Java: exit 0, `/tmp/trivy` not created; with a mounted volume (M1v) it stays empty |
| M2 | tomcat: exit 0 in 17 s; `/tmp/trivy/java-db/trivy-java.db` (1,612,406,784 bytes) and `metadata.json` |
| M3 | same image, server kept: exit 0 in 1 s, nothing written by the client |
| M4 | server cache lost: all layers analyzed again, Java DB fetched again, 20 s; server keeps `trivy/db` (1,962,463,232 bytes) and `trivy/fanal/fanal.db` |
| M5 | new named volume is `root:root` 0755: the Java scan fails (`mkdir /tmp/trivy/java-db: permission denied`); after `chown 64000:0` it passes |
| M6 | killed during the download: no `/tmp/trivy`, `/tmp/trivy-<n>/` stays with the partial `javadb.tar.gz` |

Facts 7-10 of the plan are confirmed. No defect of the cache directory: `TRIVY_CACHE_DIR` is applied and the default
directory is writable for UID 64000 (AC5).