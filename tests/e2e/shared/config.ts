import fs from "node:fs";
import path from "node:path";

// Centralized test configuration. Every value has a local default and an
// environment variable override (used by CI and the Aspire AppHost).

const dancingGoatPath = path.resolve(
  __dirname,
  "../../../examples/DancingGoat",
);

// Default: the DancingGoat launch profile URL, so the randomized port set by
// repository setup is picked up without duplicating it here.
function launchProfileUrl(): string {
  const launchSettings = JSON.parse(
    fs.readFileSync(
      path.join(dancingGoatPath, "Properties/launchSettings.json"),
      "utf8",
    ),
  ) as { profiles: { DancingGoat: { applicationUrl: string } } };
  const url = launchSettings.profiles.DancingGoat.applicationUrl;
  return url.split(";")[0];
}

export const appBaseUrl = (
  process.env.DANCING_GOAT_BASE_URL ?? launchProfileUrl()
).replace(/\/$/, "");

export const adminBaseUrl = process.env.ADMIN_BASE_URL ?? `${appBaseUrl}/admin`;

// The repository's "administrator" account: its password hash is committed in the CI repository
// (examples/DancingGoat/App_Data/CIRepository/@global/cms.user), which every database restores.
export const adminUsername = "administrator";
export const adminPassword = "Pass@12345";

// Storage state written by the `admin-setup` project (admin/auth.setup.ts) and
// reused by `admin-tests`, so admin specs start signed in.
export const adminStorageStatePath = path.resolve(
  __dirname,
  "../playwright/.auth/admin.json",
);

export const webServerCommand =
  process.env.E2E_WEB_SERVER_COMMAND ??
  `dotnet run --project "${dancingGoatPath}"`;

export const webServerTimeoutMs = Number.parseInt(
  process.env.E2E_WEB_SERVER_TIMEOUT_MS ?? "180000",
  10,
);

// Mock identity provider (examples/MockIdp): sends Okta-style or Entra-style SCIM requests to
// DancingGoat, driven through its control API (/api/*). Port fixed by its launch profile.
export const mockIdpBaseUrl = (
  process.env.MOCK_IDP_BASE_URL ?? "http://localhost:44231"
).replace(/\/$/, "");

const mockIdpPath = path.resolve(__dirname, "../../../examples/MockIdp");

// --urls: CI sets ASPNETCORE_URLS for DancingGoat, which MockIdp would inherit otherwise
export const mockIdpWebServerCommand =
  process.env.MOCK_IDP_WEB_SERVER_COMMAND ??
  `dotnet run --project "${mockIdpPath}" --no-launch-profile -- --urls ${mockIdpBaseUrl}`;

// Mailpit (SMTP sink, localhost:1025 in Development and CI): its API reads the invitation emails the
// administration sends, so tests can register a forms-authentication user.
export const mailpitBaseUrl = (
  process.env.MAILPIT_BASE_URL ?? "http://localhost:8025"
).replace(/\/$/, "");
