# End-to-end tests

Playwright (TypeScript) tests against a running DancingGoat site: the live site and the Xperience administration, including this repository's admin extensions.

## Projects

| Project | Files | Purpose |
| --- | --- | --- |
| `live-site` | `live-site/*.spec.ts` | public site behavior (widgets, sections, pages) |
| `admin-setup` | `admin/auth.setup.ts` | signs in once and saves the session to `playwright/.auth/` |
| `admin-tests` | `admin/*.spec.ts` | administration behavior, starting signed in |
| `scim-setup` | `scim/token.setup.ts` | creates the SCIM token the `scim` specs share (in the administration) and removes leftovers of interrupted runs |
| `scim` | `scim/*.spec.ts` | SCIM lifecycle: MockIdp (Okta and Entra profiles) → DancingGoat `/scim/v2`, checked over SCIM and in the administration |
| `scim-teardown` | `scim/token.teardown.ts` | revokes and deletes the token |

Page objects (`admin/*Page.ts`) hold selectors for UI this repository does not own (`scim/usersPage.ts` for the built-in Users application), so an Xperience update that changes markup is fixed in one place.

Tests have a three-minute timeout so administration readiness and sign-in waits can finish before the remaining steps. Screenshot tests have a separate ten-minute timeout.

## Requirements

- A DancingGoat database with an Xperience **license**: `./scripts/Initialize-Database.ps1 -LicenseFile <path>` (see `docs/Contributing-Setup.md`). Without a license the live site returns 500 and the administration hides custom applications.
- In the Development environment the admin client runs in Proxy mode: start `npm start` in `src/Kentico.Xperience.Labs.ScimProvisioning.Admin/Client` first, or run everything with `aspire run` (see `docs/Contributing-Setup.md`).
- Mailpit on `localhost:1025` (SMTP) and `localhost:8025` (API) for the SCIM session test, which reads an invitation email.

## Run

```powershell
cd tests/e2e
npm ci
npm run install:browsers
npm test            # all projects; starts DancingGoat unless it is already running
npm run test:admin  # admin-tests only
npm run test:scim   # scim with its dependencies
npm run report      # open the last HTML report
```

Before a commit: `npm run format`, `npm run lint`, `npm run typecheck`. CI runs them on every PR, license or not.

## SCIM tests

`scim/*.spec.ts` drive the MockIdp (`examples/MockIdp`, started by Playwright like DancingGoat, or by `aspire run`) through its control API (`scim/mockIdp.ts`). MockIdp sends Okta-style or Entra-style requests to DancingGoat; the tests check the result over SCIM (`scim/scimClient.ts`) and in the administration (Users application, SCIM Provisioning pages).

| Spec | Covers |
| --- | --- |
| `protocol.spec.ts` | discovery documents, 401 without, with a wrong, and with a revoked token, rate limit 429, SCIM errors |
| `users.spec.ts` | per profile (`okta`, `entra`, `entra-aadOptscim062020`): assign, no duplicate on re-assign and sync, profile change, deactivate, reactivate, delete in the IdP, activity log |
| `adoption.spec.ts` | an invited (pre-existing) user is adopted; excluded users and `administrator` are not |
| `groups.spec.ts` | per profile: group mapped by role code name, unmapped group, mapping in the administration, membership changes, role granted by two groups, rename, delete; lifecycle-only mode |
| `sessions.spec.ts` | a signed-in forms-authentication user (invited, registered through the Mailpit invitation email) is signed out after SCIM deactivation and after role removal |

- MockIdp's configuration is global and the tests change SCIM settings, so the `scim` project runs with one worker, after `admin-tests`. `npm run test:scim` also runs its dependencies (sign-in, `admin-tests`, token setup).
- Test data uses the `scim-e2e-` prefix and the existing DancingGoat roles. Every test removes what it creates; `scim-setup` removes leftovers of interrupted runs, so test users never reach the CI repository.
- `sessions.spec.ts` needs DancingGoat's admin security stamp checked on every request: `AdminSecurityStampValidatorOptions:ValidationInterval` = `00:00:00` (Development and CI settings, and the Playwright web server environment).
- Mailpit must be running on `localhost:8025` (see `docs/Contributing-Setup.md`).

## README screenshots

`npm run screenshots` saves the README's screenshots to `images/screenshots/<name>.png` (`screenshots.config.ts`). Run it before a PR that changes UI, review the images, and commit them; it is not part of `npm test` or CI.

- Each `screenshots/*.screenshots.ts` drives the UI (with the tests' page objects) to the state to show, waits for it with `expect`, and calls `capture(page, name, options)` from `shared/screenshot.ts`. Admin captures start signed in.
- `capture` uses a fixed 1440×900 light view with reduced motion, so content that animates in on scroll is shown at once. In the administration it cuts off the license banner and handles its inner scroll area. Options: `fullHeight` (full page, up to a height), `cropHeight`, `element` (one element).
- Content the captures need belongs in the CI repository, so every database has it. Captures that create data (imports, submissions) should run against a database you can throw away.
- Link the images from `README.md` or `docs/` with relative paths: `![Imports list](./images/screenshots/imports-list.png)`.

## CI

The `e2e` job in `.github/workflows/ci.yml` starts SQL Server and Mailpit containers in the background while it builds in Release (`.github/scripts/Start-Containers.ps1`: each image pull times out and is retried, since a job service pull cannot be), creates the database with `scripts/Initialize-Database.ps1` (restoring the committed CI repository, with Continuous Integration left off: `-NoContinuousIntegration`) (admin client embedded, no Proxy mode), and runs DancingGoat with `ASPNETCORE_ENVIRONMENT=CI` (`examples/DancingGoat/appsettings.CI.json`). It needs the license key in the `XPERIENCE_LICENSE_KEY` secret – as an Actions secret, and as a Dependabot secret for Dependabot PRs. The Kentico organization manages both for its repositories; other repositories add them as repository secrets. Without it the job's steps are skipped, as for PRs from forks. The HTML report is uploaded as the `playwright-report` artifact.

## Configuration

| Variable | Default |
| --- | --- |
| `DANCING_GOAT_BASE_URL` | `applicationUrl` of the `DancingGoat` profile in `examples/DancingGoat/Properties/launchSettings.json` |
| `ADMIN_BASE_URL` | `<base URL>/admin` |
| `E2E_WEB_SERVER_COMMAND` | `dotnet run --project examples/DancingGoat` |
| `E2E_WEB_SERVER_TIMEOUT_MS` | `180000` |
| `MOCK_IDP_BASE_URL` | `http://localhost:44231` |
| `MOCK_IDP_WEB_SERVER_COMMAND` | `dotnet run --project examples/MockIdp --no-launch-profile -- --urls <MockIdp URL>` |
| `MAILPIT_BASE_URL` | `http://localhost:8025` |
