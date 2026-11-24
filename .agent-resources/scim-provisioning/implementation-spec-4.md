# Slice 4 – Admin UI application

The "SCIM Provisioning (Labs)" admin application (source plan "Admin UI application", PLAN D17). Builds on slice 3's data classes and services.

## Location and ownership

- `src/Kentico.Xperience.Labs.ScimProvisioning.Admin/**` incl. `Client/` (React). Remove the template sample: `UIPages/CustomTemplate/`, `Client/src/custom-layout/`, the custom `UICategory` in `ScimProvisioningAdminModule.cs`; keep `RegisterClientModule` if any custom template remains.
- Core project: only small additions the UI needs (e.g. query methods on services). Don't change SCIM behavior.
- `tests/e2e/admin/**` (replace `custom-template.spec.ts` / `customTemplatePage.ts` with page objects + specs for the new app; keep `auth.setup.ts`, `auth.ts`, sign-in smoke), `tests/e2e/screenshots/admin.screenshots.ts`, README screenshot references for the admin UI. Don't edit `tests/e2e/playwright.config.ts` or `tests/e2e/scim/**` (slice 5).

## Design reference (required)

Before writing UI, read `D:\kentico\community\xperience-by-kentico-admin-design-components` (sibling repo: `AGENTS.md`, `README.md`, `docs/Usage-Guide.md`, `registry.json`, `src/`, `previews/`). Use its design tokens and component examples for every custom React template and for layout/copy choices on standard pages. Don't copy code you don't need; follow its usage guide for how to consume it. Read-only: don't edit that repo.

## Pages

Application: code name `Kentico.Xperience.Labs.ScimProvisioning.Admin.Application`, slug `scim-provisioning`, name "SCIM Provisioning (Labs)", category `BaseApplicationCategories.CONFIGURATION`, a fitting icon. Default access: Administrator only (application permissions; check how XbyK UI permissions work for custom apps and define `View`/`Update`/custom permissions as needed so Create token / Revoke / Map / Save require the right one).

| Page | Template | Shows | Actions |
| --- | --- | --- | --- |
| Overview (app root or first tab) | custom React template if needed for copy button | Base URL (`<site>/scim/v2`, built from the current request or a configured public URL), mode, counts: managed users, groups, unmapped groups; time of last request | Copy base URL |
| Tokens | listing | name, prefix, created, expires, last used, status (active/revoked/expired) | Create (name, optional expiry) → secret shown exactly once with copy button and a warning; Revoke (confirmation) |
| Groups | listing | IdP group name, mapped role (or "Unmapped"), member count; unmapped first; flag rows where group name ≠ role code name | Edit/Map role (select of existing roles; Administrator only when the setting allows), Unmap |
| Managed users | listing | user name, SCIM ID (`UserGUID`), external ID, enabled, last change | Stop managing (confirmation) |
| Activity | listing | time, method, path, status, resource, outcome; newest first | Filter by status and resource type |
| Settings | model edit page | Mode, Administrator mapping on/off, adoption exclusions (textarea), log retention days, rate limit/min | Save |

Mapping or unmapping a group must run slice 3's role recompute for its members (and the security stamp update on removal), not just change `ScimGroupRoleID`.

Use the kentico-docs MCP for admin UI customization APIs (UI pages, listing pages, `ModelEditPage`, page commands, custom templates, UI permissions). Follow admin client conventions in `Client/` (lint, format, typecheck must pass; npm `min-release-age` stays).

## E2E and screenshots

- Page objects + specs covering: app appears under Configuration; create token shows secret once (gone after reload) and lists it; revoke changes status; settings save persists; groups and managed users listings render rows created through SCIM (create data via direct SCIM calls with the created token using Playwright `request`, and clean it up).
- Update `tests/e2e/screenshots/admin.screenshots.ts` to capture Overview, Tokens (with new-token dialog), Groups (mapped + unmapped rows), Managed users, Activity, Settings; run `npm run screenshots`, look at the images, update README image references. Seed realistic demo data first and clean it up after.
- Run `npm run format`, `npm run lint`, `npm run typecheck` in `tests/e2e` and in `Client/`.

## Done when

- Solution builds (Debug, and the Release build of `.Admin` which runs `npm ci && npm run build`); unit tests pass; `dotnet format --no-restore` clean.
- `npm run test:admin` passes in `tests/e2e`; screenshots regenerated and reviewed.
- CI repository has no test-data leftovers (`git status`); schema-only changes are fine.
- Summary appended (`## Results`) with screenshot paths.

## Results

Done 2026-11-24. DancingGoat run with `aspire run` (plain mode, `rebuild` command after C# changes), stopped afterwards.

### Application

`SCIM Provisioning (Labs)` (`Kentico.Xperience.Labs.ScimProvisioning.Admin.Application`, slug `scim-provisioning`, Configuration, icon `UserCheckbox`, `SECTION_LAYOUT` with a left menu). Template sample (`CustomTemplate`, `custom-layout`, custom category) removed; `RegisterClientModule` kept.

Permissions (`UIPermission` on the application; by default only the Administrator role has them):

| Permission | Allows |
| --- | --- |
| `VIEW` | open the application and its pages (listings check it; Overview, Activity, Settings via `UIEvaluatePermission`) |
| `UPDATE` | map/unmap groups, stop managing users, save settings (page commands; Settings form disabled without it) |
| `KenticoLabs.ScimProvisioning.ManageTokens` ("Manage tokens") | create, revoke, delete tokens; separate from Update because a token can create administrators |

| Page | Template | Notes |
| --- | --- | --- |
| Overview | custom `ScimOverview` (`Client/src/overview`) | base URL from the current request (`ScimEndpoints.GetBaseUrl`) with copy button, mode, counts (managed users, groups, unmapped groups, active tokens), last request |
| Tokens | listing + custom header action `ScimCreateToken` (`Client/src/tokens`) | name, prefix, created, expires, last used, status (Active/Revoked/Expired). Create dialog: name + expiry (90/180/365 days, none), then the secret once with copy button and warning; closing reloads the page. Revoke (confirm, active only). Delete (confirm, revoked/expired only; added so tests and admins can tidy the list) |
| Groups | listing; row click opens `Map role` (`ModelEditPage`, parameterized slug) | IdP group, mapped role, status (Unmapped / Mapped / Name differs), members; default sort role ID ascending = unmapped first. Map and Unmap call new `ScimGroupService.MapRole` (role recompute via `ScimRoleSynchronizer` with the old role passed as unmapped, security stamp on removal, last-administrator guard). Administrator listed only when settings allow it (or already mapped) |
| Managed users | listing of `cms.user` with `UserScimManaged` | user name, email, SCIM ID, external ID, status, last change. Stop managing (confirm) calls new `ScimUserService.StopManaging` (clears the flag and SCIM memberships; user and roles stay) |
| Activity | listing of the request log | time (newest first), method, path, status (2xx/4xx/5xx colors), resource, outcome, hidden token prefix column; filter by status class and resource type |
| Settings | `ModelEditPage` | mode, Administrator mapping, adoption exclusions, retention, rate limit; saved through `IScimSettingsService.SaveSettings` (cache cleared); callout says whether defaults or saved values apply |

Core additions (no SCIM behavior change): `ScimGroupService.MapRole`, `ScimUserService.StopManaging`; duplicate `InternalsVisibleTo` removed.

### Design components (`xperience-by-kentico-admin-design-components`)

- `src/styles/tokens.css` copied to `Client/src/styles/tokens.css`, scoped to `.ScimScope` instead of `:root`: the admin defines none of these variables globally, and `:root` would change the whole administration. `index.css` (global reset) not used. Custom CSS uses only tokens (`--spacing-*`, `--color-text-default-on-light`, `--typeface-product-secondary`, `--font-size-m`, `--line-l`, `--font-family-mono`).
- Components from `@kentico/xperience-admin-components`, picked from `registry.json`, previews and sources: `Headline`, `Callout` (QuickTip on Overview, FriendlyWarning for the one-time secret), `Card`, `InfoCard` (row laid out like `InfoCardGroup`, which the npm package does not export), `TextWithLabel`, `Stack`/`Spacing`, `Input` (read-only), `Button` (secondary, `xp-doc-copy`/`xp-check`), `Dialog`, `RadioGroup`/`RadioButton`. Overview layout follows `OverviewPageTemplate` (headline, quick tip, content cards).
- Standard pages: built-in simple status cell with the semantic success/warning/alert/info colors; QuickTip/FriendlyWarning callouts.
- Admin client: `css-loader` 7.1.5 and `style-loader` 4.0.0 added (devDependencies, installed with `min-release-age`), webpack CSS rule, `src/css.d.ts`; deprecated `baseUrl` removed from `tsconfig.json` (TypeScript 6 failed `npm run typecheck` on it).

### Verification

- Solution build (Debug): 0 errors, no code warnings (only the existing NU1902/NU1903 `System.Security.Cryptography.Pkcs` advisories). Release build of `.Admin` (`npm ci` + `npm run build`): succeeded.
- Unit tests: 285 pass. `dotnet format --no-restore --verify-no-changes`: clean.
- `Client/` and `tests/e2e`: `npm run format`, `npm run lint`, `npm run typecheck` pass.
- `npm run test:admin`: 6 passed (setup, sign-in smoke, 4 SCIM tests: app under Configuration and overview; token shown once, gone after reload, accepted over SCIM, revoke gives 401; settings save persists, then restored; users and groups created over SCIM are listed, map to Article reviewer shows "Name differs", unmap, deactivate shows Disabled, stop managing gives 404 and re-adoption keeps the SCIM id, activity rows). Cleanup runs in `afterEach`.
- Screenshots (`npm run screenshots`, admin file), reviewed: `images/screenshots/admin-scim-overview.png`, `admin-scim-tokens.png`, `admin-scim-new-token.png`, `admin-scim-groups.png`, `admin-scim-managed-users.png`, `admin-scim-activity.png`, `admin-scim-settings.png`; linked from a new README "Screenshots" section. Demo data seeded through the UI and SCIM, removed afterwards.
- After the runs: no tokens, groups, memberships, or managed users in the database; CI repository diff is the slice 3 schema only.

### Deviations and notes

- Action components get their client properties spread into props (not under `componentData` as `ActionComponentProps` suggests), and `onActionExecuted` does not refresh the listing for header actions, so the create dialog reloads the page when closed after creation.
- Overview has no links to other pages: `IPageLinkGenerator` paths are relative to the admin root and the admin `Link` renders a block-level plain anchor; the copy names the menu items instead.
- Group mapping is its own page (row click), not an inline select; no "Map role" row action (`AddLink` to a parameterized page needs per-row parameter values).
- Mapping is allowed in lifecycle-only mode (warning callout on Groups) so mappings can be prepared.
- No configurable public base URL: built from the request (correct behind a proxy only with forwarded headers). Possible follow-up.
- Database-only leftovers from test runs (never serialized): request log rows and one `KenticoLabs_ScimSettings` row with default values (the settings test saves, then restores the values). Not deleted.
- Once during development DancingGoat exited (code -1, no log) during an admin client hot reload; not reproduced afterwards.

### Not verified

- A non-Administrator role with and without the permissions (only the Administrator path was exercised).
- Copy to clipboard in a real browser (headless runs check only the value shown).
