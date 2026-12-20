# SCIM Provisioning – status

Last updated: 2026-11-24

| Slice | Spec | State |
| --- | --- | --- |
| 1 Protocol layer | `implementation-spec-1.md` | done; 235 unit tests pass (re-run by orchestrator). Deviations listed below |
| 2 Mock IdP + Aspire | `implementation-spec-2.md` | done (agent report); verified only against MockIdp's echo route, not yet against DancingGoat. Profile/config are global, so e2e runs profiles serially |
| 3 Xperience integration + endpoints | `implementation-spec-3.md` | done; smoke 65/65, MockIdp okta/entra/entra-flag 32/32 each (agent report); 285 unit tests + build re-run by orchestrator; CI repository diff schema-only |
| 4 Admin UI | `implementation-spec-4.md` | done (agent report): 6 pages, permissions View/Update/Manage tokens, `npm run test:admin` 6/6, screenshots `images/screenshots/admin-scim-*.png`. Deviations in spec 4 `## Results` |
| 5 SCIM e2e + docs | `implementation-spec-5.md` | done (agent report): `npm test` 25/25 (scim 15), scenario 12 proven (role removal needs the stamp write + zero interval; disabled users signed out by Xperience anyway), no src fixes, docs written |
| 6 System-module naming + codegen path | `implementation-spec-6.md` | done (agent report): module `CMS.Labs.ScimProvisioning` (classes/tables unchanged), installer renames old module, DancingGoat dev mode on, `scripts/Update-ScimInfoClasses.ps1` output identical to committed classes; 287 unit tests; `npm test` 25/25 with dev mode on and off; smoke 65 + MockIdp 64/32. Deviations in spec 6 `## Results` |
| 7 Template v1.1.2 custom object types | `implementation-spec-7.md` | done (orchestrator): classes `KenticoLabsScimProvisioning.Scim*`, display name `Kentico Labs - SCIM Provisioning`, `Classes/` + root namespace, installer is schema source (incl. codegen columns), dev mode env-var only, legacy rename removed, permission renamed; build, 287 unit tests, format, `npm test` 25/25 (dev mode off). Smoke scripts not run |

## Final validation (orchestrator, 2026-11-24)

- Xperience 32.0.2 (library minimum and DancingGoat). Solution build 0 errors (only NU1903 for `Microsoft.Bcl.Cryptography` 10.0.15 in AppHost, via Aspire); 310 unit tests pass; `dotnet format --verify-no-changes` clean; format/lint/typecheck pass in `tests/e2e` and admin `Client/`.
- `npm test` under `aspire run`: 25/25. Without Aspire, Overview fails because Development uses the admin client in Proxy mode (documented in `tests/e2e/README.md`), so not a bug.
- Fixed test flake: `openCreateTokenDialog` waited 5 s for the lazily loaded action component; cold start needs longer → 30 s. Seen in slices 5, 6 and the orchestrator run. Passed warm after the fix; cold start after the fix not re-run.
- CI repository: schema-only diff, no test data. Screenshots reviewed (7, match spec 4 page table).
- Nothing committed.

## Security review fixes (2026-11-24)

- Adoption: only SSO accounts (`UserIsExternal`) unless `KenticoLabsScimProvisioning:AdoptLocalAccounts` (config only, default off; on in DancingGoat Development/CI because the sample has no SSO). Local-password users never get their email changed.
- Parser: filter/path ≤ 512 chars, ≤ 3 `and`, no grouping parentheses (removes unbounded recursion).
- Requests: body ≤ 1 MB (413); PATCH ≤ 100 operations, ≤ 1000 items per `value`; multi-valued add merges via a value index (linear).
- Request log: 401/403/429 rows sampled once per client (IPv4, IPv6 /64, or token for 429) per minute, ≤ 10k keys; ILogger warning once per 15 min.
- Permissions: Manage tokens merged into Update (both were administrator-equivalent). Docs: Update is administrator access; group-name auto-mapping trusts the IdP admin.
- Token last-used: column-only `BulkUpdate` guarded by `Revoked = 0` (`Set` writes all columns and could undo a concurrent revoke).
- Docs: forwarded headers behind TLS-terminating proxies; which changes rotate the security stamp.
- Accepted: last-admin guard race (recoverable through the IdP or the built-in `administrator`), Tier 4 items, Pkcs advisory gone (Xperience 32.0.2 brings 10.0.15; pin removed). Template items (action SHA pins, DancingGoat `min-release-age`, `--allow-scripts No` in `Update-Xperience.ps1`) passed to the template.
- Not run: e2e suite (adoption tests rely on the Development/CI config).

## Slice 2 notes

- Profile/config global in MockIdp → profile variants run serially.

## Slice 6 deviations (accepted pending review; slice 7 superseded the dev-mode setting, permission name, and schema workflow)

- No per-class code generation path exists in Xperience 31.10 (generator `--location` only; per-class `NameSpace` is not settable via MCP or admin, and the admin Code tab drops it on save). Path and namespace come from `scripts/Update-ScimInfoClasses.ps1`.
- Codegen in dev mode writes non-partial classes; the script restores `partial`.
- Permission `KenticoLabs.ScimProvisioning.ManageTokens` kept (UI permission names are independent of the module code name).
- Management MCP treats the module as system: SCIM classes can't be changed through it any more (Modules app in dev mode instead).

## Slice 1 deviations (accepted)

- `ScimException` public (Sonar S3871); rest internal.
- Normalizers also drop: PATCH ops on read-only User `displayName` (Entra default mapping), unsupported core attributes (`title`, `phoneNumbers`, ...), `password`, extension URNs.
- `add` with an unmatched value filter creates the value from the filter's `eq` terms (Entra `emails[type eq "work"].value`).
- `members.value` compared case-insensitively (GUIDs).
- Group PATCH needs the full current member list as input.
- `emails[type eq "work" and value eq "x"]` flattens to two independent terms.

## Slice 3 deviations (accepted)

- D16: security stamp written directly to `UserInfo.UserSecurityStamp` in the write transaction, not `AdminUserManager.UpdateSecurityStampAsync`. Live session end must be checked (slice 5 scenario 12).
- Writes run in `CMSActionContext { UseGlobalAdminContext = true }` (no signed-in user on SCIM requests).
- Rate limiting runs in the SCIM endpoint filter; hosts need no `UseRateLimiter()`.
- Duplicate email → 409, invalid email → 400 (Xperience admin user rule). `POST /Groups` with existing name → 409. Unknown member ids ignored. Renaming an unmapped group retries name matching.
- Installer failures are logged, not thrown. Indexes added by installer (MCP can't create them).
- DancingGoat ignores `--urls`; use `ASPNETCORE_URLS`.

## Open checks

- `tests/scim-smoke` after slice 7 renames: not run (table names updated only).
- Template gap: dev-mode codegen writes non-partial classes, conflicting with the template's partial-class advice; the script restores `partial`. Report to the template.
- Real Okta and Entra tenants, vendor validators: out of scope for the first implementation.
- Kentico SaaS: not verified.
- SSO (OIDC) sign-in attaching to a SCIM-created user (`UserIsExternal`): not verified (no IdP).
- Last-enabled-Administrator rule: smoke script only (DB-constructed case), not e2e.
- Non-Administrator roles with/without the app's permissions: not tested.
- CI `e2e` job (Release build, fresh DB restore incl. renamed `cms.resource`): not run; needs the license secret in GitHub.
- Live session end on role removal with the default 30-min interval: works only at the next stamp check (by design); e2e proves it with interval 0.

## Pending decisions

None.
