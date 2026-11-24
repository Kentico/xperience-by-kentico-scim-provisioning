import { defineConfig, devices } from "@playwright/test";
import {
  adminStorageStatePath,
  appBaseUrl,
  mockIdpBaseUrl,
  mockIdpWebServerCommand,
  webServerCommand,
  webServerTimeoutMs,
} from "./shared/config";

const isCi = !!process.env.CI;

export default defineConfig({
  testDir: ".",
  testIgnore: ["node_modules/**"],
  // Sign-in can spend 60 seconds waiting for the admin shell, plus form and test steps.
  timeout: 3 * 60_000,
  fullyParallel: true,
  forbidOnly: isCi,
  retries: isCi ? 2 : 0,
  workers: isCi ? 1 : undefined,
  reporter: [["list"], ["html", { open: "never" }]],
  use: {
    baseURL: appBaseUrl,
    trace: "retain-on-failure",
    screenshot: "only-on-failure",
  },

  projects: [
    {
      name: "live-site",
      use: { ...devices["Desktop Chrome"] },
      testMatch: /[\\/]live-site[\\/].*\.spec\.ts/,
    },
    {
      name: "admin-setup",
      use: { ...devices["Desktop Chrome"] },
      testMatch: /[\\/]admin[\\/]auth\.setup\.ts/,
    },
    {
      name: "admin-tests",
      use: {
        ...devices["Desktop Chrome"],
        storageState: adminStorageStatePath,
      },
      testMatch: /[\\/]admin[\\/].*\.spec\.ts/,
      dependencies: ["admin-setup"],
    },
    // SCIM lifecycle: MockIdp -> DancingGoat's SCIM endpoint, checked over SCIM and in the
    // administration. Runs after admin-tests (both change SCIM settings) with one worker: MockIdp's
    // configuration is global. scim-setup creates the shared token; scim-teardown removes it.
    {
      name: "scim-setup",
      use: {
        ...devices["Desktop Chrome"],
        storageState: adminStorageStatePath,
      },
      testMatch: /[\\/]scim[\\/]token\.setup\.ts/,
      dependencies: ["admin-setup", "admin-tests"],
      teardown: "scim-teardown",
    },
    {
      name: "scim-teardown",
      use: {
        ...devices["Desktop Chrome"],
        storageState: adminStorageStatePath,
      },
      testMatch: /[\\/]scim[\\/]token\.teardown\.ts/,
    },
    {
      name: "scim",
      use: {
        ...devices["Desktop Chrome"],
        storageState: adminStorageStatePath,
      },
      testMatch: /[\\/]scim[\\/].*\.spec\.ts/,
      dependencies: ["scim-setup"],
      fullyParallel: false,
      workers: 1,
    },
  ],

  webServer: [
    // Starts DancingGoat unless it is already running (locally). Readiness uses
    // /admin because the live site returns 500 until a license is installed.
    {
      command: webServerCommand,
      url: `${appBaseUrl}/admin`,
      timeout: webServerTimeoutMs,
      reuseExistingServer: !isCi,
      stdout: "pipe",
      // Admin security stamp checked on every request, so SCIM offboarding ends sessions at once (scim/sessions.spec.ts)
      env: {
        AdminSecurityStampValidatorOptions__ValidationInterval: "00:00:00",
      },
    },
    // Mock IdP, pointed at DancingGoat's SCIM endpoint
    {
      command: mockIdpWebServerCommand,
      url: `${mockIdpBaseUrl}/health`,
      timeout: webServerTimeoutMs,
      reuseExistingServer: !isCi,
      stdout: "pipe",
      env: { MockIdp__ScimBaseUrl: `${appBaseUrl}/scim/v2` },
    },
  ],
});
