import fs from "node:fs";
import { test, type Page } from "@playwright/test";
import { ScimProvisioningPage } from "../admin/scimProvisioningPage";
import {
  deleteScimToken,
  readScimToken,
  scimTokenPath,
} from "../shared/scimToken";
import { MockIdp } from "./mockIdp";

// Runs after the `scim` project: revokes and deletes the token token.setup.ts created.
test("remove the SCIM token", async ({ page, request }) => {
  await new MockIdp(request).reset();
  await removeStoredToken(page);
});

async function removeStoredToken(page: Page): Promise<void> {
  if (!fs.existsSync(scimTokenPath)) {
    return;
  }
  await new ScimProvisioningPage(page).removeToken(readScimToken().name);
  deleteScimToken();
}
