import { expect, type Locator, type Page } from "@playwright/test";
import { adminBaseUrl, appBaseUrl } from "../shared/config";

// Sign-in, registration, and session state of a forms-authentication administration user in its own
// browser context. The forms are Xperience's (not owned by this repository).

function usernameInput(page: Page): Locator {
  return page
    .locator(
      'input[name="username"], input[name="userName"], input[type="email"]',
    )
    .filter({ visible: true })
    .first();
}

function passwordInput(page: Page): Locator {
  return page
    .locator('input[type="password"]')
    .filter({ visible: true })
    .first();
}

// Present on every administration page for a signed-in user, whatever their permissions
function adminShell(page: Page): Locator {
  return page.getByRole("link", { name: "Kentico Xperience logo" });
}

// Finishes registration from the invitation link (sets the password)
export async function register(
  page: Page,
  registrationPath: string,
  password: string,
): Promise<void> {
  await page.goto(`${appBaseUrl}${registrationPath}`);
  await passwordInput(page).fill(password);
  await page.getByRole("button", { name: /sign up/i }).click();
  await expect(adminShell(page).or(usernameInput(page))).toBeVisible({
    timeout: 60_000,
  });
}

export async function signIn(
  page: Page,
  userName: string,
  password: string,
): Promise<void> {
  await page.goto(adminBaseUrl);
  await expect(adminShell(page).or(usernameInput(page))).toBeVisible({
    timeout: 60_000,
  });
  if (await adminShell(page).isVisible()) {
    return;
  }
  await usernameInput(page).fill(userName);
  await passwordInput(page).fill(password);
  // The form posts in the background; wait for the answer before checking where it led
  const answered = page.waitForResponse(
    (response) => response.request().method() === "POST",
  );
  await page.getByRole("button", { name: /sign in|log in/i }).click();
  await answered;
}

export async function expectSignedIn(page: Page): Promise<void> {
  await expect(adminShell(page)).toBeVisible({ timeout: 60_000 });
  await expect(usernameInput(page)).toBeHidden();
}

// Reloads the current page and expects the sign-in form: the session has ended
export async function expectSignedOutAfterReload(page: Page): Promise<void> {
  await page.reload();
  await expect(usernameInput(page)).toBeVisible({ timeout: 60_000 });
  await expect(adminShell(page)).toBeHidden();
}

// A sign-in attempt that must fail (disabled user): the form stays
export async function expectSignInRejected(
  page: Page,
  userName: string,
  password: string,
): Promise<void> {
  await signIn(page, userName, password);
  await expect(usernameInput(page)).toBeVisible({ timeout: 30_000 });
  await expect(adminShell(page)).toBeHidden();
}
