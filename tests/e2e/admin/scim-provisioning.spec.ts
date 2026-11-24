import { expect, test, type Page } from "@playwright/test";
import { ScimApi, scimBaseUrl, uniqueSuffix } from "./scimApi";
import { ScimProvisioningPage } from "./scimProvisioningPage";

// The SCIM Provisioning (Labs) admin application end to end. Tests share the token list and settings,
// so they run one after another. Each test registers cleanup for the tokens, users, groups, and
// settings it changes; afterEach runs it even when the test fails or times out.
test.describe.configure({ mode: "serial" });

type Cleanup = (page: Page) => Promise<void>;

test.describe("SCIM Provisioning admin application", () => {
  let cleanups: Cleanup[] = [];

  test.afterEach(async ({ page }) => {
    // Newest first: users and groups go before the token that deletes them
    for (const cleanup of cleanups.reverse()) {
      await cleanup(page);
    }
    cleanups = [];
  });

  test("appears under Configuration and opens on the overview", async ({
    page,
  }) => {
    const scim = new ScimProvisioningPage(page);

    await scim.gotoViaNavigation();

    await expect(scim.overviewCount("Managed users")).toBeVisible();
    await expect(scim.overviewCount("Unmapped groups")).toBeVisible();
  });

  test("shows a new token once, lists it, and revokes it", async ({
    page,
    request,
  }) => {
    const scim = new ScimProvisioningPage(page);
    const tokenName = `E2E token ${uniqueSuffix()}`;
    cleanups.push((cleanupPage) =>
      new ScimProvisioningPage(cleanupPage).removeToken(tokenName),
    );

    await scim.goto("tokens");
    const secret = await scim.createToken(tokenName);
    await expect(page.getByText("Copy the token now")).toBeVisible();
    await scim.closeNewTokenDialog();

    const row = scim.row(tokenName);
    await expect(scim.cell(row, "ScimTokenRevoked")).toHaveText("Active");
    const prefix = secret.split("_")[1];
    await expect(scim.cell(row, "ScimTokenPrefix")).toHaveText(prefix);
    await expect(scim.cell(row, "ScimTokenLastUsedAt")).toHaveText("Never");

    // The secret is not stored, so it is gone after a reload
    await page.reload();
    await scim.waitForListing();
    await expect(scim.row(tokenName)).toHaveCount(1);
    await expect(page.getByText(secret)).toHaveCount(0);

    const authorized = await request.get(
      `${scimBaseUrl}/ServiceProviderConfig`,
      { headers: { Authorization: `Bearer ${secret}` } },
    );
    expect(authorized.status()).toBe(200);

    await scim.runRowAction(row, "Revoke", "Revoke");
    await expect(scim.cell(row, "ScimTokenRevoked")).toHaveText("Revoked");
    await expect(row.getByTestId("button-Revoke")).toBeDisabled();

    const revoked = await request.get(`${scimBaseUrl}/ServiceProviderConfig`, {
      headers: { Authorization: `Bearer ${secret}` },
    });
    expect(revoked.status()).toBe(401);
  });

  test("saves settings", async ({ page }) => {
    const scim = new ScimProvisioningPage(page);

    await scim.goto("settings");
    const original = await scim.rateLimitInput.inputValue();
    // Any other valid value; the original is restored in afterEach
    const changed = String((Number(original) % 1000) + 1);
    cleanups.push(async (cleanupPage) => {
      const cleanupScim = new ScimProvisioningPage(cleanupPage);
      await cleanupScim.goto("settings");
      await cleanupScim.rateLimitInput.fill(original);
      await cleanupScim.saveSettings();
    });

    await scim.rateLimitInput.fill(changed);
    await scim.saveSettings();

    await page.reload();
    await expect(scim.rateLimitInput).toHaveValue(changed, {
      timeout: 30_000,
    });
    await expect(page.getByText("Saved settings apply")).toBeVisible();
  });

  test("lists users and groups provisioned through SCIM and maps a group", async ({
    page,
    request,
  }) => {
    // Many page loads: token, groups (twice), mapping form, users, activity
    test.setTimeout(6 * 60_000);

    const scim = new ScimProvisioningPage(page);
    const suffix = uniqueSuffix();
    const tokenName = `E2E listings ${suffix}`;
    const groupName = `E2E Editors ${suffix}`;
    const firstUser = `e2e.ana.${suffix}@example.com`;
    const secondUser = `e2e.ben.${suffix}@example.com`;
    cleanups.push((cleanupPage) =>
      new ScimProvisioningPage(cleanupPage).removeToken(tokenName),
    );

    await scim.goto("tokens");
    const api = new ScimApi(request, await scim.createToken(tokenName));
    cleanups.push(() => api.cleanUp());
    await scim.closeNewTokenDialog();

    const firstId = await api.createUser({
      userName: firstUser,
      givenName: "Ana",
      familyName: "Lopez",
      externalId: `okta-${suffix}`,
    });
    const secondId = await api.createUser({
      userName: secondUser,
      givenName: "Ben",
      familyName: "Novak",
    });
    await api.createGroup(groupName, [firstId, secondId]);

    // Groups: unmapped with its member count, then mapped by hand and unmapped again
    await scim.goto("groups");
    const groupRow = scim.row(groupName);
    await expect(scim.cell(groupRow, "ScimGroupMappingStatus")).toHaveText(
      "Unmapped",
    );
    await expect(scim.cell(groupRow, "ScimGroupMembers")).toHaveText("2");

    await scim.mapGroup(
      groupName,
      "Article reviewer (DancingGoat.ArticleReviewer)",
    );
    await scim.goto("groups");
    await expect(scim.cell(groupRow, "ScimGroupRoleID")).toHaveText(
      "Article reviewer",
    );
    await expect(scim.cell(groupRow, "ScimGroupMappingStatus")).toHaveText(
      "Name differs",
    );

    await scim.runRowAction(groupRow, "Unmap", "Unmap");
    await expect(scim.cell(groupRow, "ScimGroupMappingStatus")).toHaveText(
      "Unmapped",
    );

    // Managed users: SCIM id, external id, and status follow the identity provider
    await scim.goto("managed-users");
    const firstRow = scim.row(firstUser);
    await expect(scim.cell(firstRow, "UserGUID")).toHaveText(firstId);
    await expect(scim.cell(firstRow, "UserScimExternalId")).toHaveText(
      `okta-${suffix}`,
    );
    await expect(scim.cell(firstRow, "UserEnabled")).toHaveText("Enabled");

    await api.deactivateUser(firstId);
    await page.reload();
    await scim.waitForListing();
    await expect(scim.cell(firstRow, "UserEnabled")).toHaveText("Disabled");

    // Stop managing hides the user from SCIM until the identity provider adopts it again
    await scim.runRowAction(
      scim.row(secondUser),
      "StopManaging",
      "Stop managing",
    );
    await expect(scim.row(secondUser)).toHaveCount(0);
    expect(await api.getUserStatus(secondId)).toBe(404);

    const adoptedId = await api.createUser({
      userName: secondUser,
      givenName: "Ben",
      familyName: "Novak",
    });
    expect(adoptedId).toBe(secondId);

    // Activity: the requests above
    await scim.goto("activity");
    await expect(
      scim.row("/scim/v2/Groups").filter({ hasText: "POST" }).first(),
    ).toBeVisible();
    await expect(
      scim.cell(scim.row("/scim/v2/Users").first(), "ScimRequestLogStatus"),
    ).toHaveText(/^\d{3}$/);
  });
});
