# Slice 3 – Xperience integration and `/scim/v2` endpoints

Connects slice 1's protocol layer to Xperience: storage, installer, bearer auth, settings, user/group provisioning, endpoints, request log. After this slice an IdP (the slice 2 MockIdp) can run the full lifecycle against DancingGoat. Read `implementation-spec-1.md` `## API summary` first.

## Location and ownership

- Core project: `src/Kentico.Xperience.Labs.ScimProvisioning/` folders `Data/`, `Installation/`, `Auth/`, `Settings/`, `Provisioning/`, `Endpoints/`, plus `ScimProvisioningServiceCollectionExtensions.cs` and the project file. Small fixes to `Protocol/`/`Normalization/` are allowed when a bug blocks you; keep their tests passing.
- `.Admin` project: only if D16 needs an implementation there (security stamp). Don't build admin UI (slice 4).
- `tests/Kentico.Xperience.Labs.ScimProvisioning.Tests/`: unit tests for logic you can test without a database (token format/hashing, role recompute rules, settings defaults, mapping).
- DancingGoat: `Program.cs` (D2 calls), `appsettings.json` (`KenticoLabsScimProvisioning` defaults section), `appsettings.Development.json` (`RequireHttps: false`), and the overlay note in `.claude/skills/update-xperience/references/dancinggoat-overlay.md`.
- `App_Data/CIRepository`: changes only through the running site / management MCP (AGENTS.md).

## Steps

1. **Run DancingGoat** with Aspire (`aspire run` from `examples/AppHost`, see AGENTS.md; or `dotnet run --project examples/DancingGoat`). The `xperience-management-mcp` server is available when it runs (port 44221).
2. **Schema via management MCP** (PLAN D5): create module `KenticoLabs.ScimProvisioning` (display name "SCIM Provisioning (Labs)") and its classes with the MCP tools (`create_module`, `create_module_class`, `create_module_class_column`, ...). Table names `KenticoLabs_Scim*`. Columns:
   - `ScimGroup`: `ScimGroupID` (PK), `ScimGroupGuid` (guid, unique; the SCIM id), `ScimGroupDisplayName` (text 450), `ScimGroupExternalId` (text 255, nullable), `ScimGroupRoleID` (int, nullable), `ScimGroupCreated`, `ScimGroupLastModified` (datetime).
   - `ScimGroupMember`: `ScimGroupMemberID` (PK), `ScimGroupMemberGroupID` (int), `ScimGroupMemberUserID` (int). Unique on the pair.
   - `ScimToken`: `ScimTokenID`, `ScimTokenGuid`, `ScimTokenName` (200), `ScimTokenPrefix` (16), `ScimTokenHash` (text 100), `ScimTokenCreated`, `ScimTokenExpiresAt` (nullable), `ScimTokenLastUsedAt` (nullable), `ScimTokenRevoked` (bool).
   - `ScimRequestLog`: `ScimRequestLogID`, `ScimRequestLogTime`, `ScimRequestLogMethod` (10), `ScimRequestLogPath` (450), `ScimRequestLogStatus` (int), `ScimRequestLogResourceType` (20, nullable), `ScimRequestLogResourceId` (100, nullable), `ScimRequestLogOutcome` (text 450), `ScimRequestLogTokenPrefix` (16, nullable). No bodies.
   - `ScimSettings`: `ScimSettingsID`, `ScimSettingsMode` (text 30), `ScimSettingsAllowAdministratorRoleMapping` (bool), `ScimSettingsAdoptionExclusions` (long text, nullable), `ScimSettingsLogRetentionDays` (int), `ScimSettingsRateLimitPerMinute` (int), `ScimSettingsLastModified`.
   - `CMS_User` custom columns on class `CMS.User`: `UserScimExternalId` (text 255, nullable), `UserScimManaged` (bool, default false). If the MCP can't add fields to a system class, do it in the installer only.
   If the MCP lacks a needed capability, fall back to the installer for that part and note it.
3. **Generate Info/Provider classes** with Xperience code generation (`dotnet run --project examples/DancingGoat -- --kxp-codegen --type "Classes" --location "<core project>/Data/{ClassName}" --include "KenticoLabs.*"` or equivalent; see Kentico docs via the kentico-docs MCP). Move them to namespace `Kentico.Xperience.Labs.ScimProvisioning.Data`. Set `ContinuousIntegrationSettings.Enabled = false` on every SCIM object type (D6); set parent/foreign-key dependencies sensibly (member → group parent, member user dependency to `cms.user`, group role dependency to `cms.role` with ObjectDependencyEnum.NotRequired so deleting a role clears the mapping instead of failing).
4. **Installer** (`Installation/`): module `OnInit` → ensure the module, the five classes and the two `CMS_User` columns exist with the same definitions; create only what's missing; merge into the existing `CMS.User` form definition so customer custom fields stay (source plan "Installing and removing the custom columns"). Must be a no-op on DancingGoat after step 2.
5. **Settings** (`Settings/`): options class bound from `KenticoLabsScimProvisioning` config section (D9, D12) + DB row; `IScimSettingsService` with short cache (D10).
6. **Auth** (`Auth/`): `ScimTokenService` (create returns plaintext once, D11; validate by prefix + constant-time hash compare; revoke; `LastUsedAt` throttled), authentication handler for scheme `ScimBearer`, authorization policy, HTTPS check (D9), per-token rate limiter (D10). SCIM routes must not be affected by the admin cookie auth or antiforgery, and admin/site auth must not be affected by the SCIM scheme (don't change default schemes).
7. **Provisioning** (`Provisioning/`): `ScimUserService`, `ScimGroupService` per source plan "Data model mapping", "Provisioning lifecycle" and PLAN D7, D14, D15, D16. Users: id = `UserGUID`, only `UserScimManaged` users addressable; create sets `UserEnabled`, `UserIsExternal`, `UserAdministrationAccess`, `UserScimManaged`; email from primary email or first `work`; `PUT` handles `active` (Okta); `password` ignored; deactivation → disable + security stamp; DELETE deletes the user and memberships; `groups` attribute computed. Groups: auto-link by role code name only for unmapped groups and never to Administrator unless allowed; unmapped groups accepted; membership → role recompute (D14). Each write in a `CMSTransactionScope`. Last administrator rule (D15).
8. **Endpoints** (`Endpoints/`): `MapScimProvisioning()` route group `/scim/v2` per source plan "Endpoints and operations" and "Endpoint mapping" sketch; `{id:guid}` routes; accept `application/scim+json` and `application/json`; respond `application/scim+json`; ignore unknown query parameters (`aadOptscim062020`); `/Me` → 501; `Location` header on 201; exception filter → SCIM Error; request log filter (D13, no bodies, no token); Groups 404 in lifecycle-only mode (D8). Discovery endpoints use slice 1 builders.
9. **DancingGoat**: register (D2), defaults in `appsettings.json`, `RequireHttps: false` in Development. Record the overlay change.

## Verification (required)

With DancingGoat running and a token created by a temporary means (unit-level call or a throwaway dev endpoint you remove afterwards; the admin UI comes in slice 4), run a smoke script (PowerShell, kept at `tests/scim-smoke/Invoke-ScimSmoke.ps1` for later reuse) using `Invoke-RestMethod`/`curl` that covers: discovery, 401 without/with bad token, create user, GET filter, PATCH active false (Entra string style) → user disabled in DB, PUT with active true, group create (matching role code name → mapped; non-matching → unmapped), add/remove members → role assigned/removed, rename group keeps mapping, DELETE user → 404, last-administrator protection, invalid filter → 400 invalidFilter. Also run MockIdp (`examples/MockIdp`, see spec 2) against `http://localhost:44221/scim/v2` in both profiles for assign → update → deactivate → reactivate → group push → membership → delete. Clean up test users/groups afterwards so the CI repository doesn't keep them (check `git status examples/DancingGoat/App_Data/CIRepository`; revert test-user `cms.user` files and other test-data files, keep schema files).

## Done when

- Solution builds; unit tests pass; `dotnet format --no-restore` clean.
- Smoke script and MockIdp runs pass; results summarized at the end of this file (`## Verification results`).
- Leave DancingGoat stopped or tell the orchestrator how it was left running.

## Verification results

Run 2026-11-24 against DancingGoat (`dotnet run --project examples/DancingGoat`, port 44221, Development: `RequireHttps: false`) and MockIdp (`--urls http://localhost:44231`). Token: one-off script outside the repository that inserts a `KenticoLabs_ScimToken` row (same format and SHA-256 hash as `ScimTokenFormat`); the row was deleted afterwards. No token helper ships in the library.

### Build, tests, format

- Solution builds without warnings (incl. Sonar, full rebuild). `dotnet format --no-restore --verify-no-changes` clean.
- Unit tests: 285 pass (235 slice 1 + 50 new: token format/hash, settings defaults/parsing/adoption rules, role rule D14, user/group mapping incl. Entra PATCH and Okta PUT round trips, DI registration).

### Schema

- Through the management MCP: module `KenticoLabs.ScimProvisioning` ("SCIM Provisioning (Labs)"), the five classes with the spec's columns, code generation settings (token: display name column instead of code name), `UserScimExternalId` / `UserScimManaged` on `cms.user`.
- Info classes generated with `--kxp-codegen --type Classes --include "KenticoLabs.*" --namespace Kentico.Xperience.Labs.ScimProvisioning.Data`; configuration (CI off, request log without event logging/cache touches) in partial classes, so regeneration keeps it.
- MCP gaps: (1) a reference column can only point to an object type that already has generated code, so `ScimGroupMember` was created after `ScimGroupInfo` was compiled; (2) a failed `create_module_class` (that 422) left an orphan table and a cached class name (409 until restart); the class was later created with table `..._1`, then deleted, the empty orphan table dropped, and the class recreated through the MCP; (3) indexes and CI settings cannot be set: the installer adds the indexes (unique group GUID, unique member pair, member user, token prefix, log time), partial classes disable CI.
- `--kxp-ci-store` serialized the module, the five classes, and the `cms.user` changes (system table, user alternative forms, `UserScimManaged` in the three user files). CI auto-serialization did not write files on MCP/API changes in this environment. The store rewrote ~2100 unchanged files with CRLF; those were normalized back (no content change). Unrelated `licensereporter.xml` timestamp change reverted.
- Installer, on a copy of the database with the SCIM schema removed (`scim-installer-test`, since dropped): created the module, five classes with tables, the two `CMS_User` columns (merged into the existing definition), and the indexes; the second start logged nothing (no-op). On DancingGoat it is a no-op for module/classes/columns (only the indexes were added).

### Smoke script (`tests/scim-smoke/Invoke-ScimSmoke.ps1`): 65 checks pass

Discovery (ServiceProviderConfig content type, ResourceTypes with Group, Schemas); 401 without token (+ `WWW-Authenticate: Bearer`, SCIM body) and with bad token; create user 201 + `Location` (DB: managed, external, admin access, enabled); duplicate userName 409 `uniqueness`; filter by userName (case-insensitive) and by externalId with `aadOptscim062020`; Entra profile PATCH; PATCH `active:"False"` → disabled in DB, security stamp changed; Okta PUT `active:true` → enabled; group named like role code name → mapped, other group → unmapped (membership grants nothing); `excludedAttributes=members`; add member → role, Entra removal → role removed; rename keeps mapping; Okta group PUT re-adds → role; `co` filter 400 `invalidFilter`; `/Me` 501; unknown endpoint/user 404; bad JSON 400; PATCH `groups` 400 `mutability`; last enabled administrator: disable and delete → 400 `mutability`; built-in `administrator` not adopted (409); unmanaged user hidden from GET filter, POST adopts it with the same `UserGUID`; group delete removes the role; DELETE user 204 then 404.

Separately (scratchpad script): lifecycle-only mode via settings row → `/Groups` 404 SCIM error, `/ResourceTypes` only User; rate limit 5/min → 4th request 429 with `Retry-After: 60`, logged. `RequireHttps: true` over HTTP → 403 SCIM error.

### MockIdp (`tests/scim-smoke/Invoke-MockIdpSmoke.ps1`): okta 32/32, entra 32/32, entra with `aadOptscim062020` 32/32

Each profile: assign (GET filter + POST) → profile update (Okta GET+PUT, Entra PATCH incl. `Add` for a missing value) → deactivate → reactivate → group push (mapped by role code name) → add/remove members (roles follow) → rename (mapping kept) → `/api/sync` (Entra sends no user PATCH: GET returns what it stored) → delete user in IdP (Okta: PUT `active:false`, user disabled; Entra: DELETE, user gone) → delete group (role removed) → unassign (disabled). Users left by Okta deleted over SCIM.

### Cleanup

No managed users, SCIM groups, tokens, log rows, or settings rows remain; MockIdp reset. `git status` of the CI repository shows only the schema files listed above. DancingGoat and MockIdp stopped.

### Deviations

- D16: deactivation and role removal set `UserInfo.UserSecurityStamp` to a new random value in the same transaction instead of calling `AdminUserManager.UpdateSecurityStampAsync` (async Identity call inside a `CMSTransactionScope`); the admin security stamp validator compares the same column. Not verified with a live admin session.
- Writes run in `CMSActionContext { UseGlobalAdminContext = true }`: `UserInfoProvider.Set` otherwise rejects changes to users with administration access by the anonymous request user.
- D10: rate limiting uses `System.Threading.RateLimiting` in the SCIM endpoint filter, not the ASP.NET Core middleware, so hosts need no `UseRateLimiter()` (D2 calls only).
- Xperience requires a valid, unique email for administration users: duplicate email → 409 `uniqueness`, invalid → 400 `invalidValue`; an adopted non-external user keeps its email when the IdP sends none.
- `POST /Groups` with an existing displayName → 409 `uniqueness`. Member values that are not managed users are ignored. Renaming an unmapped group runs name matching again (mapped groups never change role).
- Installer errors are logged, not thrown, so the application starts.
- Kentico's CLI parser rejects `--urls` for DancingGoat; use `ASPNETCORE_URLS`.

### Not verified

Live admin session ending after a stamp change; settings cache across web farm instances (30 s per instance); real Okta/Entra; Kentico SaaS.
