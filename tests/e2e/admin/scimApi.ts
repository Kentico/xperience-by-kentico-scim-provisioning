import { expect, type APIRequestContext } from "@playwright/test";
import { appBaseUrl } from "../shared/config";

// Direct SCIM 2.0 calls to DancingGoat's /scim/v2 endpoint with a token created in the
// administration, so admin tests can create the users and groups they list, and clean them up.
export const scimBaseUrl = `${appBaseUrl}/scim/v2`;

const userSchema = "urn:ietf:params:scim:schemas:core:2.0:User";
const groupSchema = "urn:ietf:params:scim:schemas:core:2.0:Group";
const patchSchema = "urn:ietf:params:scim:api:messages:2.0:PatchOp";

export interface ScimUserInput {
  userName: string;
  givenName: string;
  familyName: string;
  externalId?: string;
  active?: boolean;
}

export class ScimApi {
  private readonly userIds = new Set<string>();
  private readonly groupIds = new Set<string>();

  constructor(
    private readonly request: APIRequestContext,
    private readonly token: string,
  ) {}

  private get headers(): Record<string, string> {
    return {
      Authorization: `Bearer ${this.token}`,
      "Content-Type": "application/scim+json",
      Accept: "application/scim+json",
    };
  }

  // Creates (or adopts) a user; returns its SCIM id
  async createUser(user: ScimUserInput): Promise<string> {
    const response = await this.request.post(`${scimBaseUrl}/Users`, {
      headers: this.headers,
      data: {
        schemas: [userSchema],
        userName: user.userName,
        externalId: user.externalId,
        active: user.active ?? true,
        name: { givenName: user.givenName, familyName: user.familyName },
        emails: [{ value: user.userName, type: "work", primary: true }],
      },
    });
    expect(response.status(), await response.text()).toBe(201);
    const id = ((await response.json()) as { id: string }).id;
    this.userIds.add(id);
    return id;
  }

  async createGroup(displayName: string, memberIds: string[]): Promise<string> {
    const response = await this.request.post(`${scimBaseUrl}/Groups`, {
      headers: this.headers,
      data: {
        schemas: [groupSchema],
        displayName,
        members: memberIds.map((value) => ({ value })),
      },
    });
    expect(response.status(), await response.text()).toBe(201);
    const id = ((await response.json()) as { id: string }).id;
    this.groupIds.add(id);
    return id;
  }

  async deactivateUser(id: string): Promise<void> {
    const response = await this.request.patch(`${scimBaseUrl}/Users/${id}`, {
      headers: this.headers,
      data: {
        schemas: [patchSchema],
        Operations: [{ op: "replace", path: "active", value: false }],
      },
    });
    expect(response.status(), await response.text()).toBe(200);
  }

  async getUserStatus(id: string): Promise<number> {
    const response = await this.request.get(`${scimBaseUrl}/Users/${id}`, {
      headers: this.headers,
    });
    return response.status();
  }

  // Deletes a managed user or a group left over by an earlier, interrupted run (fixed demo names)
  async deleteLeftover(
    resource: "Users" | "Groups",
    attribute: "userName" | "displayName",
    value: string,
  ): Promise<void> {
    const filter = encodeURIComponent(`${attribute} eq "${value}"`);
    const response = await this.request.get(
      `${scimBaseUrl}/${resource}?filter=${filter}`,
      { headers: this.headers },
    );
    expect(response.status(), await response.text()).toBe(200);
    const list = (await response.json()) as { Resources?: { id: string }[] };
    for (const { id } of list.Resources ?? []) {
      const deleted = await this.request.delete(
        `${scimBaseUrl}/${resource}/${id}`,
        { headers: this.headers },
      );
      expect(deleted.status()).toBe(204);
    }
  }

  // Sends a request with a wrong token (401), for activity log demos
  async sendUnauthorized(): Promise<void> {
    const response = await this.request.get(`${scimBaseUrl}/Users`, {
      headers: { ...this.headers, Authorization: "Bearer xpscim_invalid0_x" },
    });
    expect(response.status()).toBe(401);
  }

  // Deletes everything this instance created (groups first, then users); missing ones are fine
  async cleanUp(): Promise<void> {
    for (const id of this.groupIds) {
      const response = await this.request.delete(
        `${scimBaseUrl}/Groups/${id}`,
        {
          headers: this.headers,
        },
      );
      expect([204, 404]).toContain(response.status());
    }
    this.groupIds.clear();

    for (const id of this.userIds) {
      const response = await this.request.delete(`${scimBaseUrl}/Users/${id}`, {
        headers: this.headers,
      });
      expect([204, 404]).toContain(response.status());
    }
    this.userIds.clear();
  }
}

// Short unique suffix so parallel or repeated runs don't collide
export function uniqueSuffix(): string {
  return `${Date.now().toString(36)}${Math.floor(Math.random() * 1296)
    .toString(36)
    .padStart(2, "0")}`;
}
