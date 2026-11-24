import { test } from "@playwright/test";
import { ScimProvisioningPage } from "../admin/scimProvisioningPage";
import { scimTestPrefix, writeScimToken } from "../shared/scimToken";
import { MockIdp } from "./mockIdp";
import { ScimClient, runId } from "./scimClient";
import { UsersPage } from "./usersPage";
import { roleGroupNames } from "./scimTestData";

// Runs once before the `scim` project (signed in as administrator): creates the SCIM token the specs
// share and removes leftovers of an interrupted earlier run, so they never reach the CI repository.
// scim/token.teardown.ts revokes and deletes the token afterwards.
test("create the SCIM token and remove leftovers", async ({
  page,
  request,
}) => {
  test.setTimeout(6 * 60_000);
  const scim = new ScimProvisioningPage(page);

  // Tokens of earlier runs that ended before teardown
  await scim.goto("tokens");
  const leftoverTokens = await page
    .getByTestId("table-cell-ScimTokenName")
    .filter({ hasText: scimTestPrefix })
    .allInnerTexts();
  for (const name of leftoverTokens.map((n) => n.trim())) {
    await scim.removeToken(name);
  }

  const name = `${scimTestPrefix}token-${runId()}`;
  await scim.goto("tokens");
  const token = await scim.createToken(name);
  await scim.closeNewTokenDialog();
  writeScimToken({ name, token });

  await new ScimClient(request, token).removeLeftovers(roleGroupNames);
  // Invited users that were never adopted (not visible over SCIM)
  await new UsersPage(page).deleteMatching(scimTestPrefix);
  await new MockIdp(request).reset();
});
