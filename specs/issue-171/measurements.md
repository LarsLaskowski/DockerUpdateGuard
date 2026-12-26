# Measurements: issue #171

## M1: Trivy v0.76.2 against local stand-ins (2026-12-26)

Trivy from the official release `trivy_0.76.2_Linux-64bit.tar.gz`, checked with `sha256sum -c` against the release's
checksum file (`OK`), one-time leave of the Product Manager. Command: `python3 -I m1.py <trivy>` (script in the
session scratchpad): a private registry stand-in on `127.0.0.1:5001` serving a small image with `app/demo.jar`, a
Java DB host stand-in on `localhost:5002` that answers 401 with a Bearer challenge, both logging `Authorization`.
Per case: `trivy image --format cyclonedx --image-src remote 127.0.0.1:5001/team/demo:1` with
`TRIVY_JAVA_DB_REPOSITORY=localhost:5002/aquasecurity/trivy-java-db:1`. Every case exits 1: the Java DB stand-in
serves no database, or the registry refuses.

| Case | Private registry got | Java DB host got | Error output |
| ---- | -------------------- | ---------------- | ------------ |
| (a) Basic, `DOCKER_CONFIG`, password `p,a:s s#1` | Basic; image pulled, layer analyzed | 2 requests, no `Authorization` | no password, no `auth` value, no user name |
| (b) Basic, `DOCKER_CONFIG`, wrong password | Basic, refused | no request | no password, no `auth` value, no user name |
| (c) control, `TRIVY_USERNAME`/`TRIVY_PASSWORD`, right password | Basic; image pulled | 4 requests, **Basic** | no password |
| (d) Bearer challenge with token address, `DOCKER_CONFIG`, right password | Basic at the token address, then Bearer | 2 requests, no `Authorization` | no password, no `auth` value, no user name |
| (e) Bearer, wrong password, token address answers `account <user> rejected` | Basic, refused | no request | **contains the user name** |

(e), last line, quoted:

```
* remote error: GET http://127.0.0.1:5001/token?scope=repository%3Ateam%2Fdemo%3Apull&service=r: UNAUTHORIZED: account svc-m1user rejected
```

Result: fact 6 is confirmed by (a), (c) and (d). (e) confirms the Devil's Advocate's major objection: text a registry
chooses reaches Trivy's error output, and can name the account.
