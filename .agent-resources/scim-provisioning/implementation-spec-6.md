# Slice 6 – System-module naming and code generation path

User request (2026-11-24), after slices 1–4 and during slice 5. Reference: the Lucene integration's "Module classes in the administration" section,
https://github.com/Kentico/xperience-by-kentico-lucene/blob/seangwright-lucene-admin-index-ui/docs/Managing-Indexes.md#module-classes-in-the-administration

Summary of that reference: the Lucene module uses code name `CMS.Integration.Lucene`. The `CMS` prefix makes Xperience treat it as a default system module, which stops Xperience from generating C# classes in the host app that duplicate the Info classes the package ships. Consequences: module settings are read-only, and the module's Classes tab hides its classes outside development mode (an empty tab doesn't mean the tables are missing).

## Required changes (user's instructions)

1. **CMS prefix**: rename the module code name from `KenticoLabs.ScimProvisioning` to a `CMS`-prefixed name, `CMS.Labs.ScimProvisioning` (mirrors `CMS.Integration.Lucene`). Verify whether the prefix on the module alone gives the system-module behavior, or whether class code names also need it. Keep class code names / object types / tables (`KenticoLabs.Scim*`, `KenticoLabs_Scim*`) unless the prefix is required on them too; if it is, rename consistently.
2. **Development mode in DancingGoat**: `"CMSDevelopmentMode": true` (boolean appsetting key) in `examples/DancingGoat/appsettings.Development.json` (and `appsettings.CI.json` only if e2e/codegen in CI needs it). Record in `.claude/skills/update-xperience/references/dancinggoat-overlay.md`.
3. **Code generation path**: set each SCIM class's code generation settings (path/namespace, through the management MCP or the admin Classes UI in dev mode) so `--kxp-codegen` writes the Info classes into the core library (`src/Kentico.Xperience.Labs.ScimProvisioning/Data/`, namespace `Kentico.Xperience.Labs.ScimProvisioning.Data`) instead of the app. Regenerate the Info classes from there and confirm the output matches the committed partial classes (CI disabled via partials, etc.).

## Follow-through

- Update everything that uses the module name: `Data/ScimModuleNames` (or equivalent), installer (`Installation/`: must create the module with the new name on customer DBs, and on DBs that already have the old `KenticoLabs.ScimProvisioning` module from earlier dev builds either rename it or treat it as present; DancingGoat's DB is the only such DB, so renaming it there via MCP/admin is enough, but the installer should not create a second module), UI permission resource names if they reference the module (spec 4 used `KenticoLabs.ScimProvisioning.ManageTokens`: decide whether permissions must live under the module code name; keep working permissions for the Administrator role).
- CI repository: module rename changes `cms.resource` and class files; produce them through the running site / MCP / `--kxp-ci-store`, never by hand. Keep line endings as the repo has them (slice 3 found `--kxp-ci-store` rewrote ~2,100 files with CRLF; revert anything that isn't a real change).
- Docs written in slice 5 (`docs/Usage-Guide.md`, `README.md`): add a short "Module classes in the administration" note like the Lucene one (system module, read-only, classes hidden outside dev mode) and fix any module names / uninstall SQL.
- Planning docs: PLAN.md D5 note + slice log line; STATUS.md.

## Verification

- Solution builds; unit tests pass; `dotnet format --no-restore` clean.
- In the admin (dev mode on): the module shows with the `CMS.` code name and its classes; codegen writes to the library path. With dev mode off (temporarily): Classes tab hidden behavior as described; the app still works.
- Installer on a scratch copy of the DB with the SCIM schema removed creates module (new name) + classes + columns; second start no-op (reuse slice 3's approach; drop the copy).
- Full `npm test` in `tests/e2e` passes again (all projects); `tests/scim-smoke` scripts still pass.
- No CI-repository test-data leftovers.

## Results

Done 2026-11-24 with `aspire run` (plain mode); Aspire stopped afterwards.

### Names

| Item | Before | After |
| --- | --- | --- |
| Module code name | `KenticoLabs.ScimProvisioning` | `CMS.Labs.ScimProvisioning` (display name unchanged, same GUID) |
| Class code names / object types | `KenticoLabs.Scim*` / `kenticolabs.scim*` | unchanged |
| Tables | `KenticoLabs_Scim*` | unchanged |
| Info namespace | `Kentico.Xperience.Labs.ScimProvisioning.Data` | unchanged |
| Permission | `KenticoLabs.ScimProvisioning.ManageTokens` | unchanged |

Why the prefix on the module alone is enough (decompiled Xperience 31.10.3, confirmed live): `CodeGenerator.FilterResources` (Kentico.Web.Mvc) drops classes whose module passes `ResourceInfoUtils.IsSystemName` (name starts with `CMS`) unless `SystemContext.DevelopmentMode`. Class names are not checked. Lucene does the same (`CMS.Integration.Lucene` module, `KenticoLucene.*` classes). The same check makes the module read-only in the Modules app and hides `Other` classes on its Classes tab outside dev mode, and makes the management MCP report it `isSystem: true`.

### Code

- `Data/ScimModuleNames.cs`: `ModuleName = "CMS.Labs.ScimProvisioning"`, new `LegacyModuleName`.
- `Installation/ScimModuleInstaller.cs`: new name → found; else old name → renamed in place (Lucene pattern, no second module); else created.
- Unit test `Data/ScimModuleNamesTests.cs` (module name is a system name).
- `scripts/Update-ScimInfoClasses.ps1`: runs `--kxp-codegen --type Classes --include "KenticoLabs.Scim*" --location src/.../Data/{name} --namespace Kentico.Xperience.Labs.ScimProvisioning.Data --with-provider-class False`, fails if nothing was written (dev mode off), restores `partial`.

### Development mode and code generation path

- `examples/DancingGoat/appsettings.Development.json`: `"CMSDevelopmentMode": true`. Not in `appsettings.CI.json` (CI neither generates code nor needs the Modules UI). Overlay updated.
- No per-class output path exists: the generator's path is only `--location`. The class code generation settings have `NameSpace`, but neither the management MCP nor the admin Code tab sets it (the Code tab's save drops it), and the MCP refuses changes to classes of system modules. So path and namespace live in the script.
- In dev mode the generator emits `public class` (not `partial`, `InfoTemplate.GeneratePartialClass => !DevelopmentMode`), and without `--namespace` it uses the module code name (`CMS.Labs.ScimProvisioning`). The script handles both.
- Verified: script output byte-identical to the committed `*Info.generated.cs` (diff against a snapshot). Plain codegen in dev mode includes the SCIM classes; with `CMSDevelopmentMode=false` the same command generates nothing.
- Admin, dev mode on: module listed, General editable (Is in development field shown), Classes tab lists the five classes. Dev mode off (temporary): "This is a default system module and cannot be edited or deleted." callout, Classes tab "There are no records to display"; `npm test` 25/25 and smoke scripts pass (app works).

### Installer on a scratch database

`scim6-installer-test` (copy of the DancingGoat DB, CI disabled in it) with SCIM tables, classes, module, the two `CMS_User` columns, and their `CMS.User` form fields removed. First start: created module `CMS.Labs.ScimProvisioning`, five classes, two user columns (5 classes on the module, 5 tables, 5 indexes). Second start: no installer log lines (no-op). Database and backup file dropped; CI repository untouched by these runs. Rename path: proven on DancingGoat's DB ("renamed module KenticoLabs.ScimProvisioning to CMS.Labs.ScimProvisioning").

### CI repository

Written by CI auto-serialization when the installer renamed the module (no `--kxp-ci-store` needed, so no mass CRLF rewrite). CRLF in the six files normalized to LF. Real changes only:

- `cms.resource/kenticolabs.scimprovisioning.xml` → `cms.resource/cms.labs.scimprovisioning.xml` (`ResourceName` only).
- Five `cms.class/kenticolabs.scim*.xml`: `ClassResourceID/CodeName` only.

No test-data leftovers after all runs (diff against a pre-slice snapshot shows only these files). Smoke run's temporary token and the request log rows deleted.

### Tests

- Solution build: 0 errors (warnings only NuGet audit NU1902/NU1903 for transitive `System.Security.Cryptography.Pkcs` 10.0.0, unrelated). Unit tests 287 pass. `dotnet format --no-restore --verify-no-changes` clean. markdownlint clean on changed docs.
- `npm test` (tests/e2e): 25/25 with dev mode off (live-site 2, admin-setup 1, admin-tests 5, scim-setup 1, scim 15, scim-teardown 1); 25/25 with dev mode on. One earlier dev-mode-on run started during the DancingGoat restart: admin token test failed and 18 skipped (same transient as slice 5); re-run passed.
- `tests/scim-smoke`: `Invoke-ScimSmoke.ps1` 65/65, `Invoke-MockIdpSmoke.ps1` okta+entra 64/64, entra `-AadOptscim062020` 32/32 (dev mode off).

### Docs

- `docs/Usage-Guide.md`: module code name, "Module classes in the administration" subsection (system module, read-only, classes hidden outside dev mode, old name renamed), uninstall SQL deletes both module names.
- `docs/Contributing-Setup.md`: "SCIM module classes" (dev mode, MCP limit, `ScimSchemaDefinition`, regeneration script).
- `.claude/skills/update-xperience/references/dancinggoat-overlay.md`: `CMSDevelopmentMode`, resource file name.

### Deviations and gaps

- "Set the code generation path" done as the regeneration script, not a stored class setting (none exists for the path; namespace setting not reachable).
- Management MCP can no longer change SCIM classes or their code generation settings (system module). Future schema changes: Modules app in dev mode, then script, then `ScimSchemaDefinition`.
- Dev mode side effects in local Development only: diagnostic logging on, system objects editable in the admin. CI and customers unaffected.
- CI restore of the renamed resource into a new database not run locally (CI `e2e` job does it; Lucene uses the same layout).
