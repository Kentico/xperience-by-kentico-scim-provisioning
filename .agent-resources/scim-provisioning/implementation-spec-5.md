# Slice 5 – SCIM lifecycle e2e and docs

End-to-end checks of the source plan's "Acceptance checks" with the MockIdp standing in for Okta and Entra, plus API-level compliance checks, plus user docs.

## Location and ownership

- `tests/e2e/scim/**` (new), `tests/e2e/playwright.config.ts` (add a `scim` project that depends on `admin-setup`; specs run serially within the project since they share DancingGoat state), `tests/e2e/shared/**` for helpers, `tests/e2e/README.md`.
- `docs/Usage-Guide.md`, `README.md` (text; keep the screenshot references from slice 4), `docs/Contributing-Setup.md` (MockIdp + how to run SCIM e2e).
- Fixes in `src/` for bugs the tests find are allowed; keep them minimal and add a unit test where possible. Record each fix in `## Results`.

## Test setup

- `beforeAll`: create a SCIM token through the admin UI (slice 4 page objects) or, if that's slow, once per run and share via a file under `playwright/.auth/`; configure MockIdp via `PUT /api/config` (base URL `${appBaseUrl}/scim/v2`, token, profile); `POST /api/reset`.
- Unique user names per run (e.g. `scim-e2e-<runid>-alice@example.com`). `afterAll`: delete users and groups created (SCIM DELETE with the token; for Okta-profile users that the IdP never deletes, delete via SCIM directly), revoke the token.
- Verify Xperience-side state through the admin UI (Users application: user exists, enabled/disabled, roles; SCIM app pages) for the key flows, and through SCIM GET for the rest.

## Scenarios (run each for `okta` and `entra` profiles where the behavior differs)

1. Discovery: `/ServiceProviderConfig`, `/ResourceTypes`, `/Schemas` shape; `application/scim+json`.
2. Auth: no token 401 + `WWW-Authenticate`; revoked token 401 on next request; rate limit 429 + `Retry-After` (lower the limit in Settings for this test, restore after).
3. Assign user → enabled admin user with `UserIsExternal`, managed, appears in Managed users; no duplicate on re-assign / sync.
4. Adoption: user created first in Xperience (simulates JIT SSO account; create via Users app or SCIM-independent means) → assign in MockIdp → adopted, same user, no duplicate. Excluded user / `administrator` → 409.
5. Profile change (Okta PUT built from GET; Entra PATCH quirks incl. dotted names) → names/email updated.
6. Deactivate (Okta PUT `active:false`; Entra PATCH `"False"`) → user disabled in Users app; reactivate → enabled, same account.
7. Entra hard delete → GET 404; user gone from Users app.
8. Groups: push group matching an existing role code name (create the role in setup) → mapped; non-matching → unmapped in Groups page, grants nothing; map it in admin UI → members get the role; member add/remove → role added/removed; role granted by two groups stays until both removed; rename keeps mapping; delete group recomputes roles. Lifecycle-only mode → `/Groups` 404.
9. Last administrator cannot be disabled/deleted via SCIM (adopting `administrator` is blocked, so construct the case with a SCIM-managed user who is the only enabled Administrator-role user if feasible; otherwise cover with a unit/smoke test and note it).
10. Errors: invalid filter 400 `invalidFilter`; unknown id 404; duplicate userName POST 409 `uniqueness`; `aadOptscim062020` query accepted; Entra flag on → spec-style PATCH works too.
11. Activity page shows entries for the requests made.

12. Live session end (slice 3 writes `UserSecurityStamp` directly, so this needs proof): create a forms-auth admin user with a password and a role (Users app), sign in as them in a second browser context, adopt them via SCIM `POST /Users` (same userName), deactivate via SCIM, then reload in the second context → back at sign-in. To avoid waiting 30 minutes, make `AdminSecurityStampValidatorOptions.ValidationInterval` configurable in DancingGoat (e.g. `LocalEnvironmentConfiguration.cs`, config key `AdminSecurityStampValidatorOptions:ValidationInterval`), set it to `00:00:00` for the e2e run (Playwright webServer env, `appsettings.CI.json`), and record the overlay change. If the session does not end, fix slice 3 (switch to `AdminUserManager.UpdateSecurityStampAsync` or whatever works) and re-test. Repeat for role removal through Groups (permission gone after reload) if feasible.

## Docs

- `docs/Usage-Guide.md`: install, `AddScimProvisioning`/`MapScimProvisioning`, settings and modes, token creation, Okta (custom app, HTTP Header auth, attribute mapping userName = SSO username claim) and Entra (non-gallery app, Tenant URL with `?aadOptscim062020`, Secret Token) setup, running with admin SSO (source plan "Rules for running both"), offboarding behavior and `AdminSecurityStampValidatorOptions.ValidationInterval`, CI repository note (changed `CMS.User` class), uninstall (columns + tables removal SQL), limitations (Standards scope "No" rows).
- `README.md`: short description, features, quick start, link to the guide, screenshots.

## Done when

- `npm test` in `tests/e2e` passes (all projects), with MockIdp and DancingGoat started by Playwright or already running.
- Lint/format/typecheck pass in `tests/e2e`; `dotnet format --no-restore` clean if `src/` changed; unit tests pass.
- No CI-repository test-data leftovers.
- `## Results` appended: scenario → pass/fail, fixes made, what could not be tested.

## Results

Done 2026-11-24. DancingGoat, MockIdp, and the admin client run with `aspire run` (plain mode); stopped afterwards.

### Full suite

`npm test` in `tests/e2e`: **25 passed** (1.8–1.9 min), twice in a row: live-site 2, admin-setup 1, admin-tests 5, scim-setup 1, scim 15, scim-teardown 1. `npm run format:check`, `npm run lint`, `npm run typecheck` pass. Markdown lint (`markdownlint-cli2`, `.markdownlint.json`) clean on the changed docs.

### Scenarios

| # | Scenario | okta | entra | entra + `aadOptscim062020` | Spec |
| --- | --- | --- | --- | --- | --- |
| 1 | Discovery shape, `application/scim+json`, `/Me` 501 | pass (profile-independent) | | | `protocol.spec.ts` |
| 2 | 401 + `WWW-Authenticate` (none, wrong, revoked token); rate limit 5/min → 429 + `Retry-After`, restored | pass | | | `protocol.spec.ts` |
| 3 | Assign → enabled user (Users app "Active"), in Managed users; no duplicate on re-assign and `/api/sync` | pass | pass | pass | `users.spec.ts` |
| 4 | Invited user adopted (same account, one row, Managed users); excluded user and `administrator` → 409 | pass | pass | (not run: same server path) | `adoption.spec.ts` |
| 5 | Profile change (Okta GET+PUT, Entra PATCH quirks / spec PATCH) → names and email | pass | pass | pass | `users.spec.ts` |
| 6 | Deactivate → "Inactive" in Users app; reactivate → same account "Active" | pass | pass | pass | `users.spec.ts` |
| 7 | Delete in IdP: Entra DELETE → 404 + gone from Users app; Okta PUT `active:false` → Inactive | pass | pass | pass | `users.spec.ts` |
| 8 | Group by role code name → mapped; other group unmapped, grants nothing; map in admin → members get role; remove/add member; role from two groups stays until both left; rename keeps mapping ("Name differs"); group delete recomputes; lifecycle-only → `/Groups` 404, ResourceTypes only User | pass | pass | pass | `groups.spec.ts` |
| 9 | Last administrator | not in e2e (see below) | | | – |
| 10 | Invalid filter 400 `invalidFilter`; unknown user/group 404; duplicate 409 `uniqueness`; `aadOptscim062020` query accepted; flag on → spec PATCH (users/groups runs) | pass | | pass | `protocol.spec.ts`, profile runs |
| 11 | Activity page shows "Deactivated user" / "Reactivated user" rows for the user's path | pass | pass | pass | `users.spec.ts` |
| 12 | Live session end (deactivation and role removal) | pass (Okta profile) | | | `sessions.spec.ts` |

### Scenario 12 in detail

- DancingGoat: `LocalEnvironmentConfiguration.cs` binds `AdminSecurityStampValidatorOptions:ValidationInterval` (TimeSpan); `00:00:00` in `appsettings.Development.json` and `appsettings.CI.json`, and the Playwright DancingGoat `webServer` env sets it too. Overlay recorded.
- Test: invite `scim-e2e-…-session@example.com` (role Article reviewer) in the Users app → read the invitation from Mailpit API → register with a password in a second browser context → signed in. MockIdp (okta) assigns → POST adopts the account; reload → still signed in. Deactivate (PUT `active:false`) → reload shows the sign-in form; signing in again is refused. Reactivate → signs in. Push group `DancingGoat.ArticleReviewer` with the user → reload still signed in. Remove member (PUT) → reload shows the sign-in form; Users app shows Active without the role; the user can sign in again.
- Controls (run by hand, then reverted):
  - Interval `00:30:00`: deactivation still ended the session on the next request; the role-removal step failed (session continued). So Xperience ends a disabled user's session immediately on its own, and the zero interval is what makes role removal take effect.
  - Interval zero, library's `UserSecurityStamp` writes commented out: deactivation still signed out; role removal did **not**. So the library's direct stamp write (D16 deviation) is necessary and works; no change to slice 3 needed.
- Docs state both observations.

### Fixes in `src/`

None. No bugs found by the tests.

### Other changes

- `tests/e2e/playwright.config.ts`: projects `scim-setup` (depends on `admin-setup`, `admin-tests`; teardown `scim-teardown`), `scim-teardown`, `scim` (`workers: 1`, `fullyParallel: false`); DancingGoat `webServer` env. `package.json`: `test:scim`. `tsconfig.json`: `scim/**`. `eslint.config.mjs`: `*.teardown.ts` like `*.setup.ts`.
- `tests/e2e/shared/config.ts`: `mailpitBaseUrl`. New `shared/scimToken.ts` (token file under `playwright/.auth/`, `scim-e2e-` prefix).
- `tests/e2e/scim/`: `mockIdp.ts`, `scimClient.ts`, `usersPage.ts` (built-in Users app), `adminSession.ts` (register, sign in, signed-out checks), `mailpit.ts`, `scimTestData.ts`, `token.setup.ts`, `token.teardown.ts`, five specs.
- Docs: `docs/Usage-Guide.md` (rewritten), `README.md` (description, features, quick start; screenshots kept), `docs/Contributing-Setup.md` (MockIdp section, e2e link), `tests/e2e/README.md` (projects, SCIM tests, requirements, variables). Module code name appears once in prose plus once in the uninstall SQL (slice 6 rename).

### Deviations and notes

- Scenario 8 uses the existing DancingGoat roles (Article reviewer, Store manager) instead of creating a role in setup: no CI-repository churn.
- Scenario 4: an account invited in the Users app stands in for one created by SSO sign-in (no real IdP for OIDC locally). Adoption is checked for okta and entra; the flag variant uses the same server path.
- `scim` runs after `admin-tests` (both change SCIM settings, e.g. rate limit); a failing admin test skips the SCIM project. Files use default mode (not `serial`), so one failure does not skip later tests; one worker keeps them sequential.
- Shared token created per run through the Tokens UI in `scim-setup`; leftovers (tokens, managed users, groups with the prefix or a role code name, invited users) removed there.
- The Users listing keeps its search phrase across visits and searches on Enter; `usersPage.ts` clears it and uses the always-present `administrator` row to know when the list refreshed.
- One transient admin-tests failure (create-token dialog not visible) right after a DancingGoat rebuild; not reproduced in later runs.
- Leftovers in the database after the runs: none (3 users, 0 SCIM groups/tokens). CI repository diff: slice 3 schema files only.

### Not tested

- Scenario 9 (last enabled Administrator): not feasible in e2e without disabling the built-in `administrator` (excluded from adoption and needed by the tests). Covered by `tests/scim-smoke/Invoke-ScimSmoke.ps1` (DB-constructed case, 400 `mutability`) from slice 3.
- `UserIsExternal` on created users: not visible in the UI or over SCIM; covered by the smoke script's DB check.
- Real Okta/Entra tenants, vendor validators, SSO (OIDC) sign-in attaching to SCIM users, Kentico SaaS, uninstall SQL, removing the user fields in the Modules app.
