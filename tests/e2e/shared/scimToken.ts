import fs from "node:fs";
import path from "node:path";

// The SCIM token the `scim` project uses: created in the administration by scim/token.setup.ts,
// removed (revoked and deleted) by scim/token.teardown.ts. Kept next to the admin storage state,
// which is gitignored.
export const scimTokenPath = path.resolve(
  __dirname,
  "../playwright/.auth/scim-token.json",
);

export interface StoredScimToken {
  name: string;
  token: string;
}

export function readScimToken(): StoredScimToken {
  return JSON.parse(fs.readFileSync(scimTokenPath, "utf8")) as StoredScimToken;
}

export function writeScimToken(value: StoredScimToken): void {
  fs.mkdirSync(path.dirname(scimTokenPath), { recursive: true });
  fs.writeFileSync(scimTokenPath, JSON.stringify(value), "utf8");
}

export function deleteScimToken(): void {
  fs.rmSync(scimTokenPath, { force: true });
}

// Prefix of every user name, group name, and token the SCIM e2e tests create, so setup can remove
// leftovers of an interrupted run before they reach the CI repository.
export const scimTestPrefix = "scim-e2e-";
