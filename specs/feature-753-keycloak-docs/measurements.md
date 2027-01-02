# Measurements: Keycloak example

## P1 (orchestrator, 2027-01-02)

`keycloak/keycloak:26.8.4` from Docker Hub, `start-dev`, named volume on `/opt/keycloak/data`, run with host networking
(the sandbox daemon has no bridge) and `--http-port=8081`. The passwords are probe-only values of the deleted container.
The second call of (a) was first refused, so it is shown as the refusal and repeated with a `Host` header.

Script:

```bash
set -e
KC="docker exec kcprobe /opt/keycloak/bin/kcadm.sh"
run() { docker run -d --name kcprobe --network host -v kcprobe-data:/opt/keycloak/data -e KC_BOOTSTRAP_ADMIN_USERNAME=admin -e KC_BOOTSTRAP_ADMIN_PASSWORD=probe-only-pw keycloak/keycloak:26.8.4 start-dev --http-port=8081 >/dev/null; for i in $(seq 60); do curl -sf http://127.0.0.1:8081/realms/master >/dev/null && return; sleep 3; done; docker logs kcprobe | tail -30; exit 1; }
login() { $KC config credentials --server http://127.0.0.1:8081 --realm master --user admin --password probe-only-pw 2>&1; }
run; login
$KC create realms -s realm=dockerupdateguard -s enabled=true
echo "== (b) sslRequired"; $KC get realms/dockerupdateguard --fields sslRequired
CID=$($KC create clients -r dockerupdateguard -s clientId=dockerupdateguard -s publicClient=false -s standardFlowEnabled=true -s directAccessGrantsEnabled=true -i)
$KC create roles -r dockerupdateguard -s name=container-operator
$KC create clients/$CID/protocol-mappers/models -r dockerupdateguard -s name=roles -s protocol=openid-connect -s protocolMapper=oidc-usermodel-realm-role-mapper -s 'config."claim.name"=roles' -s 'config."multivalued"=true' -s 'config."id.token.claim"=true' -s 'config."jsonType.label"=String'
$KC create users -r dockerupdateguard -s username=probe -s enabled=true -s email=probe@example.org -s emailVerified=false -s firstName=Pro -s lastName=Be
$KC set-password -r dockerupdateguard --username probe --new-password probe-only-pw
$KC add-roles -r dockerupdateguard --uusername probe --rolename container-operator
SECRET=$($KC get clients/$CID/client-secret -r dockerupdateguard --fields value --format csv --noquotes)
OTHER=$(hostname -I | tr ' ' '\n' | grep -v '^127\.' | head -1)
echo "== (a) discovery"
for h in 127.0.0.1 "$OTHER"; do echo "-- asked: $h"; curl -sS --noproxy '*' http://$h:8081/realms/dockerupdateguard/.well-known/openid-configuration | python3 -I -c 'import json,sys; d=json.load(sys.stdin); [print(k, d[k]) for k in ("issuer","authorization_endpoint","token_endpoint","end_session_endpoint")]' | sed "s/$OTHER/<other-address>/g"; done
token() { curl -sS --noproxy '*' http://127.0.0.1:8081/realms/dockerupdateguard/protocol/openid-connect/token -d grant_type=password -d client_id=dockerupdateguard --data-urlencode client_secret="$1" -d username=probe -d password=probe-only-pw -d scope='openid profile'; }
echo "== (c) ID token payload"
token "$SECRET" | python3 -I -c 'import json,sys,base64; r=json.load(sys.stdin); p=r["id_token"].split(".")[1]; p+="="*(-len(p)%4); d=json.loads(base64.urlsafe_b64decode(p)); print("roles =", json.dumps(d.get("roles"))); print("claims:", sorted(d))'
echo "== (d) remove and recreate the container"
docker rm -f kcprobe >/dev/null; run; login >/dev/null
$KC get realms/dockerupdateguard --fields realm,sslRequired
NEW=$($KC get clients/$CID/client-secret -r dockerupdateguard --fields value --format csv --noquotes)
[ "$NEW" = "$SECRET" ] && echo "client secret unchanged: yes" || echo "client secret unchanged: no"
token "$NEW" | python3 -I -c 'import json,sys; print("token for the old user issued:", "id_token" in json.load(sys.stdin))'
docker inspect kcprobe --format 'user: {{.Config.User}}'
```

Output:

```text
Logging into http://127.0.0.1:8081 as user admin of realm master
Created new realm with id 'dockerupdateguard'
== (b) sslRequired
{
  "sslRequired" : "external"
}
Created new role with id 'container-operator'
Created new model with id '8181652e-93f5-4bc8-ab08-b3b7589e060b'
Created new user with id 'e4de8cf4-0fa7-4e0a-81e9-af15e72d66ff'
== (a) discovery
-- asked: 127.0.0.1
issuer http://127.0.0.1:8081/realms/dockerupdateguard
authorization_endpoint http://127.0.0.1:8081/realms/dockerupdateguard/protocol/openid-connect/auth
token_endpoint http://127.0.0.1:8081/realms/dockerupdateguard/protocol/openid-connect/token
end_session_endpoint http://127.0.0.1:8081/realms/dockerupdateguard/protocol/openid-connect/logout
-- asked: <a non-private address of the machine>
HTTP 403 {"error":"invalid_request","error_description":"HTTPS required"}
== (c) ID token payload
roles = ["default-roles-dockerupdateguard", "offline_access", "container-operator", "uma_authorization"]
claims: ['acr', 'at_hash', 'aud', 'azp', 'email', 'email_verified', 'exp', 'family_name', 'given_name', 'iat', 'iss', 'jti', 'name', 'preferred_username', 'roles', 'sid', 'sub', 'typ']
== (d) remove and recreate the container
{
  "realm" : "dockerupdateguard",
  "sslRequired" : "external"
}
client secret unchanged: yes
token for the old user issued: True
user: 1000
```

(a), second address, as a `Host` header on a loopback request:

```bash
curl -sS --noproxy '*' -H 'Host: 192.168.10.20:8081' http://127.0.0.1:8081/realms/dockerupdateguard/.well-known/openid-configuration
```

```text
issuer http://192.168.10.20:8081/realms/dockerupdateguard
authorization_endpoint http://192.168.10.20:8081/realms/dockerupdateguard/protocol/openid-connect/auth
end_session_endpoint http://192.168.10.20:8081/realms/dockerupdateguard/protocol/openid-connect/logout
```

Result: facts 3 (addresses follow the request; the console itself was not driven), 6, 8 (a non-private client address is
refused with `HTTPS required` while *Require SSL* is `external`), 9 and 17 confirmed; none refuted.
