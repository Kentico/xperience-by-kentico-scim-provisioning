import { expect, type Locator, type Page } from "@playwright/test";
import { adminBaseUrl } from "../shared/config";

// The built-in Users application (/admin/users). Not owned by this repository: its selectors live
// here so an Xperience update that changes the markup is fixed in one place.
// Listing cells: table-cell-UserName, -Email, -UserCreated, -UserAdministrationAccess (role names),
// -UserEnabled (state: Active, Invited, Inactive).
export class UsersPage {
  constructor(private readonly page: Page) {}

  // The listing keeps the last search phrase across visits. It is cleared first, so the built-in
  // administrator row (always present) shows the unfiltered list; a search hides it once applied.
  async goto(search?: string): Promise<void> {
    await this.page.goto(`${adminBaseUrl}/users/list`);
    await this.waitForListing();
    const searchBox = this.page.getByPlaceholder("Search");
    if ((await searchBox.inputValue()) !== "") {
      await searchBox.fill("");
      await searchBox.press("Enter");
    }
    await expect(this.row("administrator")).toBeVisible({ timeout: 30_000 });
    if (search !== undefined) {
      await searchBox.fill(search);
      await searchBox.press("Enter");
      await expect(this.row("administrator")).toBeHidden({ timeout: 30_000 });
    }
  }

  async waitForListing(): Promise<void> {
    await expect(
      this.page
        .getByTestId("table-row")
        .first()
        .or(this.page.getByText("We couldn't find any matches")),
    ).toBeVisible({ timeout: 30_000 });
  }

  row(userName: string): Locator {
    return this.page.getByTestId("table-row").filter({
      has: this.page
        .getByTestId("table-cell-UserName")
        .getByText(userName, { exact: true }),
    });
  }

  cell(
    row: Locator,
    column: "Email" | "UserAdministrationAccess" | "UserEnabled",
  ): Locator {
    return row.getByTestId(`table-cell-${column}`);
  }

  // Opens the listing filtered to the user and checks the row
  async expectUser(
    userName: string,
    expected: {
      state?: string;
      roles?: string[];
      noRoles?: string[];
      email?: string;
    },
  ): Promise<void> {
    await this.goto(userName);
    const row = this.row(userName);
    await expect(row).toHaveCount(1);
    if (expected.state) {
      await expect(this.cell(row, "UserEnabled")).toHaveText(expected.state);
    }
    if (expected.email) {
      await expect(this.cell(row, "Email")).toHaveText(expected.email);
    }
    for (const role of expected.roles ?? []) {
      await expect(this.cell(row, "UserAdministrationAccess")).toContainText(
        role,
      );
    }
    for (const role of expected.noRoles ?? []) {
      await expect(
        this.cell(row, "UserAdministrationAccess"),
      ).not.toContainText(role);
    }
  }

  async expectNoUser(userName: string): Promise<void> {
    await this.goto(userName);
    await expect(this.row(userName)).toHaveCount(0);
  }

  // "New user" opens the invitation dialog: email (becomes the user name) and at least one role
  async invite(email: string, role: string): Promise<void> {
    await this.goto();
    await this.page.getByTestId("button-create").click();
    const dialog = this.page.getByRole("dialog");
    await expect(dialog.getByText("Send invitation")).toBeVisible({
      timeout: 30_000,
    });
    await dialog.getByRole("textbox").first().fill(email);
    await dialog.getByRole("combobox").click();
    await this.page.getByText(role, { exact: true }).last().click();
    // Close the multi-select menu before sending
    await dialog.getByText("Send invitation").click();
    await dialog.getByRole("button", { name: "Send", exact: true }).click();
    await expect(dialog).toBeHidden({ timeout: 30_000 });
  }

  // Deletes the user when it exists
  async deleteUser(userName: string): Promise<void> {
    await this.goto(userName);
    const row = this.row(userName);
    if ((await row.count()) === 0) {
      return;
    }
    await row.getByTestId("button-Delete").click();
    await this.page
      .getByRole("dialog")
      .getByRole("button", { name: "OK" })
      .click();
    await expect(row).toHaveCount(0, { timeout: 30_000 });
  }

  // Deletes every user whose name contains `text` (leftovers of interrupted runs)
  async deleteMatching(text: string): Promise<void> {
    await this.goto(text);
    const names = await this.page
      .getByTestId("table-cell-UserName")
      .filter({ hasText: text })
      .allInnerTexts();
    for (const name of names) {
      await this.deleteUser(name.trim());
    }
  }
}
