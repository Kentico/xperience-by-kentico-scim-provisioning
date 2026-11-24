import { expect, type APIRequestContext } from "@playwright/test";
import { appBaseUrl, mockIdpBaseUrl } from "../shared/config";

// Client for the MockIdp control API (examples/MockIdp/Program.cs). MockIdp holds an IdP-side
// directory and pushes every change to DancingGoat's SCIM endpoint the way Okta or Entra do.
// Its configuration is global, so specs that use it run one at a time (`scim` project: 1 worker).

export type IdpProfile = "okta" | "entra" | "entra-aadOptscim062020";

export const idpProfiles: IdpProfile[] = [
  "okta",
  "entra",
  "entra-aadOptscim062020",
];

export interface ScimExchange {
  method: string;
  url: string;
  status: number;
  requestBody: unknown;
  responseBody: unknown;
  error?: string | null;
}

export interface IdpUser {
  id: string;
  userName: string;
  givenName?: string | null;
  familyName?: string | null;
  email?: string | null;
  active: boolean;
  assigned: boolean;
  scimId?: string | null;
}

export interface IdpGroup {
  id: string;
  displayName: string;
  members: string[];
  pushed: boolean;
  scimId?: string | null;
}

export interface ActionResult<T> {
  item: T;
  exchanges: ScimExchange[];
  ok: boolean;
  message?: string | null;
}

export interface IdpUserInput {
  userName?: string;
  givenName?: string;
  familyName?: string;
  email?: string;
}

export class MockIdp {
  constructor(private readonly request: APIRequestContext) {}

  // Points MockIdp at DancingGoat with the token and profile, and clears its directory and log
  async configure(profile: IdpProfile, token: string): Promise<void> {
    const response = await this.request.put(`${mockIdpBaseUrl}/api/config`, {
      data: {
        scimBaseUrl: `${appBaseUrl}/scim/v2`,
        token,
        profile: profile === "okta" ? "okta" : "entra",
        aadOptscim062020: profile === "entra-aadOptscim062020",
      },
    });
    expect(response.status(), await response.text()).toBe(200);
    await this.reset();
  }

  async reset(): Promise<void> {
    expect(
      (await this.request.post(`${mockIdpBaseUrl}/api/reset`)).status(),
    ).toBe(204);
    expect(
      (await this.request.delete(`${mockIdpBaseUrl}/api/log`)).status(),
    ).toBe(204);
  }

  async createUser(input: IdpUserInput): Promise<IdpUser> {
    const result = await this.send<IdpUser>("post", "/api/users", input);
    return result.item;
  }

  updateUser(id: string, input: IdpUserInput): Promise<ActionResult<IdpUser>> {
    return this.send("put", `/api/users/${id}`, input);
  }

  deleteUser(id: string): Promise<ActionResult<IdpUser>> {
    return this.send("delete", `/api/users/${id}`);
  }

  userAction(
    id: string,
    action: "assign" | "unassign" | "deactivate" | "reactivate",
  ): Promise<ActionResult<IdpUser>> {
    return this.send("post", `/api/users/${id}/${action}`);
  }

  async createGroup(displayName: string, members: string[]): Promise<IdpGroup> {
    const result = await this.send<IdpGroup>("post", "/api/groups", {
      displayName,
      members,
    });
    return result.item;
  }

  pushGroup(id: string): Promise<ActionResult<IdpGroup>> {
    return this.send("post", `/api/groups/${id}/push`);
  }

  renameGroup(
    id: string,
    displayName: string,
  ): Promise<ActionResult<IdpGroup>> {
    return this.send("put", `/api/groups/${id}`, { displayName });
  }

  addMember(groupId: string, userId: string): Promise<ActionResult<IdpGroup>> {
    return this.send("post", `/api/groups/${groupId}/members/${userId}`);
  }

  removeMember(
    groupId: string,
    userId: string,
  ): Promise<ActionResult<IdpGroup>> {
    return this.send("delete", `/api/groups/${groupId}/members/${userId}`);
  }

  deleteGroup(id: string): Promise<ActionResult<IdpGroup>> {
    return this.send("delete", `/api/groups/${id}`);
  }

  sync(): Promise<ActionResult<unknown>> {
    return this.send("post", "/api/sync");
  }

  private async send<T>(
    method: "post" | "put" | "delete",
    path: string,
    data?: unknown,
  ): Promise<ActionResult<T>> {
    const response = await this.request[method](`${mockIdpBaseUrl}${path}`, {
      data,
    });
    const text = await response.text();
    expect(response.ok(), `${method.toUpperCase()} ${path}: ${text}`).toBe(
      true,
    );
    return JSON.parse(text) as ActionResult<T>;
  }
}

// Asserts that an action sent SCIM requests and all of them succeeded; `methods` must all appear
export function expectExchanges(
  result: ActionResult<unknown>,
  ...methods: string[]
): void {
  const summary = result.exchanges
    .map((e) => `${e.method} ${new URL(e.url).pathname} ${e.status}`)
    .join("; ");
  const failed = result.exchanges.filter(
    (e) => e.status < 200 || e.status >= 300,
  );
  expect(
    failed,
    `failed SCIM exchanges: ${JSON.stringify(failed.map((e) => ({ url: e.url, status: e.status, body: e.responseBody })))}`,
  ).toHaveLength(0);
  expect(result.exchanges.length, summary).toBeGreaterThan(0);
  for (const method of methods) {
    expect(
      result.exchanges.map((e) => e.method),
      `${method} expected in: ${summary}`,
    ).toContain(method);
  }
}

// Profile-specific method for profile updates and (de)activation: Okta PUTs, Entra PATCHes
export function updateMethod(profile: IdpProfile): string {
  return profile === "okta" ? "PUT" : "PATCH";
}
