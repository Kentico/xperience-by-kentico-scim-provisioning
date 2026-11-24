# Slice 7 – Template v1.1.2: custom object types

User request (2026-11-24): update from the repository template and follow its new guidance for projects with custom object types. The project is unreleased, so no backward compatibility.

Template release v1.1.2 (PR Kentico/repo-template-xperience#32, docs only) adds "Custom object types" to `docs/Contributing-Setup.md`: module code name with `CMS.` (Labs: `CMS.Labs.<Name>`, display name `Kentico Labs - <Display Name>`), class code names `KenticoLabs<Name>.<Entity>`, codegen from DancingGoat with `CMSDevelopmentMode` as an environment variable only, `--include` and `--namespace` required, output into `src/<lib>/Classes/{name}`.

## Results

Done 2026-11-24 by the orchestrator. Snapshot of the tree before the slice: `refs/snapshots/pre-template-update` (local ref).

### Names

| Item | Before | After |
| --- | --- | --- |
| Module code name | `CMS.Labs.ScimProvisioning` | unchanged |
| Module display name | `SCIM Provisioning (Labs)` | `Kentico Labs - SCIM Provisioning` (admin application name unchanged) |
| Class code names | `KenticoLabs.Scim*` | `KenticoLabsScimProvisioning.Scim*` (entity names keep `Scim`, so C# type names are unchanged; Lucene does the same) |
| Object types | `kenticolabs.scim*` | `kenticolabsscimprovisioning.scim*` |
| Tables, indexes | `KenticoLabs_Scim*`, `IX_KenticoLabs_*` | `KenticoLabsScimProvisioning_Scim*`, `IX_<table>_*` |
| Info classes | `Data/`, namespace `...ScimProvisioning.Data` | `Classes/`, root namespace `Kentico.Xperience.Labs.ScimProvisioning` |
| Permission | `KenticoLabs.ScimProvisioning.ManageTokens` | `KenticoLabsScimProvisioning.ManageTokens` |

### Code

- `ScimModuleNames`: new display name, `ClassNamespace`; `LegacyModuleName` and the installer's rename path removed.
- `ScimSchemaDefinition` is now the schema source: index names derive from table names; optional `ScimCodeGenerationColumns` per class. The token class sets display name `ScimTokenName`, GUID `ScimTokenGuid`, no code name column (otherwise the generator infers `ScimTokenName` as a code name and adds `IInfoWithName`).
- `ScimModuleInstaller` applies code generation columns on create and reconciles them on existing classes (logs only when it changes something).
- `scripts/Update-ScimInfoClasses.ps1`: sets `CMSDevelopmentMode` for the generator run only, `--include "KenticoLabsScimProvisioning.*"`, root namespace, `Classes/{name}`, writes LF.
- `appsettings.Development.json`: `CMSDevelopmentMode` removed (overlay updated).
- Unit test: class names start with the class namespace and never with `CMS`; legacy-name test removed.
- Smoke scripts: table names.

### Database and CI repository

- DancingGoat started with the new code (dev mode via env var): installer created the five new classes. Old `KenticoLabs.Scim*` classes deleted in the Modules application (dev mode; the management MCP refuses system-module classes). Module display name changed there.
- A class with compiled Info code can't be deleted ("delete the corresponding code first"), hence the installer reconciles code generation columns instead of recreating the token class.
- CI auto-serialization wrote `cms.class/kenticolabsscimprovisioning.scim*.xml` and the updated `cms.resource/cms.labs.scimprovisioning.xml`; old class files removed. CRLF normalized to LF.
- Regenerated Info classes are identical to the hand-renamed ones.

### Docs

- Template files adopted: root `AGENTS.md` line (plus pointer to `ScimSchemaDefinition` and the script), `examples/DancingGoat/AGENTS.md` note, overlay row, `docs/Contributing-Setup.md` "Custom object types" (Labs row only; replaces "SCIM module classes"; adds "Change the library's classes" and the script note).
- `docs/Usage-Guide.md`: display name, class/table names, rename note removed, uninstall SQL.
- Not adopted: `setup-repo` references (template-only; the skill isn't in this repository).

### Checks

- Solution build 0 errors (only NU1902/NU1903 for transitive `System.Security.Cryptography.Pkcs`); 287 unit tests; `dotnet format --verify-no-changes` clean; markdownlint clean.
- `npm test` under `aspire run` with dev mode off: 25/25. Installer silent on that start (idempotent).
- Not run: `tests/scim-smoke` scripts (need a live token; only table names changed).

### Template gap (for the template)

The template's command writes non-partial classes in development mode (`InfoTemplate.GeneratePartialClass => !DevelopmentMode`), which conflicts with its own advice to put `TYPEINFO` changes in a partial class. This repository's script restores `partial`.
