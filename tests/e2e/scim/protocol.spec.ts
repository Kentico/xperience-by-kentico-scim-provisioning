import { expect, test, type Page } from "@playwright/test";
import { ScimProvisioningPage } from "../admin/scimProvisioningPage";
import { readScimToken, scimTestPrefix } from "../shared/scimToken";
import {
  ScimClient,
  expectScimError,
  json,
  runId,
  scimContentType,
  userSchema,
  type ScimList,
} from "./scimClient";

// Protocol-level checks against DancingGoat's /scim/v2 without the MockIdp: discovery, bearer
// authentication, rate limiting, and SCIM errors (spec 5 scenarios 1, 2, 10).
// The `scim` project runs one worker without fullyParallel, so tests run one at a time in file order
// (shared MockIdp configuration and SCIM settings); a failure does not skip the tests after it.

type Cleanup = (page: Page) => Promise<void>;

test.describe("SCIM protocol", () => {
  let cleanups: Cleanup[] = [];

  test.afterEach(async ({ page }) => {
    for (const cleanup of cleanups.reverse()) {
      await cleanup(page);
    }
    cleanups = [];
  });

  test("discovery documents", async ({ request }) => {
    const scim = new ScimClient(request, readScimToken().token);

    const configResponse = await scim.get("/ServiceProviderConfig");
    expect(configResponse.headers()["content-type"]).toContain(scimContentType);
    const config = await json<{
      schemas: string[];
      patch: { supported: boolean };
      bulk: { supported: boolean };
      filter: { supported: boolean; maxResults: number };
      changePassword: { supported: boolean };
      sort: { supported: boolean };
      etag: { supported: boolean };
      authenticationSchemes: { type: string }[];
    }>(configResponse, 200);
    expect(config.schemas).toContain(
      "urn:ietf:params:scim:schemas:core:2.0:ServiceProviderConfig",
    );
    expect(config.patch.supported).toBe(true);
    expect(config.filter.supported).toBe(true);
    expect(config.filter.maxResults).toBe(100);
    expect(config.bulk.supported).toBe(false);
    expect(config.sort.supported).toBe(false);
    expect(config.etag.supported).toBe(false);
    expect(config.changePassword.supported).toBe(false);
    expect(config.authenticationSchemes.map((s) => s.type)).toContain(
      "oauthbearertoken",
    );

    const resourceTypes = await json<
      ScimList<{ name: string; endpoint: string }>
    >(await scim.get("/ResourceTypes"), 200);
    expect(resourceTypes.Resources?.map((r) => r.endpoint).sort()).toEqual([
      "/Groups",
      "/Users",
    ]);

    const schemas = await json<ScimList<{ id: string }>>(
      await scim.get("/Schemas"),
      200,
    );
    const schemaIds = schemas.Resources?.map((s) => s.id) ?? [];
    expect(schemaIds).toContain(userSchema);
    expect(schemaIds).toContain("urn:ietf:params:scim:schemas:core:2.0:Group");

    // /Me is not supported
    expect((await scim.get("/Me")).status()).toBe(501);
  });

  test("bearer token: missing, wrong, and revoked tokens get 401", async ({
    page,
    request,
  }) => {
    const scim = new ScimClient(request, readScimToken().token);

    const missing = await scim.get("/Users", null);
    expect(missing.headers()["www-authenticate"]).toContain("Bearer");
    await expectScimError(missing, 401);

    const wrong = await scim.get("/Users", "xpscim_invalid0_secret");
    expect(wrong.headers()["www-authenticate"]).toContain("Bearer");
    await expectScimError(wrong, 401);

    // A token works until it is revoked; the next request gets 401
    const admin = new ScimProvisioningPage(page);
    const name = `${scimTestPrefix}revoke-${runId()}`;
    cleanups.push((cleanupPage) =>
      new ScimProvisioningPage(cleanupPage).removeToken(name),
    );
    await admin.goto("tokens");
    const token = await admin.createToken(name);
    await admin.closeNewTokenDialog();
    expect((await scim.get("/Users", token)).status()).toBe(200);

    const row = admin.row(name);
    await admin.runRowAction(row, "Revoke", "Revoke");
    await expect(admin.cell(row, "ScimTokenRevoked")).toHaveText("Revoked");
    await expectScimError(await scim.get("/Users", token), 401);
  });

  test("rate limit: 429 with Retry-After over the per-token limit", async ({
    page,
    request,
  }) => {
    const scim = new ScimClient(request, readScimToken().token);
    const admin = new ScimProvisioningPage(page);
    const limit = 5;

    // A token of its own, so the shared token's window is not used up
    const name = `${scimTestPrefix}rate-${runId()}`;
    cleanups.push((cleanupPage) =>
      new ScimProvisioningPage(cleanupPage).removeToken(name),
    );
    await admin.goto("tokens");
    const token = await admin.createToken(name);
    await admin.closeNewTokenDialog();

    await admin.goto("settings");
    const original = await admin.rateLimitInput.inputValue();
    cleanups.push(async (cleanupPage) => {
      const cleanupAdmin = new ScimProvisioningPage(cleanupPage);
      await cleanupAdmin.goto("settings");
      await cleanupAdmin.rateLimitInput.fill(original);
      await cleanupAdmin.saveSettings();
    });
    await admin.rateLimitInput.fill(String(limit));
    await admin.saveSettings();

    for (let i = 0; i < limit; i++) {
      expect((await scim.get("/ServiceProviderConfig", token)).status()).toBe(
        200,
      );
    }
    const limited = await scim.get("/ServiceProviderConfig", token);
    expect(Number(limited.headers()["retry-after"])).toBeGreaterThan(0);
    await expectScimError(limited, 429);
  });

  test("errors: invalid filter, unknown id, duplicate userName, unknown query parameters", async ({
    request,
  }) => {
    const scim = new ScimClient(request, readScimToken().token);
    const userName = `${scimTestPrefix}${runId()}-dup@example.com`;

    await expectScimError(
      await scim.get(`/Users?filter=${encodeURIComponent('userName co "x"')}`),
      400,
      "invalidFilter",
    );
    await expectScimError(
      await scim.get("/Users/2a4c3f4e-0000-4000-8000-000000000000"),
      404,
    );
    await expectScimError(
      await scim.get("/Groups/2a4c3f4e-0000-4000-8000-000000000000"),
      404,
    );

    const body = {
      schemas: [userSchema],
      userName,
      name: { givenName: "Dana", familyName: "Duplicate" },
      emails: [{ value: userName, type: "work", primary: true }],
      active: true,
    };
    const created = await json<{ id: string }>(
      await scim.post("/Users", body),
      201,
    );
    try {
      await expectScimError(await scim.post("/Users", body), 409, "uniqueness");

      // Entra's flag on the Tenant URL is ignored, as are other unknown parameters
      const filtered = await json<ScimList<{ id: string }>>(
        await scim.get(
          `/Users?filter=${encodeURIComponent(`userName eq "${userName}"`)}&aadOptscim062020`,
        ),
        200,
      );
      expect(filtered.totalResults).toBe(1);
      expect(filtered.Resources?.[0]?.id).toBe(created.id);
      expect(
        (await scim.get(`/Users/${created.id}?aadOptscim062020`)).status(),
      ).toBe(200);
    } finally {
      await scim.remove("Users", created.id);
    }
  });
});
