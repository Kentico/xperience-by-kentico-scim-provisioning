import { expect, test } from "@playwright/test";
import { ScimProvisioningPage } from "../admin/scimProvisioningPage";
import { readScimToken, scimTestPrefix } from "../shared/scimToken";
import {
  MockIdp,
  expectExchanges,
  idpProfiles,
  updateMethod,
  type IdpProfile,
  type IdpUser,
} from "./mockIdp";
import { ScimClient, runId } from "./scimClient";
import { UsersPage } from "./usersPage";

// User lifecycle driven by the MockIdp in each profile (spec 5 scenarios 3, 5, 6, 7, 11):
// assign, re-assign and sync, profile change, deactivate, reactivate, delete in the IdP.
// Xperience state is checked in the Users application and over SCIM.
// The `scim` project runs one worker without fullyParallel, so tests run one at a time in file order
// (shared MockIdp configuration and SCIM settings); a failure does not skip the tests after it.

for (const profile of idpProfiles) {
  test.describe(`SCIM users (${profile})`, () => {
    let scimIds: string[] = [];

    test.afterEach(async ({ request }) => {
      // Okta never deletes users, so remove whatever the IdP provisioned
      const scim = new ScimClient(request, readScimToken().token);
      for (const id of scimIds) {
        await scim.remove("Users", id);
      }
      scimIds = [];
      await new MockIdp(request).reset();
    });

    test("assign, update, deactivate, reactivate, and delete a user", async ({
      page,
      request,
    }) => {
      test.setTimeout(6 * 60_000);
      const token = readScimToken().token;
      const idp = new MockIdp(request);
      const scim = new ScimClient(request, token);
      const users = new UsersPage(page);
      await idp.configure(profile, token);

      const id = runId();
      const userName = `${scimTestPrefix}${id}-alice@example.com`;
      const alice = await idp.createUser({
        userName,
        givenName: "Alice",
        familyName: "Smith",
        email: userName,
      });

      // Assign: GET ?filter finds nothing, POST creates an enabled, managed administration user
      const assigned = await idp.userAction(alice.id, "assign");
      expectExchanges(assigned, "GET", "POST");
      const scimId = assigned.item.scimId ?? "";
      scimIds.push(scimId);
      expect(scimId).toMatch(/^[0-9a-f-]{36}$/);

      const created = await scim.getUser(scimId);
      expect(created.userName).toBe(userName);
      expect(created.active).toBe(true);
      expect(created.externalId).toBe(alice.id);
      expect(created.name?.givenName).toBe("Alice");
      await users.expectUser(userName, { state: "Active", email: userName });

      const admin = new ScimProvisioningPage(page);
      await admin.goto("managed-users");
      await expect(admin.cell(admin.row(userName), "UserGUID")).toHaveText(
        scimId,
      );

      // Re-assign and a full sync link to the same user: no duplicate
      expectExchanges(await idp.userAction(alice.id, "assign"), "GET");
      const sync = await idp.sync();
      expect(sync.ok, JSON.stringify(sync.exchanges)).toBe(true);
      const matches = await scim.findUsers(userName);
      expect(matches.map((u) => u.id)).toEqual([scimId]);

      // Profile change: Okta GET + PUT, Entra PATCH (quirks: "Replace", dotted names, filtered email path)
      const newEmail = `${scimTestPrefix}${id}-alicia@example.com`;
      const updated = await idp.updateUser(alice.id, {
        givenName: "Alicia",
        familyName: "Jones",
        email: newEmail,
      });
      expectExchanges(updated, updateMethod(profile));
      const afterUpdate = await scim.getUser(scimId);
      expect(afterUpdate.name).toMatchObject({
        givenName: "Alicia",
        familyName: "Jones",
      });
      expect(afterUpdate.emails?.[0]?.value).toBe(newEmail);
      await users.expectUser(userName, { state: "Active", email: newEmail });

      // Deactivate: Okta PUT active:false, Entra PATCH "False" (string) or false with the flag
      await deactivate(idp, alice, profile);
      expect((await scim.getUser(scimId)).active).toBe(false);
      await users.expectUser(userName, { state: "Inactive" });

      // Reactivate: the same account is enabled again
      expectExchanges(
        await idp.userAction(alice.id, "reactivate"),
        updateMethod(profile),
      );
      const reactivated = await scim.getUser(scimId);
      expect(reactivated.active).toBe(true);
      expect(reactivated.id).toBe(scimId);
      await users.expectUser(userName, { state: "Active" });

      // Activity log lists the requests
      await admin.goto("activity");
      await expect(
        admin
          .row(`/scim/v2/Users/${scimId}`)
          .filter({ hasText: "Reactivated user" }),
      ).toHaveCount(1);
      await expect(
        admin
          .row(`/scim/v2/Users/${scimId}`)
          .filter({ hasText: "Deactivated user" }),
      ).toHaveCount(1);

      // Delete in the IdP: Entra hard-deletes (DELETE), Okta only deactivates (PUT active:false)
      await expectDeletedInIdp(
        idp,
        scim,
        users,
        profile,
        alice.id,
        userName,
        scimId,
      );
    });
  });
}

async function deactivate(
  idp: MockIdp,
  user: IdpUser,
  profile: IdpProfile,
): Promise<void> {
  const result = await idp.userAction(user.id, "deactivate");
  expectExchanges(result, updateMethod(profile));
  if (profile === "entra") {
    expect(JSON.stringify(result.exchanges.at(-1)?.requestBody)).toContain(
      '"False"',
    );
  }
}

async function expectDeletedInIdp(
  idp: MockIdp,
  scim: ScimClient,
  users: UsersPage,
  profile: IdpProfile,
  idpUserId: string,
  userName: string,
  scimId: string,
): Promise<void> {
  const deleted = await idp.deleteUser(idpUserId);
  if (profile === "okta") {
    expectExchanges(deleted, "PUT");
    expect(deleted.exchanges.map((e) => e.method)).not.toContain("DELETE");
    expect((await scim.getUser(scimId)).active).toBe(false);
    await users.expectUser(userName, { state: "Inactive" });
    return;
  }
  expectExchanges(deleted, "DELETE");
  expect((await scim.get(`/Users/${scimId}`)).status()).toBe(404);
  await users.expectNoUser(userName);
}
