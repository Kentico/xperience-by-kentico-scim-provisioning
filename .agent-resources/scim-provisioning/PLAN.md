# SCIM Provisioning – plan

The source design is `source-plan.md` (export of the Claude Docs plan). This file records how it maps onto this repository, the decisions taken where the source left room, the component catalog, and an append-only slice log. Current state lives in `STATUS.md`.

## Scope of the first implementation

Everything in the source plan except:

- Real Okta / Entra tenants and vendor validators (Microsoft SCIM Validator, Okta Runscope tests). Replaced by a local mock IdP (`examples/MockIdp`) that sends Okta-style and Entra-style requests, including their known quirks.
- `WebApplicationFactory` integration tests against Xperience. Replaced by Playwright e2e tests (API + admin UI) against DancingGoat run locally.
- Kentico SaaS verification.

## Decisions (judgement calls where the source plan was open or did not fit the repo)

| # | Topic | Decision |
| --- | --- | --- |
| D1 | Package names | Keep the template's projects: `Kentico.Xperience.Labs.ScimProvisioning` (core: protocol, provisioning, auth, data, endpoints) and `Kentico.Xperience.Labs.ScimProvisioning.Admin` (admin UI). Source plan's `Kentico.Xperience.Labs.Scim.Admin` name is not used. Root namespace `Kentico.Xperience.Labs.ScimProvisioning`. |
| D2 | Public API | `builder.Services.AddScimProvisioning(builder.Configuration)` and `app.MapScimProvisioning()` (after `app.UseKentico()`). Source plan's `AddKenticoLabsScim`/`MapKenticoLabsScim` names are not used. The `.Admin` package needs no extra call. |
| D3 | Protocol layer | Pure .NET, no Xperience types, under `Protocol/` and `Normalization/` in the core project. Unit-tested on its own. System.Text.Json only; no third-party SCIM library. |
| D4 | Unit tests | NUnit (repo standard), not xUnit. |
| D5 | Data storage | Custom module `KenticoLabs.ScimProvisioning` with classes `KenticoLabs.ScimGroup`, `KenticoLabs.ScimGroupMember`, `KenticoLabs.ScimToken`, `KenticoLabs.ScimRequestLog`, `KenticoLabs.ScimSettings` (single row). Created in the DancingGoat database through the Xperience management MCP (user request), Info/Provider classes generated with Xperience code generation into the core project. Because NuGet customers' databases need the same schema, the core project also ships a module installer that creates the classes and the two `CMS_User` columns when missing (no-op where they exist, so DancingGoat is unaffected). Slice 6: module code name changed to `CMS.Labs.ScimProvisioning` (system module, Lucene pattern) so customers' `--kxp-codegen` skips the classes; class code names, object types, tables unchanged; installer renames the old module. DancingGoat runs in development mode; Info classes regenerated with `scripts/Update-ScimInfoClasses.ps1`. Slice 7 (template v1.1.2 "Custom object types"): classes `KenticoLabsScimProvisioning.Scim*` (tables `KenticoLabsScimProvisioning_Scim*`), module display name `Kentico Labs - SCIM Provisioning`, Info classes in `Classes/` with the root namespace, `ScimSchemaDefinition` is the schema source (installer creates classes in DancingGoat too, incl. code generation columns), `CMSDevelopmentMode` only as an environment variable for codegen, old-module rename removed (no released builds). |
| D6 | CI repository | Class definitions (module classes and the changed `cms.user` class) belong in `App_Data/CIRepository`. Runtime objects of the SCIM classes are environment data: set `ContinuousIntegrationSettings.Enabled = false` on their object types (tokens must never land in source control). Users created by tests are serialized as `cms.user`; tests must delete them, and stray test-user files are reverted before commit. |
| D7 | Adoption timing | Adopt an existing unmanaged user on `POST /Users` (matching `userName`, case-insensitive), not on `GET ?filter=`. GET stays side-effect free and returns only managed users. Result for the IdP is the same: the POST returns 201 with the existing `UserGUID`, no duplicate. Built-in `administrator` and users in the exclusion setting are never adopted (POST returns 409 `uniqueness`). |
| D8 | Mode switch at runtime | Mode is a DB setting, so `/Groups` routes are always mapped. In Lifecycle-only mode they return 404 SCIM Error (`detail`: groups disabled), and `/ResourceTypes` / `/Schemas` omit Group. |
| D9 | HTTPS | `ScimProvisioningOptions.RequireHttps` (default `true`). Non-HTTPS requests get 403 SCIM Error, no redirect. DancingGoat sets it `false` in `appsettings.Development.json` (HTTP on localhost). |
| D10 | Rate limit | Partitioned per token, fixed window per minute, limit from settings (default 600/min). 429 + `Retry-After`. Settings read through a short cache so admin changes apply without restart. |
| D11 | Unauthorized | 401 SCIM Error + `WWW-Authenticate: Bearer`. Token format `xpscim_<8-char prefix>_<secret>` (secret = 32 random bytes base64url). SHA-256 hash + prefix stored. `LastUsedAt` written at most once a minute. |
| D12 | Settings | Stored in `KenticoLabs.ScimSettings` (one row). `appsettings.json` section `KenticoLabsScimProvisioning` supplies defaults until an administrator saves. Fields: Mode (`LifecycleOnly`/`LifecycleAndRoles`, default `LifecycleAndRoles`), AllowAdministratorRoleMapping (false), AdoptionExclusions (newline-separated user names), LogRetentionDays (30), RateLimitPerMinute (600). |
| D13 | Request log retention | Cleanup of entries older than retention runs at most once an hour, triggered by log writes (no hosted service). |
| D14 | Role source of truth | For a user touched by a membership change: for every role mapped by at least one SCIM group, the user has it iff a mapped group they belong to grants it. Unmapped roles are never touched. Role removal updates the security stamp. |
| D15 | Last administrator | "Administrator" = enabled user with the built-in administrator role (confirm code name in the API). Disable, delete, or role removal that would leave none → 400 `scimType: mutability`. |
| D16 | Session end | `AdminUserManager.UpdateSecurityStampAsync` on deactivation and role removal. If that type is only in `Kentico.Xperience.Admin`, hide it behind an interface in core implemented in `.Admin`, or reference the admin package from core: the implementer decides; customers still make only the D2 calls. |
| D17 | Admin UI | One application "SCIM Provisioning (Labs)" in the built-in Configuration category (remove the template's custom category and `CustomTemplate` sample). Standard admin templates (listing, model edit) wherever they fit; a custom React template only where needed (Overview copy button, token shown once). Default access: Administrator role only (UI permissions). |
| D18 | Mock IdP | `examples/MockIdp`: ASP.NET Core minimal API, JSON file storage, acts as the SCIM client. Profiles `okta` and `entra` reproduce each vendor's methods and quirks (source plan "Okta and Entra compatibility"). Control API + a plain HTML page; logs every SCIM exchange. No third-party SCIM client library: they send only spec-correct requests, and the quirks need raw JSON control. |
| D19 | Orchestration | Aspire AppHost runs DancingGoat and MockIdp together. Playwright config adds MockIdp as a second `webServer` so `npm test` works without Aspire (CI too). |

## Component catalog

| Component | Location | Slice |
| --- | --- | --- |
| SCIM resource models, ListResponse, Error, PatchOp, JSON options | core `Protocol/` | 1 |
| Filter parser (`eq`, `and`; others → `invalidFilter`) | core `Protocol/Filtering/` | 1 |
| PATCH engine (add/replace/remove, path, value filters) | core `Protocol/Patch/` | 1 |
| `attributes` / `excludedAttributes` projection | core `Protocol/` | 1 |
| Discovery documents (ServiceProviderConfig, ResourceTypes, Schemas) | core `Protocol/Discovery/` | 1 |
| Request normalizers (Entra, Okta) | core `Normalization/` | 1 |
| Mock IdP | `examples/MockIdp` | 2 |
| Aspire wiring for MockIdp | `examples/AppHost` | 2 |
| Module + classes (MCP), generated Info/Provider classes, installer | core `Data/`, `Installation/` | 3 |
| Token service + bearer auth handler + rate limiting + HTTPS check | core `Auth/` | 3 |
| Settings service | core `Settings/` | 3 |
| User / group provisioning services (Xperience mapping) | core `Provisioning/` | 3 |
| `/scim/v2` endpoints, error filter, request log | core `Endpoints/` | 3 |
| Admin application (Overview, Tokens, Groups, Managed users, Activity, Settings) | `.Admin` | 4 |
| Admin UI e2e + README screenshots | `tests/e2e/admin`, `tests/e2e/screenshots` | 4 |
| SCIM lifecycle e2e (MockIdp → DancingGoat) | `tests/e2e/scim` | 5 |
| Usage guide, README | `docs/`, `README.md` | 5 |
| Info class regeneration script (dev mode, library path) | `scripts/Update-ScimInfoClasses.ps1` | 6 |

## Slice log (append-only)

- 2026-11-24 – Plan reviewed; decisions D1–D19 recorded; slices 1–5 specified.
- 2026-11-24 – Slice 1 (protocol layer) and slice 2 (MockIdp, Aspire, Playwright webServer) done in parallel.
- 2026-11-24 – Slice 3 done: schema via management MCP + codegen, installer for customer DBs, auth, settings, provisioning, endpoints. D16 implemented as a direct `UserSecurityStamp` write (live check moved to slice 5). Slice 4 to use `..\xperience-by-kentico-admin-design-components` for admin UI design (user request).
- 2026-11-24 – Slice 4 done: admin application (Overview and token dialog custom React, rest standard templates), permissions View/Update/Manage tokens, `ScimGroupService.MapRole` and `ScimUserService.StopManaging` added to core, design tokens copied scoped to `.ScimScope`, admin e2e and README screenshots.
- 2026-11-24 – Slice 6 done: module `CMS.Labs.ScimProvisioning` (system module; installer renames `KenticoLabs.ScimProvisioning`), `CMSDevelopmentMode` on in DancingGoat Development, `scripts/Update-ScimInfoClasses.ps1` regenerates Info classes into the core library (generator has no per-class path: `--location`/`--namespace`; dev mode drops `partial`, script restores it). Management MCP can no longer change SCIM classes (system module): use the Modules app in dev mode.
- 2026-11-24 – Orchestrator validation: build, 287 unit tests, format, lint, `npm test` 25/25 under Aspire; fixed token-dialog test timeout (5 s → 30 s). Nothing committed.
- 2026-11-24 – Slice 7 done: template update to v1.1.2 ("Custom object types"); classes renamed to `KenticoLabsScimProvisioning.*`, installer is the schema source, dev mode env-var only, permission `KenticoLabsScimProvisioning.ManageTokens`. See `implementation-spec-7.md`.
