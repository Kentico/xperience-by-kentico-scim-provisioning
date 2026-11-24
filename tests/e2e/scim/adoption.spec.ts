import { expect, test, type Page } from "@playwright/test";
import { ScimProvisioningPage } from "../admin/scimProvisioningPage";
import { readScimToken, scimTestPrefix } from "../shared/scimToken";
import { MockIdp, expectExchanges, type IdpProfile } from "./mockIdp";
import { ScimClient, expectScimError, runId, userSchema } from "./scimClient";
import { roles } from "./scimTestData";
import { UsersPage } from "./usersPage";

// Adoption of accounts that exist before the IdP provisions them (spec 5 scenario 4). An account
// invited in the Users application stands in for one created by SSO sign-in (just-in-time): both are
// unmanaged administration users with the IdP's user name.
// The `scim` project runs one worker without fullyParallel, so tests run one at a time in file order
// (shared MockIdp configuration and SCIM settings); a failure does not skip the tests after it.

type Cleanup = (page: Page) => Promise<void>;

test.describe("SCIM adoption", () => {
  let cleanups: Cleanup[] = [];

  test.afterEach(async ({ page, request }) => {
    for (const cleanup of cleanups.reverse()) {
      await cleanup(page);
    }
    cleanups = [];
    await new MockIdp(request).reset();
  });

  for (const profile of ["okta", "entra"] satisfies IdpProfile[]) {
    test(`assigning an existing user adopts it (${profile})`, async ({
      page,
      request,
    }) => {
      test.setTimeout(5 * 60_000);
      const token = readScimToken().token;
      const idp = new MockIdp(request);
      const scim = new ScimClient(request, token);
      const users = new UsersPage(page);
      const userName = `${scimTestPrefix}${runId()}-jit@example.com`;
      cleanups.push((cleanupPage) =>
        new UsersPage(cleanupPage).deleteUser(userName),
      );

      await users.invite(userName, roles.articleReviewer.displayName);
      await users.expectUser(userName, {
        roles: [roles.articleReviewer.displayName],
      });
      // Unmanaged users are invisible over SCIM, so the IdP's lookup finds nothing
      expect(await scim.findUsers(userName)).toHaveLength(0);

      await idp.configure(profile, token);
      const idpUser = await idp.createUser({
        userName,
        givenName: "Jamie",
        familyName: "Early",
        email: userName,
      });
      const assigned = await idp.userAction(idpUser.id, "assign");
      expectExchanges(assigned, "GET", "POST");
      const post = assigned.exchanges.find((e) => e.method === "POST");
      expect(post?.status).toBe(201);
      const scimId = assigned.item.scimId ?? "";
      cleanups.push(async () => {
        await scim.remove("Users", scimId);
      });

      // Same account, now managed, with the IdP's profile; no second account
      expect((await scim.findUsers(userName)).map((u) => u.id)).toEqual([
        scimId,
      ]);
      expect((await scim.getUser(scimId)).name?.givenName).toBe("Jamie");
      await users.expectUser(userName, {
        roles: [roles.articleReviewer.displayName],
      });
      const admin = new ScimProvisioningPage(page);
      await admin.goto("managed-users");
      await expect(admin.cell(admin.row(userName), "UserGUID")).toHaveText(
        scimId,
      );

      // A second assignment still links to it
      expectExchanges(await idp.userAction(idpUser.id, "assign"), "GET");
      expect(await scim.findUsers(userName)).toHaveLength(1);
    });
  }

  test("excluded users and the built-in administrator are never adopted", async ({
    page,
    request,
  }) => {
    test.setTimeout(5 * 60_000);
    const token = readScimToken().token;
    const scim = new ScimClient(request, token);
    const admin = new ScimProvisioningPage(page);
    const users = new UsersPage(page);
    const userName = `${scimTestPrefix}${runId()}-excluded@example.com`;
    cleanups.push((cleanupPage) =>
      new UsersPage(cleanupPage).deleteUser(userName),
    );

    const post = (name: string) =>
      scim.post("/Users", {
        schemas: [userSchema],
        userName: name,
        name: { givenName: "Ex", familyName: "Cluded" },
        emails: [
          { value: `${scimTestPrefix}${runId()}@example.com`, type: "work" },
        ],
        active: true,
      });

    await expectScimError(await post("administrator"), 409, "uniqueness");

    await users.invite(userName, roles.articleReviewer.displayName);
    const exclusions = page.getByLabel("Adoption exclusions");
    await admin.goto("settings");
    const original = await exclusions.inputValue();
    cleanups.push(async (cleanupPage) => {
      const cleanupAdmin = new ScimProvisioningPage(cleanupPage);
      await cleanupAdmin.goto("settings");
      await cleanupPage.getByLabel("Adoption exclusions").fill(original);
      await cleanupAdmin.saveSettings();
    });
    await exclusions.fill(original ? `${original}\n${userName}` : userName);
    await admin.saveSettings();

    await expectScimError(await post(userName), 409, "uniqueness");
    expect(await scim.findUsers(userName)).toHaveLength(0);
    await users.expectUser(userName, { state: "Invited" });
  });
});
