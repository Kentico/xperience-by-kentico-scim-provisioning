import {
  expect,
  type APIRequestContext,
  type APIResponse,
} from "@playwright/test";
import { appBaseUrl } from "../shared/config";
import { scimTestPrefix } from "../shared/scimToken";

// Direct SCIM 2.0 requests to DancingGoat (/scim/v2), for checks the MockIdp does not cover
// (discovery, errors, auth) and for reading and cleaning up what the tests create.
export const scimBaseUrl = `${appBaseUrl}/scim/v2`;
export const scimContentType = "application/scim+json";

export const userSchema = "urn:ietf:params:scim:schemas:core:2.0:User";
export const groupSchema = "urn:ietf:params:scim:schemas:core:2.0:Group";
export const patchSchema = "urn:ietf:params:scim:api:messages:2.0:PatchOp";
export const errorSchema = "urn:ietf:params:scim:api:messages:2.0:Error";

export interface ScimUser {
  id: string;
  userName: string;
  active: boolean;
  externalId?: string;
  name?: { givenName?: string; familyName?: string };
  emails?: { value: string; primary?: boolean; type?: string }[];
  groups?: { value: string; display?: string }[];
}

export interface ScimGroup {
  id: string;
  displayName: string;
  members?: { value: string }[];
}

export interface ScimList<T> {
  totalResults: number;
  startIndex: number;
  itemsPerPage: number;
  Resources?: T[];
}

export interface ScimError {
  schemas: string[];
  status: string;
  scimType?: string;
  detail?: string;
}

type Resource = "Users" | "Groups";

export class ScimClient {
  constructor(
    private readonly request: APIRequestContext,
    private readonly token: string,
  ) {}

  headers(token: string | null = this.token): Record<string, string> {
    const headers: Record<string, string> = {
      "Content-Type": scimContentType,
      Accept: scimContentType,
    };
    if (token !== null) {
      headers.Authorization = `Bearer ${token}`;
    }
    return headers;
  }

  get(path: string, token?: string | null): Promise<APIResponse> {
    return this.request.get(`${scimBaseUrl}${path}`, {
      headers: this.headers(token),
    });
  }

  post(path: string, data: unknown): Promise<APIResponse> {
    return this.request.post(`${scimBaseUrl}${path}`, {
      headers: this.headers(),
      data,
    });
  }

  patch(path: string, data: unknown): Promise<APIResponse> {
    return this.request.patch(`${scimBaseUrl}${path}`, {
      headers: this.headers(),
      data,
    });
  }

  delete(path: string): Promise<APIResponse> {
    return this.request.delete(`${scimBaseUrl}${path}`, {
      headers: this.headers(),
    });
  }

  async getUser(id: string): Promise<ScimUser> {
    return json<ScimUser>(await this.get(`/Users/${id}`), 200);
  }

  async findUsers(userName: string): Promise<ScimUser[]> {
    const filter = encodeURIComponent(`userName eq "${userName}"`);
    const list = await json<ScimList<ScimUser>>(
      await this.get(`/Users?filter=${filter}`),
      200,
    );
    return list.Resources ?? [];
  }

  async getGroup(id: string): Promise<ScimGroup> {
    return json<ScimGroup>(await this.get(`/Groups/${id}`), 200);
  }

  // Deletes a user or group; already gone is fine
  async remove(resource: Resource, id: string): Promise<void> {
    const response = await this.delete(`/${resource}/${id}`);
    expect([204, 404], await response.text()).toContain(response.status());
  }

  // Deletes managed users and groups whose names start with the test prefix (or are listed), left by an
  // interrupted run. GET /Groups returns 404 in lifecycle-only mode, which leaves nothing to delete.
  async removeLeftovers(groupNames: string[] = []): Promise<void> {
    const groups = await this.listAll<ScimGroup>(
      "Groups",
      "excludedAttributes=members",
    );
    for (const group of groups) {
      if (
        group.displayName.startsWith(scimTestPrefix) ||
        groupNames.includes(group.displayName)
      ) {
        await this.remove("Groups", group.id);
      }
    }

    const users = await this.listAll<ScimUser>("Users");
    for (const user of users) {
      if (user.userName.startsWith(scimTestPrefix)) {
        await this.remove("Users", user.id);
      }
    }
  }

  private async listAll<T>(resource: Resource, query = ""): Promise<T[]> {
    const items: T[] = [];
    for (let startIndex = 1; ; startIndex += 100) {
      const response = await this.get(
        `/${resource}?startIndex=${startIndex}&count=100${query ? `&${query}` : ""}`,
      );
      if (response.status() === 404 && resource === "Groups") {
        return items;
      }
      const page = await json<ScimList<T>>(response, 200);
      const resources = page.Resources ?? [];
      items.push(...resources);
      if (resources.length === 0 || items.length >= page.totalResults) {
        return items;
      }
    }
  }
}

// Asserts the status and returns the JSON body
export async function json<T>(
  response: APIResponse,
  status: number,
): Promise<T> {
  const text = await response.text();
  expect(response.status(), `${response.url()}: ${text}`).toBe(status);
  return JSON.parse(text) as T;
}

// Asserts a SCIM Error response (RFC 7644 §3.12)
export async function expectScimError(
  response: APIResponse,
  status: number,
  scimType?: string,
): Promise<ScimError> {
  expect(response.headers()["content-type"]).toContain(scimContentType);
  const error = await json<ScimError>(response, status);
  expect(error.schemas).toContain(errorSchema);
  expect(error.status).toBe(String(status));
  if (scimType) {
    expect(error.scimType).toBe(scimType);
  }
  return error;
}

// Unique per run, so repeated runs never collide
export function runId(): string {
  return `${Date.now().toString(36)}${Math.floor(Math.random() * 1296)
    .toString(36)
    .padStart(2, "0")}`;
}
