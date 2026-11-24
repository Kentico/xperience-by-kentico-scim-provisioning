import { expect, type Locator, type Page } from "@playwright/test";
import { adminBaseUrl } from "../shared/config";
import { AdminShellPage } from "./adminShellPage";

// The SCIM Provisioning (Labs) application from src/Kentico.Xperience.Labs.ScimProvisioning.Admin:
// UIPages/ScimProvisioningApplication.cs (slug, name, Configuration category) and its child pages.
// Overview and the create-token dialog are this repository's React components (Client/src) and use
// data-testid attributes; listings and forms are built-in admin templates.
export const applicationSlug = "scim-provisioning";
export const applicationName = "SCIM Provisioning (Labs)";
const categoryName = "Configuration";

export type ScimSection =
  "overview" | "tokens" | "groups" | "managed-users" | "activity" | "settings";

const sectionHeadlines: Record<ScimSection, string> = {
  overview: "Overview",
  tokens: "Tokens",
  groups: "Groups",
  "managed-users": "Managed users",
  activity: "Activity",
  settings: "Settings",
};

export class ScimProvisioningPage {
  constructor(private readonly page: Page) {}

  // Navigates the way a user would: Configuration category, then the application tile.
  async gotoViaNavigation(): Promise<void> {
    const shell = new AdminShellPage(this.page);
    await shell.goto();
    await shell.openCategory(categoryName);

    await this.page
      .locator(`a[href$="/admin/${applicationSlug}"]`)
      .filter({ hasText: applicationName })
      .first()
      .click();

    await expect(this.page).toHaveURL(
      new RegExp(`/admin/${applicationSlug}(/overview)?$`, "i"),
    );
    await this.expectOverview();
  }

  async goto(section: ScimSection): Promise<void> {
    await this.page.goto(`${adminBaseUrl}/${applicationSlug}/${section}`);
    await expect(
      this.page.getByText(sectionHeadlines[section], { exact: true }).last(),
    ).toBeVisible({ timeout: 30_000 });
    if (section !== "overview" && section !== "settings") {
      await this.waitForListing();
    }
  }

  // Overview (Client/src/overview/ScimOverviewTemplate.tsx)

  get overview(): Locator {
    return this.page.getByTestId("scim-overview");
  }

  async expectOverview(): Promise<void> {
    await expect(this.overview).toBeVisible({ timeout: 30_000 });
    await expect(this.page.getByTestId("scim-base-url")).toContainText(
      "/scim/v2",
    );
  }

  overviewCount(caption: string): Locator {
    return this.page
      .getByTestId("scim-counts")
      .locator("> *")
      .filter({ hasText: caption });
  }

  // Listings (built-in LISTING template)

  // The listing renders either rows or its empty state once data is loaded
  async waitForListing(): Promise<void> {
    await expect(
      this.page
        .getByTestId("table-row")
        .first()
        .or(this.page.getByText("There are no records to display")),
    ).toBeVisible({ timeout: 30_000 });
  }

  row(text: string): Locator {
    return this.page.getByTestId("table-row").filter({ hasText: text });
  }

  cell(row: Locator, column: string): Locator {
    return row.getByTestId(`table-cell-${column}`);
  }

  // Invokes a row action and confirms its dialog
  async runRowAction(
    row: Locator,
    command: string,
    confirmLabel: string,
  ): Promise<void> {
    await row.getByTestId(`button-${command}`).click();
    const dialog = this.page.getByRole("dialog");
    await dialog
      .getByRole("button", { name: confirmLabel, exact: true })
      .click();
    await expect(dialog).toBeHidden();
  }

  // Tokens (create dialog: Client/src/tokens/ScimCreateTokenComponent.tsx)

  async openCreateTokenDialog(name: string, expiry = "1 year"): Promise<void> {
    await this.page.getByRole("button", { name: "Create token" }).click();
    const form = this.page.getByTestId("scim-create-token");
    // The admin loads the action component on first click; a cold dev server bundle can take longer than 5 s
    await expect(form).toBeVisible({ timeout: 30_000 });
    await form.getByRole("textbox").fill(name);
    await form.getByText(expiry, { exact: true }).click();
  }

  // Creates a token and returns the secret shown once; leaves the dialog open
  async createToken(name: string, expiry = "1 year"): Promise<string> {
    await this.openCreateTokenDialog(name, expiry);
    await this.page
      .getByRole("dialog")
      .getByRole("button", { name: "Create token" })
      .click();
    const created = this.page.getByTestId("scim-new-token");
    await expect(created).toBeVisible();
    const secret = /xpscim_[A-Za-z0-9]+_[A-Za-z0-9_-]+/.exec(
      await this.page.getByTestId("scim-new-token-value").innerText(),
    )?.[0];
    if (!secret) {
      throw new Error("The new token was not shown.");
    }
    return secret;
  }

  // Closes the "Token created" dialog; the page reloads to list the token
  async closeNewTokenDialog(): Promise<void> {
    await this.page.getByRole("button", { name: "Done" }).click();
    await expect(this.page.getByTestId("scim-new-token")).toBeHidden();
    await this.waitForListing();
  }

  // Revokes (when active) and deletes a token
  async removeToken(name: string): Promise<void> {
    await this.goto("tokens");
    const row = this.row(name);
    if ((await row.count()) === 0) {
      return;
    }
    if (await row.getByTestId("button-Revoke").isEnabled()) {
      await this.runRowAction(row, "Revoke", "Revoke");
      await expect(this.cell(row, "ScimTokenRevoked")).toHaveText("Revoked");
    }
    await this.runRowAction(row, "DeleteToken", "Delete");
    await expect(row).toHaveCount(0);
  }

  // Groups (map page: built-in EDIT template with a drop-down)

  async mapGroup(groupName: string, roleOption: string): Promise<void> {
    await this.goto("groups");
    await this.cell(this.row(groupName), "ScimGroupDisplayName").click();
    await expect(this.page.getByText(`Map role: ${groupName}`)).toBeVisible({
      timeout: 30_000,
    });
    // The built-in drop-down: a combobox that opens its options in a floating menu
    await this.page.getByRole("combobox").click();
    await this.page.getByText(roleOption, { exact: true }).click();
    await this.page.getByRole("button", { name: "Save" }).click();
    await expect(this.page.getByText(/Mapped group to role/)).toBeVisible();
  }

  // Settings (built-in EDIT template)

  get rateLimitInput(): Locator {
    return this.page.getByLabel("Rate limit (requests per minute per token)");
  }

  async saveSettings(): Promise<void> {
    await this.page.getByRole("button", { name: "Save" }).click();
    await expect(this.page.getByText("Settings saved.")).toBeVisible();
  }
}
