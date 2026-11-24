import { expect, test, type Page } from "@playwright/test";
import { ScimProvisioningPage } from "../admin/scimProvisioningPage";
import { readScimToken, scimTestPrefix } from "../shared/scimToken";
import { MockIdp, expectExchanges, idpProfiles, updateMethod } from "./mockIdp";
import {
  ScimClient,
  expectScimError,
  json,
  runId,
  type ScimList,
} from "./scimClient";
import { roles } from "./scimTestData";
import { UsersPage } from "./usersPage";

// Groups and role mapping driven by the MockIdp in each profile (spec 5 scenario 8). Roles are the
// existing DancingGoat roles; a group named like a role's code name maps to it when pushed.
// The `scim` project runs one worker without fullyParallel, so tests run one at a time in file order
// (shared MockIdp configuration and SCIM settings); a failure does not skip the tests after it.

const reviewer = roles.articleReviewer;

type Cleanup = (page: Page) => Promise<void>;

test.describe("SCIM groups", () => {
  let cleanups: Cleanup[] = [];

  test.afterEach(async ({ page, request }) => {
    for (const cleanup of cleanups.reverse()) {
      await cleanup(page);
    }
    cleanups = [];
    await new MockIdp(request).reset();
  });

  for (const profile of idpProfiles) {
    test(`groups map to roles and membership grants them (${profile})`, async ({
      page,
      request,
    }) => {
      test.setTimeout(10 * 60_000);
      const token = readScimToken().token;
      const idp = new MockIdp(request);
      const scim = new ScimClient(request, token);
      const users = new UsersPage(page);
      const admin = new ScimProvisioningPage(page);
      await idp.configure(profile, token);

      const id = runId();
      const anaName = `${scimTestPrefix}${id}-ana@example.com`;
      const benName = `${scimTestPrefix}${id}-ben@example.com`;
      const editorsName = `${scimTestPrefix}${id}-editors`;
      const renamedName = `${scimTestPrefix}${id}-content-editors`;

      const scimIds: string[] = [];
      const groupIds: string[] = [];
      cleanups.push(async () => {
        for (const groupId of groupIds) {
          await scim.remove("Groups", groupId);
        }
        for (const userId of scimIds) {
          await scim.remove("Users", userId);
        }
      });

      const ana = await idp.createUser({
        userName: anaName,
        givenName: "Ana",
        email: anaName,
      });
      const ben = await idp.createUser({
        userName: benName,
        givenName: "Ben",
        email: benName,
      });
      for (const user of [ana, ben]) {
        const assigned = await idp.userAction(user.id, "assign");
        expectExchanges(assigned, "POST");
        scimIds.push(assigned.item.scimId ?? "");
      }

      // A group named like a role's code name is mapped to that role; members get it
      const reviewers = await idp.createGroup(reviewer.codeName, [ana.id]);
      const pushedReviewers = await idp.pushGroup(reviewers.id);
      expectExchanges(pushedReviewers, "POST");
      groupIds.push(pushedReviewers.item.scimId ?? "");
      await admin.goto("groups");
      await expect(
        admin.cell(admin.row(reviewer.codeName), "ScimGroupRoleID"),
      ).toHaveText(reviewer.displayName);
      await expect(
        admin.cell(admin.row(reviewer.codeName), "ScimGroupMappingStatus"),
      ).toHaveText("Mapped");
      await users.expectUser(anaName, { roles: [reviewer.displayName] });

      // A group with no matching role is unmapped and grants nothing
      const editors = await idp.createGroup(editorsName, [ana.id, ben.id]);
      const pushedEditors = await idp.pushGroup(editors.id);
      expectExchanges(pushedEditors, "POST");
      const editorsScimId = pushedEditors.item.scimId ?? "";
      groupIds.push(editorsScimId);
      expect(
        (await scim.getGroup(editorsScimId)).members
          ?.map((m) => m.value)
          .sort(),
      ).toEqual([...scimIds].sort());
      await admin.goto("groups");
      await expect(
        admin.cell(admin.row(editorsName), "ScimGroupMappingStatus"),
      ).toHaveText("Unmapped");
      await users.expectUser(benName, { noRoles: [reviewer.displayName] });

      // Mapping it in the administration grants the role to its members
      await admin.mapGroup(editorsName, reviewer.option);
      await users.expectUser(benName, { roles: [reviewer.displayName] });

      // A role granted by two groups stays until the user leaves both
      expectExchanges(
        await idp.removeMember(reviewers.id, ana.id),
        updateMethod(profile),
      );
      await users.expectUser(anaName, { roles: [reviewer.displayName] });
      expectExchanges(
        await idp.removeMember(editors.id, ana.id),
        updateMethod(profile),
      );
      await users.expectUser(anaName, { noRoles: [reviewer.displayName] });

      // Adding a member grants the role again
      expectExchanges(
        await idp.addMember(reviewers.id, ana.id),
        updateMethod(profile),
      );
      await users.expectUser(anaName, { roles: [reviewer.displayName] });

      // A rename in the IdP keeps the mapping
      expectExchanges(
        await idp.renameGroup(editors.id, renamedName),
        updateMethod(profile),
      );
      expect((await scim.getGroup(editorsScimId)).displayName).toBe(
        renamedName,
      );
      await admin.goto("groups");
      await expect(admin.row(editorsName)).toHaveCount(0);
      await expect(
        admin.cell(admin.row(renamedName), "ScimGroupRoleID"),
      ).toHaveText(reviewer.displayName);
      await expect(
        admin.cell(admin.row(renamedName), "ScimGroupMappingStatus"),
      ).toHaveText("Name differs");

      // Deleting a group recomputes its members' roles
      expectExchanges(await idp.deleteGroup(editors.id), "DELETE");
      expect((await scim.get(`/Groups/${editorsScimId}`)).status()).toBe(404);
      await users.expectUser(benName, { noRoles: [reviewer.displayName] });
      await users.expectUser(anaName, { roles: [reviewer.displayName] });
      expectExchanges(await idp.deleteGroup(reviewers.id), "DELETE");
      await users.expectUser(anaName, { noRoles: [reviewer.displayName] });
    });
  }

  test("lifecycle-only mode hides Groups", async ({ page, request }) => {
    const scim = new ScimClient(request, readScimToken().token);
    const admin = new ScimProvisioningPage(page);

    await admin.goto("settings");
    cleanups.push(async (cleanupPage) => {
      const cleanupAdmin = new ScimProvisioningPage(cleanupPage);
      await cleanupAdmin.goto("settings");
      await cleanupPage
        .getByText("Lifecycle and roles", { exact: false })
        .click();
      await cleanupAdmin.saveSettings();
    });
    await page.getByText("Lifecycle only", { exact: false }).click();
    await admin.saveSettings();

    await expectScimError(await scim.get("/Groups"), 404);
    await expectScimError(
      await scim.post("/Groups", {
        schemas: ["urn:ietf:params:scim:schemas:core:2.0:Group"],
        displayName: `${scimTestPrefix}${runId()}-ignored`,
      }),
      404,
    );
    const resourceTypes = await json<ScimList<{ endpoint: string }>>(
      await scim.get("/ResourceTypes"),
      200,
    );
    expect(resourceTypes.Resources?.map((r) => r.endpoint)).toEqual(["/Users"]);
  });
});
