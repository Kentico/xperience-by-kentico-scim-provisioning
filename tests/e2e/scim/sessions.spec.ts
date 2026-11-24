import { expect, test, type Page } from "@playwright/test";
import { readScimToken, scimTestPrefix } from "../shared/scimToken";
import {
  expectSignInRejected,
  expectSignedIn,
  expectSignedOutAfterReload,
  register,
  signIn,
} from "./adminSession";
import { readInvitationPath } from "./mailpit";
import { MockIdp, expectExchanges } from "./mockIdp";
import { ScimClient, runId } from "./scimClient";
import { roles } from "./scimTestData";
import { UsersPage } from "./usersPage";

// Offboarding ends open administration sessions (spec 5 scenario 12). The library writes a new
// UserSecurityStamp on deactivation and on role removal; Xperience's admin security stamp validator
// signs the session out at its next check. DancingGoat sets
// AdminSecurityStampValidatorOptions:ValidationInterval to 00:00:00 (Development, CI, and the
// Playwright webServer), so the next request checks it.
// Observed (spec 5 Results): a disabled user's session ends on the next request even with the default
// 30-minute interval; the role-removal step depends on the stamp write and the zero interval.
//
// The user signs in with a password (forms authentication) in a second browser context: invited in
// the Users application, registered through the invitation email (Mailpit), then adopted by the IdP.

const reviewer = roles.articleReviewer;

type Cleanup = (page: Page) => Promise<void>;

test.describe("SCIM ends administration sessions", () => {
  let cleanups: Cleanup[] = [];

  test.afterEach(async ({ page, request }) => {
    for (const cleanup of cleanups.reverse()) {
      await cleanup(page);
    }
    cleanups = [];
    await new MockIdp(request).reset();
  });

  test("deactivation and role removal sign the user out", async ({
    page,
    request,
    browser,
  }) => {
    test.setTimeout(8 * 60_000);
    const token = readScimToken().token;
    const idp = new MockIdp(request);
    const scim = new ScimClient(request, token);
    const users = new UsersPage(page);
    const id = runId();
    const userName = `${scimTestPrefix}${id}-session@example.com`;
    // Test-only password for a user this test creates and deletes; avoids DancingGoat's forbidden words
    const password = `Pw-${id}-Xy9#`;

    cleanups.push((cleanupPage) =>
      new UsersPage(cleanupPage).deleteUser(userName),
    );
    await users.invite(userName, reviewer.displayName);
    const registrationPath = await readInvitationPath(request, userName);

    const userContext = await browser.newContext({ storageState: undefined });
    cleanups.push(() => userContext.close());
    const userPage = await userContext.newPage();
    await register(userPage, registrationPath, password);
    await signIn(userPage, userName, password);
    await expectSignedIn(userPage);

    // The IdP adopts the account (Okta: GET ?filter finds nothing, POST adopts); the session continues
    await idp.configure("okta", token);
    const idpUser = await idp.createUser({
      userName,
      givenName: "Sam",
      familyName: "Session",
      email: userName,
    });
    const assigned = await idp.userAction(idpUser.id, "assign");
    expectExchanges(assigned, "POST");
    const scimId = assigned.item.scimId ?? "";
    cleanups.push(async () => {
      await scim.remove("Users", scimId);
    });
    await userPage.reload();
    await expectSignedIn(userPage);

    // Deactivation: the open session ends on the next request, and a new sign-in is refused
    expectExchanges(await idp.userAction(idpUser.id, "deactivate"), "PUT");
    await expectSignedOutAfterReload(userPage);
    await expectSignInRejected(userPage, userName, password);

    // Reactivation: the same account signs in again
    expectExchanges(await idp.userAction(idpUser.id, "reactivate"), "PUT");
    await signIn(userPage, userName, password);
    await expectSignedIn(userPage);

    // A group mapped to the user's role: membership keeps the session; removal ends it
    const group = await idp.createGroup(reviewer.codeName, [idpUser.id]);
    const pushed = await idp.pushGroup(group.id);
    expectExchanges(pushed, "POST");
    const groupScimId = pushed.item.scimId ?? "";
    cleanups.push(async () => {
      await scim.remove("Groups", groupScimId);
    });
    await userPage.reload();
    await expectSignedIn(userPage);

    expectExchanges(await idp.removeMember(group.id, idpUser.id), "PUT");
    await expectSignedOutAfterReload(userPage);
    await users.expectUser(userName, {
      state: "Active",
      noRoles: [reviewer.displayName],
    });

    // Still enabled, so the user can sign in again, now without the role
    await signIn(userPage, userName, password);
    await expectSignedIn(userPage);
    expect((await scim.getUser(scimId)).active).toBe(true);
  });
});
