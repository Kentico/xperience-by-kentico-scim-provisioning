# Slice 2 – Mock IdP and Aspire wiring

A local stand-in for Okta and Entra (PLAN D18, D19). It holds an IdP-side directory in a JSON file and pushes SCIM requests to a configured SCIM base URL the way each vendor does. The SCIM server (slice 3) is not ready while this slice runs: build against the RFCs and the source plan, not against server code.

## Location and ownership

- New project `examples/MockIdp/MockIdp.csproj` (net10.0 web, minimal API, no third-party packages; if one is unavoidable, versions go in `Directory.Packages.props` and lock files are restored with `--force-evaluate`).
- Add it to `Kentico.Xperience.Labs.ScimProvisioning.slnx` under `/examples/`.
- `examples/AppHost/AppHost.cs` (+ its lock file if needed).
- `examples/MockIdp/App_Data/` gitignored (add to `.gitignore`).
- `tests/e2e/shared/config.ts` and `tests/e2e/playwright.config.ts`: only the MockIdp URL export and a second `webServer` entry (D19). Nothing else in `tests/e2e`.
- Do not run DancingGoat or edit `src/` (slice 1 is editing it concurrently). Build only `examples/MockIdp` and `examples/AppHost`.

## Behavior

**Directory (file storage)**: `App_Data/mockidp.json` (path configurable). Users: IdP id, userName, givenName, familyName, email, active, assigned (to the app), plus the SCIM `id` returned by the service provider once provisioned. Groups: IdP id, displayName, members (IdP user ids), pushed flag, SCIM `id`. Config: SCIM base URL, bearer token, profile (`okta` | `entra`), Entra flag `aadOptscim062020` on/off. Writes are serialized (lock) and atomic (write temp + replace).

**Profiles** (source plan "Okta and Entra compatibility"):

| Event | Okta profile | Entra profile |
| --- | --- | --- |
| Assign user | `GET /Users?filter=userName eq "x"`; if none `POST /Users` (body includes `password`); if found, link | same GET; `POST /Users` without password |
| Profile change | `GET /Users/{id}` then `PUT /Users/{id}` built from that GET response with changes applied | `PATCH` with Entra style: `"op":"Replace"`, pathless value with dotted names (`name.givenName`) |
| Unassign / deactivate | `PUT` with `active:false` (from GET) | `PATCH` `{"op":"Replace","path":"active","value":"False"}` (string) |
| Reactivate | `PUT` `active:true` | `PATCH` `"True"` |
| Delete user | never sends DELETE (just deactivates) | `DELETE /Users/{id}` (hard delete) |
| Push group | `GET /Groups?filter=displayName eq "x"`, `POST /Groups` | same, reads with `excludedAttributes=members` |
| Members add/remove | `PUT /Groups/{id}` with full member list | `PATCH` add `members`; remove as `{"op":"Remove","path":"members","value":[{"value":"id"}]}` |
| Rename group | `PUT` | `PATCH` replace `displayName` |
| Delete group | `DELETE /Groups/{id}` | `DELETE /Groups/{id}` |

When the Entra flag `aadOptscim062020` is on, append `?aadOptscim062020` to every URL and send spec-style PATCH (lowercase ops, boolean `active`, `members[value eq "id"]` removals). Off by default (quirks mode).

**Control API** (JSON, under `/api`; this is what e2e tests drive):

- `GET/PUT /api/config` – base URL, token, profile, flag.
- `GET/POST /api/users`, `GET/PUT/DELETE /api/users/{id}`; `POST /api/users/{id}/assign`, `/unassign`, `/deactivate`, `/reactivate`. Profile changes via `PUT` trigger a SCIM update for assigned users.
- `GET/POST /api/groups`, `PUT/DELETE /api/groups/{id}`; `POST /api/groups/{id}/push`, `POST /api/groups/{id}/members/{userId}`, `DELETE /api/groups/{id}/members/{userId}`.
- `POST /api/sync` – re-send current state for all assigned users and pushed groups (Entra cycle analog).
- `POST /api/reset` – clear directory (keep config).
- `GET /api/log?take=n`, `DELETE /api/log` – SCIM exchange log: time, method, URL, request body, response status, response body, duration. Bodies may contain the token only in headers, never log the `Authorization` header value.

Each action returns the IdP object plus the SCIM exchanges it caused (status codes), so a test can assert both sides. A failed SCIM call is returned as data (status + body), not as a 500 from the control API.

**HTML page** at `/`: one plain page (no build step) showing config, users, groups, recent log, with buttons for the actions above. Keep it small.

**Config sources**: `MockIdp__ScimBaseUrl`, `MockIdp__Token`, `MockIdp__Profile` env/appsettings seed the stored config when the file has none. Fixed launch port **44231** (`Properties/launchSettings.json`, profile `MockIdp`, HTTP).

## Aspire

- `builder.AddProject`/`AddDotnetProject("mockidp", ...)` for `examples/MockIdp`, with env `MockIdp__ScimBaseUrl` = DancingGoat http endpoint + `/scim/v2`. Show its URL in the dashboard ("Mock IdP").
- Keep existing resources unchanged.

## Playwright

- `tests/e2e/shared/config.ts`: export `mockIdpBaseUrl` (env `MOCK_IDP_BASE_URL`, default `http://localhost:44231`).
- `tests/e2e/playwright.config.ts`: `webServer` becomes an array: existing DancingGoat entry + MockIdp (`dotnet run --project <path>`, url `${mockIdpBaseUrl}/health`, `reuseExistingServer: !isCi`). Add `/health` endpoint to MockIdp.
- Run `npm run format`, `npm run lint`, `npm run typecheck` in `tests/e2e`.

## Done when

- `dotnet build examples/MockIdp` and `dotnet build examples/AppHost` pass; lock files committed-ready (`dotnet restore --force-evaluate` where needed).
- MockIdp runs standalone; verify its control API and SCIM request shapes against a throwaway local echo endpoint (e.g. a `--echo` mode or a test route inside MockIdp that records requests) and record example request bodies for both profiles at the end of this file (`## Verified request examples`).

## Verified request examples

Captured 2026-11-24 from MockIdp's echo server (`/echo/scim/v2`, `GET /echo/requests`), driven through the control API. Ids shortened to `<alice>`, `<bob>`, `<group>`; `meta` timestamps omitted. Every request carries `Authorization: Bearer <token>`, `Accept: application/scim+json`, `User-Agent: MockIdp/1.0 (<profile>)`. Body `Content-Type`: Okta `application/scim+json; charset=utf-8`, Entra `application/scim+json`. Absent attributes are sent as JSON `null` (RFC 7643: same as unassigned), e.g. `"familyName":null`.

### Okta

Assign (no match → create):

```
GET  /Users?filter=userName%20eq%20%22alice%40example.com%22&startIndex=1&count=100
POST /Users
{"schemas":["urn:ietf:params:scim:schemas:core:2.0:User"],"userName":"alice@example.com","name":{"givenName":"Alice","familyName":"Smith"},"emails":[{"primary":true,"value":"alice@example.com","type":"work"}],"displayName":"Alice Smith","locale":"en-US","externalId":"<idp id>","groups":[],"password":"5tpuyg4h","active":true}
```

Assign when the userName already exists: `GET ?filter` (match) → `GET /Users/{id}` → `PUT` (link + push profile).

Profile change, deactivate (`active:false`), reactivate (`active:true`), unassign, delete in IdP: always `GET /Users/<alice>` then `PUT` of that response with the changes applied (`meta`, `id`, unknown attributes kept):

```
PUT /Users/<alice>
{"schemas":["urn:ietf:params:scim:schemas:core:2.0:User"],"userName":"alice@example.com","name":{"givenName":"Alicia","familyName":"Smith"},"emails":[{"primary":true,"value":"alicia@example.com","type":"work"}],"displayName":"Alicia Smith","locale":"en-US","externalId":"<idp id>","groups":[],"active":false,"id":"<alice>","meta":{"resourceType":"User","created":"…","lastModified":"…","location":"…/Users/<alice>"}}
```

No user DELETE is ever sent. Groups:

```
GET  /Groups?filter=displayName%20eq%20%22Editors%22&startIndex=1&count=100
POST /Groups  {"schemas":["urn:ietf:params:scim:schemas:core:2.0:Group"],"displayName":"Editors","members":[{"value":"<alice>","display":"alice@example.com"}]}
PUT  /Groups/<group>  {"schemas":["urn:ietf:params:scim:schemas:core:2.0:Group"],"id":"<group>","displayName":"Content editors","members":[{"value":"<bob>","display":"bob@example.com"}]}
DELETE /Groups/<group>
```

(member add, member remove, and rename are each one full `PUT`; members = assigned, provisioned users only.)

### Entra, quirks mode (default, `aadOptscim062020` off)

```
GET  /Users?filter=userName+eq+%22alice%40example.com%22
POST /Users
{"schemas":["urn:ietf:params:scim:schemas:core:2.0:User","urn:ietf:params:scim:schemas:extension:enterprise:2.0:User"],"externalId":"<idp id>","userName":"alice@example.com","active":true,"displayName":"Alice Smith","emails":[{"primary":true,"type":"work","value":"alice@example.com"}],"meta":{"resourceType":"User"},"name":{"formatted":"Alice Smith","familyName":"Smith","givenName":"Alice"},"roles":[]}

PATCH /Users/<alice>   (profile change)
{"schemas":["urn:ietf:params:scim:api:messages:2.0:PatchOp"],"Operations":[{"op":"Replace","value":{"displayName":"Alicia Smith","name.givenName":"Alicia"}},{"op":"Replace","path":"emails[type eq \"work\"].value","value":"alicia@example.com"}]}

PATCH /Users/<bob>     (value set where there was none → Add)
{"schemas":[…PatchOp],"Operations":[{"op":"Replace","value":{"displayName":"Bob Jones"}},{"op":"Add","value":{"name.familyName":"Jones"}}]}

PATCH /Users/<alice>   (deactivate / unassign; reactivate sends "True")
{"schemas":[…PatchOp],"Operations":[{"op":"Replace","path":"active","value":"False"}]}

DELETE /Users/<alice>  (hard delete in IdP)

GET  /Groups?excludedAttributes=members&filter=displayName+eq+%22Editors%22
POST /Groups
{"schemas":["urn:ietf:params:scim:schemas:core:2.0:Group","http://schemas.microsoft.com/2006/11/ResourceManagement/ADSCIM/2.0/Group"],"externalId":"<idp id>","displayName":"Editors","meta":{"resourceType":"Group"}}
PATCH /Groups/<group>  {"schemas":[…PatchOp],"Operations":[{"op":"Add","path":"members","value":[{"value":"<alice>"}]}]}
PATCH /Groups/<group>  {"schemas":[…PatchOp],"Operations":[{"op":"Remove","path":"members","value":[{"value":"<alice>"}]}]}
PATCH /Groups/<group>  {"schemas":[…PatchOp],"Operations":[{"op":"Replace","path":"displayName","value":"Content editors"}]}
DELETE /Groups/<group>
```

Sync (`POST /api/sync`) per assigned user: `GET ?filter=userName eq …`, then `PATCH` only what differs from the returned resource (nothing sent when equal); per pushed group: `GET ?excludedAttributes=members&filter=…`, then `PATCH` add of current members.

### Entra, `aadOptscim062020` on

`?aadOptscim062020` on every URL (`/Users?filter=userName+eq+%22alice%40example.com%22&aadOptscim062020`, `/Users/<alice>?aadOptscim062020`); POST bodies unchanged; PATCH spec-style:

```
{"Operations":[{"op":"replace","path":"displayName","value":"Alicia Smith"},{"op":"replace","path":"name.givenName","value":"Alicia"},{"op":"replace","path":"emails[type eq \"work\"].value","value":"alicia@example.com"}]}
{"Operations":[{"op":"replace","path":"displayName","value":"Bob Jones"},{"op":"add","path":"name.familyName","value":"Jones"}]}
{"Operations":[{"op":"replace","path":"active","value":false}]}
{"Operations":[{"op":"add","path":"members","value":[{"value":"<alice>"}]}]}
{"Operations":[{"op":"remove","path":"members[value eq \"<alice>\"]"}]}
{"Operations":[{"op":"replace","path":"displayName","value":"Content editors"}]}
```

(`schemas` = `["urn:ietf:params:scim:api:messages:2.0:PatchOp"]` in all.)
