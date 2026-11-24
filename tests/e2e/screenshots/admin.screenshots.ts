import { expect, test, type Page } from "@playwright/test";
import { ScimApi } from "../admin/scimApi";
import { ScimProvisioningPage } from "../admin/scimProvisioningPage";
import { capture } from "../shared/screenshot";

// README screenshots of the SCIM Provisioning (Labs) application, starting signed in. Seeds demo
// tokens, users, and groups through the UI and the SCIM endpoint, captures each page, and removes
// the demo data again (afterEach), so the CI repository keeps no users. Run against a local database.

const tokenName = "Okta production";
const revokedTokenName = "Microsoft Entra (old)";
const createdTokenName = "Okta sandbox";

const demoUsers = [
  { userName: "ana.lopez@example.com", givenName: "Ana", familyName: "Lopez" },
  { userName: "ben.novak@example.com", givenName: "Ben", familyName: "Novak" },
  {
    userName: "chloe.martin@example.com",
    givenName: "Chloe",
    familyName: "Martin",
  },
  { userName: "david.kim@example.com", givenName: "David", familyName: "Kim" },
];

// Named like the role's code name, so it is mapped automatically
const autoMappedGroup = "DancingGoat.ArticleReviewer";
const manualGroup = "Store Managers";
const unmappedGroup = "Marketing Team";

test("SCIM Provisioning administration", async ({ page, request }) => {
  const scim = new ScimProvisioningPage(page);
  const cleanups: ((page: Page) => Promise<void>)[] = [];

  try {
    // Tokens: one in use, one revoked
    await scim.goto("tokens");
    cleanups.push((p) =>
      new ScimProvisioningPage(p).removeToken(revokedTokenName),
    );
    await scim.createToken(revokedTokenName);
    await scim.closeNewTokenDialog();
    await scim.runRowAction(scim.row(revokedTokenName), "Revoke", "Revoke");

    cleanups.push((p) => new ScimProvisioningPage(p).removeToken(tokenName));
    const api = new ScimApi(request, await scim.createToken(tokenName));
    await scim.closeNewTokenDialog();
    cleanups.push(() => api.cleanUp());

    // Users and groups pushed by the "identity provider"
    for (const group of [autoMappedGroup, manualGroup, unmappedGroup]) {
      await api.deleteLeftover("Groups", "displayName", group);
    }
    const ids: string[] = [];
    for (const [index, user] of demoUsers.entries()) {
      await api.deleteLeftover("Users", "userName", user.userName);
      ids.push(
        await api.createUser({
          ...user,
          externalId: `00u${(index + 1).toString().padStart(2, "0")}okta7Xk`,
        }),
      );
    }
    await api.deactivateUser(ids[2]);
    await api.createGroup(autoMappedGroup, [ids[0], ids[1]]);
    await api.createGroup(manualGroup, [ids[1], ids[3]]);
    await api.createGroup(unmappedGroup, [ids[0], ids[2], ids[3]]);
    await api.sendUnauthorized();

    await scim.mapGroup(
      manualGroup,
      "Store manager (DancingGoat.StoreManager)",
    );

    await scim.goto("overview");
    await expect(scim.overviewCount("Managed users")).toContainText("4");
    await capture(page, "admin-scim-overview", { fullHeight: 1400 });

    await scim.goto("tokens");
    await expect(scim.row(revokedTokenName)).toContainText("Revoked");
    await capture(page, "admin-scim-tokens", { cropHeight: 600 });

    cleanups.push((p) =>
      new ScimProvisioningPage(p).removeToken(createdTokenName),
    );
    await scim.createToken(createdTokenName);
    await capture(page, "admin-scim-new-token", { cropHeight: 700 });
    await scim.closeNewTokenDialog();

    await scim.goto("groups");
    await expect(scim.row(manualGroup)).toContainText("Name differs");
    await capture(page, "admin-scim-groups", { cropHeight: 620 });

    await scim.goto("managed-users");
    await expect(scim.row("chloe.martin@example.com")).toContainText(
      "Disabled",
    );
    await capture(page, "admin-scim-managed-users", { cropHeight: 560 });

    await scim.goto("activity");
    await expect(scim.row("/scim/v2/Groups").first()).toBeVisible();
    await capture(page, "admin-scim-activity", { cropHeight: 900 });

    await scim.goto("settings");
    await expect(scim.rateLimitInput).toBeVisible();
    await capture(page, "admin-scim-settings", { fullHeight: 1300 });
  } finally {
    for (const cleanup of cleanups.reverse()) {
      await cleanup(page);
    }
  }
});
