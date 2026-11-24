# Source plan: SCIM Provisioning (Labs) High-Level Prototype

Plain-text export of the Claude Docs plan (https://claude.ai/artifact/E31VrFJ2eLStEokmDysEfj), read 2026-11-24. Tables are flattened: each cell on its own line. `#1`/`#2` lines are headings. The design decisions in PLAN.md override this file where they differ.

#1 SCIM Provisioning (Labs): High-Level Prototype
 · 
#2 Summary
A Kentico Labs extension that adds a SCIM 2.0 service provider endpoint to an Xperience by Kentico application. Okta and Entra can then create, update, and deactivate administration users and manage their role membership, without waiting for the user to sign in. Offboarding is the feature customers ask for most, so it is built and tested first.
Goals
- Implement the SCIM 2.0 Users and Groups resources as defined in RFC 7643 and RFC 7644.
- Work with Okta and Microsoft Entra without IdP-specific configuration on the Xperience side.
- When the IdP deactivates a user, disable the Xperience user and end their admin sessions.
- Map IdP groups to existing Xperience roles.
- Work in Kentico SaaS as well as self-hosted.
Non-goals
- Provisioning website members. This covers administration users only.
- Replacing the existing admin SSO. SCIM handles the account lifecycle; OIDC still handles sign-in.
- Creating roles or permissions from IdP data.
- Optional SCIM features: Bulk, /Me, password changes, sorting, and enterprise extension attributes beyond what Okta and Entra send by default.
Proposed names (following the existing Labs conventions)
Item
Name
Repository
Xperience by Kentico Labs: SCIM Provisioning
Project / package
Kentico.Xperience.Labs.Scim.Admin
Admin application
SCIM Provisioning (Labs), under the Configuration category
Base URL
`https://<domain>/scim/v2`
#2 How SCIM fits with the existing admin SSO
SCIM and OIDC run side by side: SCIM owns the account lifecycle, and OIDC owns sign-in. They only work together if both use the same username for a person.
The IdP pushes account changes through the new endpoint. Sign-in still goes through the built-in OIDC route, which finds the same user by username.
Concern
Today (OIDC only)
With SCIM
Account creation
On first sign-in
When the user is assigned to the app in the IdP
Profile updates
On sign-in, only with `UserSynchronizationFrequency.Always`
Pushed by the IdP when the profile changes
Role assignment
From the role claim on sign-in (`FirstLogin` or `Always`)
Pushed through Groups membership
Deactivation
Manual: disable or delete the user in the Users application
IdP sends `active: false`; the extension disables the user
Ending active sessions
Admin cookie expires on its own
Extension updates the user's security stamp; the session ends at the next stamp check (30 minutes by default)
Rules for running both
- One matching key. The SCIM `userName` must equal the claim Xperience reads as the username on sign-in (`UserNameClaimName`, default `preferred_username`). In both Okta and Entra this usually means mapping both to the user principal name or work email. Users the extension creates are set to `UserIsExternal = true`, so the OIDC sign-in attaches to them instead of creating a second account.
- One source of truth for roles. If SCIM manages roles, set `UserSynchronizationFrequency` to `Never`, so a sign-in does not overwrite what SCIM assigned. If you keep claim-based role sync, run the extension in "lifecycle only" mode (Users, no Groups).
- Disabled means no new sign-in. Xperience blocks sign-in for a disabled user, so `UserEnabled = false` stops new sessions right away.
- Existing sessions end at the next stamp check. On deactivation the extension calls `AdminUserManager.UpdateSecurityStampAsync`. Xperience compares the stamp every 30 minutes by default. Customers who need faster offboarding can lower `AdminSecurityStampValidatorOptions.ValidationInterval`; zero checks every request, at a small cost per request.
- Accounts are still created on sign-in. Xperience always creates a user on first SSO sign-in, and this cannot be turned off. A user who signs in before SCIM provisions them gets an account with no roles (unless claim-based role sync assigns some), so they cannot use any applications. When SCIM later provisions that person, the extension adopts the existing account.
The extension supports two modes, set by an administrator on the admin UI Settings page. Lifecycle and roles is the default:
Mode
Resources
Use when
Lifecycle only
`/Users`
The customer already syncs roles from claims and only needs create and offboarding
Lifecycle and roles
`/Users`, `/Groups`
The customer wants the IdP to manage role membership without waiting for sign-in
#2 Standards scope
The extension implements the required parts of SCIM 2.0 and the optional parts that Okta and Entra rely on. Everything it does not support is declared in `/ServiceProviderConfig`, which is what "compliant" means for optional features.
Spec area
Reference
Support
Notes
Core User schema
RFC 7643 §4.1
Yes
`userName`, `name.givenName`, `name.familyName`, `emails`, `active`, `externalId`, `displayName`, `meta`
Core Group schema
RFC 7643 §4.2
Yes (roles mode)
`displayName`, `members`, `externalId`, `meta`
Enterprise User extension
RFC 7643 §4.3
Accepted, ignored
Not mapped; customers have not asked for extra attributes
Discovery endpoints
RFC 7644 §4
Yes
`/ServiceProviderConfig`, `/ResourceTypes`, `/Schemas`
Create (POST)
RFC 7644 §3.3
Yes
Returns 201 with `Location` header; 409 `uniqueness` on duplicate `userName`
Read and list (GET)
RFC 7644 §3.4
Yes
`ListResponse` with `totalResults`, `startIndex`, `itemsPerPage`
Filtering
RFC 7644 §3.4.2.2
Partial
`eq` on `userName`, `externalId`, `emails.value`, `displayName`; `and`. Other operators return 400 `invalidFilter`
Pagination
RFC 7644 §3.4.2.4
Yes
1-based `startIndex`, `count`, server max of 100
`attributes` / `excludedAttributes`
RFC 7644 §3.4.2.5
Yes
Entra requests groups with `excludedAttributes=members`
Sorting
RFC 7644 §3.4.2.3
No
`sort.supported: false`
Replace (PUT)
RFC 7644 §3.5.1
Yes
Read-only attributes in the body are ignored
Modify (PATCH)
RFC 7644 §3.5.2
Yes
`add`, `replace`, `remove`, with and without `path`, including value filters such as `members[value eq "42"]`
Delete
RFC 7644 §3.6
Yes
204; deletes the user (see Provisioning lifecycle)
Bulk
RFC 7644 §3.7
No
`bulk.supported: false`
ETags
RFC 7644 §3.14
No
`etag.supported: false`
Change password
RFC 7643 §5
No
Users authenticate through the IdP only
`/Me`
RFC 7644 §3.11
No
Returns 501
Errors
RFC 7644 §3.12
Yes
SCIM `Error` schema with `status`, `scimType`, `detail`
Requests and responses use `application/scim+json`. The endpoint also accepts `application/json`, since some clients send it.
#2 Endpoints and operations
All routes sit under `/scim/v2`, require the bearer token, and are excluded from the admin UI's cookie authentication and antiforgery checks.
Method
Path
Purpose
Typical caller
GET
`/ServiceProviderConfig`
Declares supported features
Both IdPs, at setup
GET
`/ResourceTypes`, `/Schemas`
Declares the User and Group resources and their attributes
Validators, some IdPs
GET
`/Users?filter=userName eq "…"`
Checks whether a user already exists before creating
Both IdPs, every create
GET
`/Users/{id}`
Reads one user
Both IdPs
POST
`/Users`
Creates a user
Both IdPs
PUT
`/Users/{id}`
Replaces a user's profile
Okta (profile updates)
PATCH
`/Users/{id}`
Updates attributes, including `active`
Both IdPs
DELETE
`/Users/{id}`
Removes a user
Entra, after hard delete
GET
`/Groups?filter=displayName eq "…"`
Finds a group before creating or linking
Both IdPs
GET
`/Groups/{id}`
Reads one group
Both IdPs
POST
`/Groups`
Links an IdP group to an Xperience role
Both IdPs (roles mode)
PATCH
`/Groups/{id}`
Adds or removes members, renames
Both IdPs (roles mode)
PUT
`/Groups/{id}`
Replaces a group
Rare
DELETE
`/Groups/{id}`
Unlinks the group and removes its role assignments
Both IdPs (roles mode)
For users, `{id}` is the Xperience `UserGUID`. For groups, it is a GUID the extension issues and stores on `ScimGroup`. Neither is the internal `UserID` or `RoleID`, so internal IDs stay out of the IdP.
#2 Data model mapping
SCIM Users map to Xperience `UserInfo` objects, with two custom columns added to `CMS_User`. SCIM Groups map to existing `RoleInfo` objects through the extension's own group tables.
User attributes
SCIM attribute
Xperience
Notes
`id`
`UserInfo.UserGUID`
Stable and unique; not the internal `UserID`
`externalId`
`UserScimExternalId` (custom column)
The IdP's own ID; stored, returned, filterable
`userName`
`UserInfo.UserName`
Must match the OIDC username claim. Unique, case-insensitive per RFC 7643
`name.givenName`
`UserInfo.FirstName`
`name.familyName`
`UserInfo.LastName`
`emails[primary eq true].value`
`UserInfo.Email`
Falls back to the first `work` email
`active`
`UserInfo.UserEnabled`
`false` disables the user
`displayName`
Computed
First and last name; ignored on write
`meta.created`, `meta.lastModified`
The user's created and last-modified columns
Exact column names to confirm
`groups`
Read-only
Computed from group membership; RFC 7643 makes it read-only on User
Every user the extension creates or adopts is set to `User``ScimManaged = true`. Users it creates are also set to `User``IsExternal = true`, so SSO sign-in attaches to them, and `UserAdministrationAccess = true`, which Xperience requires for admin access and for the user to show in the Users application.
Groups and roles
- A SCIM Group is linked to one Xperience role by `RoleID`, not by name. When an IdP creates a group whose `displayName` matches a role code name, the link is made automatically.
- When no role matches, the group is still accepted (201) and stored as unmapped. Membership is tracked but grants nothing until an administrator maps it in the admin UI. This keeps Okta "Push Groups" and Entra group sync from failing on a name mismatch.
- Name matching only runs for unmapped groups. Once a group is mapped, only an administrator can change its role, and an IdP rename (a `PATCH` or `PUT` to the same group `id`) only updates the stored display name.
- The extension never creates roles. This matches how the built-in claim-based role sync works.
- Mapping a group to the Administrator role is off by default and must be turned on by an administrator on the admin UI Settings page.
- A user keeps a role while any of their mapped groups grants it. Removing them from one group, or remapping the group to another role, only removes the old role when no other mapped group grants it.
Extension storage (proposed)
Object
Fields
Purpose
`CMS_User` custom columns
`UserScimExternalId` (text 255, nullable), `UserScimManaged` (boolean, default false)
Round-trips `externalId` and marks users the extension manages
`ScimGroup`
`ScimID`, `DisplayName`, `ExternalId`, `RoleID` (nullable), timestamps
A group the IdP has pushed, and its role mapping
`ScimGroupMember`
`ScimGroupID`, `UserID`
Binding used to return `members` and compute role grants
`ScimToken`
`Name`, `TokenHash`, `Prefix`, `ExpiresAt`, `LastUsedAt`, `Revoked`
Bearer tokens; only a hash is stored
`ScimRequestLog`
Time, method, path, status, resource ID, outcome
Audit trail with a retention limit; no request bodies
Installing and removing the custom columns
- On startup, the module installer adds the two fields to the User class definition only if they are missing. It merges with the existing definition, so customers' own custom user fields are kept. The supported API for changing a system class definition from code needs to be confirmed.
- The changed User class definition appears in Continuous Integration and deployment repository files. The setup guide should say this is expected.
- Uninstalling the package does not remove the columns. The readme explains how to remove them, along with the extension's own tables.
#2 Authentication of the SCIM client
The IdP authenticates with a long-lived bearer token that an administrator creates in the admin UI. Both Okta ("HTTP Header" auth) and Entra ("Secret Token") support this, so v1 needs no OAuth server.
- Creation. An administrator creates a named token in SCIM Provisioning (Labs). The token is 32 random bytes, encoded with a readable prefix (for example `xpscim_` plus an 8-character lookup prefix plus the secret). It is shown once.
- Storage. Only a SHA-256 hash and the lookup prefix are stored in `ScimToken`. Because the token is high-entropy random data, a fast hash is enough. This follows the same "secrets in the database" approach as headless channel API keys, so it works in SaaS without app settings.
- Validation. Look up by prefix, compare hashes in constant time, reject revoked or expired tokens with 401 and a `WWW-Authenticate: Bearer` header.
- Rotation. Several tokens can be active at once, so an administrator can add a new one, update the IdP, then revoke the old one.
- Last used. `LastUsedAt` is updated (at most once a minute) so administrators can spot unused tokens.
- Transport. HTTPS only. Requests over HTTP are rejected, not redirected.
- Rate limiting. A per-token limit using ASP.NET Core rate limiting, returning 429 with `Retry-After`. Entra's initial sync can send many requests in a short time, so the default should be generous.
OAuth 2.0 client credentials is a possible later addition. It is not needed for Okta or Entra compatibility.
#2 Provisioning lifecycle
Deactivation disables the Xperience user and updates their security stamp, so existing sessions end at the next stamp check. A SCIM `DELETE` deletes the Xperience user, which is safe: content they created or changed keeps its history and shows "(user deleted)" as the creator or modifier.
IdP event
SCIM request
Xperience action
User assigned to the app
`GET /Users?filter=userName eq "…"`, then `POST /Users`
Create an enabled `UserInfo` with admin access, `UserIsExternal = true`, and `UserScimManaged = true`
User assigned, account already exists
`GET` filter finds it
Adopt the existing user: set `UserScimManaged = true` and return it, so no duplicate is created
Profile changed
`PUT` (Okta) or `PATCH` (Entra)
Update first name, last name, email, username
User unassigned, disabled, or soft-deleted
`PATCH` with `active: false`
Set `UserEnabled = false`, update the security stamp, keep role assignments
User reactivated or reassigned
`PATCH` with `active: true`
Set `UserEnabled = true`
User hard-deleted (Entra)
`DELETE /Users/{id}`
Delete the `UserInfo` and its group memberships
Group pushed or assigned
`POST /Groups`
Create `ScimGroup`; map to a role if the name matches
Member added to group
`PATCH /Groups/{id}` `add members`
Add `ScimGroupMember`; add `UserRoleInfo` if the group is mapped
Member removed from group
`PATCH /Groups/{id}` `remove members[value eq "…"]`
Remove the binding; remove the role only if no other mapped group grants it
Group deleted or unassigned
`DELETE /Groups/{id}`
Remove the group and recompute roles for its members
Rules
- After a `DELETE`, `GET /Users/{id}` returns 404, as RFC 7644 requires.
- Adoption skips the built-in `administrator` account and any user listed in an exclusion setting.
- For roles that are mapped to at least one SCIM group, SCIM is the source of truth, and a manual assignment of that role can be removed on the next membership change. Roles with no mapping are never touched.
- Removing a role through Groups also updates the user's security stamp, so the removed permissions stop working at the next stamp check.
- Xperience requires at least one user with the Administrator role. A request that would disable, delete, or remove the role from the last one is rejected with 400 and `scimType: mutability`.
- Each write runs in a database transaction, so a failed request leaves no partial change.
#2 Okta and Entra compatibility
Both IdPs speak SCIM 2.0 but differ in which HTTP methods they use and how strictly they follow the PATCH format, so the endpoint has to accept both styles.
Behavior
Okta (custom app, App Integration Wizard)
Microsoft Entra (non-gallery enterprise app)
When changes are sent
When the change happens
Initial cycle, then incremental cycles about every 40 minutes; "Provision on demand" for one user
Profile updates
PUT, with a body built from the app's own GET response
PATCH
Deactivation
PUT with `active: false` (OIN-listed apps use PATCH)
PATCH with `active: false`
User DELETE
Never sent
Sent after the user is hard-deleted
Group updates
PUT (OIN-listed apps use PATCH)
PATCH; reads groups with `excludedAttributes=members`
Create payload extras
Includes a `password` attribute
None known
Known PATCH deviations
None significant
`active` as a string, flat attribute names, member removal values in the body; fixed by adding `?aadOptscim062020` to the Tenant URL
Token setting
Authentication mode: HTTP Header
Secret Token
What this means for the implementation
- `PUT /Users/{id}` must handle `active`, because custom Okta apps deactivate through PUT.
- `GET /Users/{id}` must return every attribute the extension supports. Okta builds its PUT from that response, so anything missing from GET can be cleared by the next PUT.
- `password` on create is ignored, not rejected.
- A small request normalizer runs before the PATCH engine. It accepts `"True"` and `"False"` for booleans, case-insensitive op names (`Add`, `Replace`), dotted attribute names in a pathless `value` object, and member removals listed in `value`. The PATCH engine itself stays spec-strict.
- Unknown query string parameters on any route, such as `aadOptscim062020`, are ignored. The setup guide tells Entra customers to add the flag anyway.
- Okta Integration Network and Entra gallery listings are not planned for the Lab. Customers set up a custom Okta app or a non-gallery Entra app.
Sources: Okta: SCIM update methods for AIW and OIN integrations, Microsoft: SCIM 2.0 compliance known issues, WorkOS: what Okta and Entra send to a SCIM endpoint, Entra cycle timing example
#2 Admin UI application
One global admin application, SCIM Provisioning (Labs) under Configuration, gives administrators the setup values, token management, group-to-role mapping, and an activity log. Only roles granted its permissions can open it; by default that is the Administrator role, since the app controls who can become an admin user.
Page
What it shows
Actions
Overview
Base URL to copy, current mode, counts of managed users, groups, and unmapped groups, time of the last request
Copy base URL
Tokens
Name, prefix, created, expires, last used, status
Create (secret shown once), revoke
Groups
IdP group name, mapped Xperience role, member count; unmapped groups listed first, and rows where the group name and role code name differ are flagged
Map or change role, unmap
Managed users
Users with `UserScimManaged` set: user name, SCIM ID (`UserGUID`), external ID, enabled, last change
Stop managing (clears the flag; the IdP adopts the user again on its next request)
Activity
Recent requests: time, method, path, status, resource, outcome
Filter by status and resource
Settings
Mode, Administrator mapping on or off, adoption exclusions, log retention days, rate limit
Save
Settings are stored in the database and owned by administrators, so they can be changed per environment in SaaS without a redeploy. A developer can set initial defaults in `appsettings.json`, which apply until an administrator saves the Settings page.
#2 High-level code sketch
The protocol code (schemas, filters, PATCH) is kept separate from the Xperience mapping code, so the SCIM layer can be tested on its own and the Xperience layer stays small. `IUserInfoProvider`, `IRoleInfoProvider`, `IUserRoleInfoProvider`, `UserInfo.UserEnabled`, and `UserInfo.UserAdministrationAccess` come from the Xperience API docs, and AdminUserManager.UpdateSecurityStampAsync from the forms authentication docs. Everything else below is proposed.
Project layout
<![CDATA[Kentico.Xperience.Labs.Scim.Admin/
  Protocol/        SCIM schemas, ListResponse, Error, filter parser, PATCH engine
  Normalization/   IScimRequestNormalizer, Entra and Okta normalizers
  Provisioning/    ScimUserService, ScimGroupService (Xperience mapping)
  Auth/            ScimBearerHandler, ScimTokenService
  Data/            ScimGroup, ScimGroupMember, ScimToken, ScimRequestLog
  Installation/    Module installer: object types, CMS_User custom columns
  Endpoints/       ScimEndpoints (route group for /scim/v2)
  Admin/           Admin UI application, pages, permissions]]>Registration in Program.cs
<![CDATA[builder.Services.AddKenticoLabsScim(builder.Configuration);
var app = builder.Build();
app.InitKentico();
// ...existing middleware...
app.UseKentico();
// Maps /scim/v2 with its own bearer auth scheme,
// no admin cookie auth and no antiforgery
app.MapKenticoLabsScim();]]>Endpoint mapping
<![CDATA[public static IEndpointRouteBuilder MapKenticoLabsScim(this IEndpointRouteBuilder routes)
{
    var scim = routes.MapGroup("/scim/v2")
        .RequireAuthorization(ScimDefaults.Policy)   // ScimBearer scheme
        .RequireRateLimiting(ScimDefaults.RateLimitPolicy)
        .AddEndpointFilter]]><()        // exceptions -> SCIM Error schema
        .AddEndpointFilter]]><();
    scim.MapGet("/ServiceProviderConfig", ScimDiscovery.ServiceProviderConfig);
    scim.MapGet("/ResourceTypes", ScimDiscovery.ResourceTypes);
    scim.MapGet("/Schemas", ScimDiscovery.Schemas);
    var users = scim.MapGroup("/Users");
    users.MapGet("/", UserEndpoints.List);        // filter, startIndex, count, attributes
    users.MapGet("/{id:guid}", UserEndpoints.Get);
    users.MapPost("/", UserEndpoints.Create);
    users.MapPut("/{id:guid}", UserEndpoints.Replace);
    users.MapPatch("/{id:guid}", UserEndpoints.Patch);
    users.MapDelete("/{id:guid}", UserEndpoints.Delete);
    // /Groups mapped the same way when Mode == LifecycleAndRoles
    return routes;
}]]>Deactivation path
< SetActiveAsync(Guid scimId, bool active)
{
    // SCIM id = UserGUID; only users the extension manages are addressable
    UserInfo user = userInfoProvider.Get(scimId);
    if (user is null || !user.GetBooleanValue("UserScimManaged", false))
    {
        throw ScimException.NotFound();
    }
    if (!active && await admins.IsLastEnabledAdministratorAsync(user))
    {
        throw ScimException.BadRequest("mutability",
            "Cannot disable the last enabled Administrator.");
    }
    if (user.UserEnabled != active)
    {
        user.UserEnabled = active;
        userInfoProvider.Set(user);
        if (!active)
        {
            // Existing admin cookies fail at the next security stamp check
            // (AdminSecurityStampValidatorOptions.ValidationInterval, 30 min default)
            var adminUser = await adminUserManager.FindByIdAsync(user.UserID.ToString());
            await adminUserManager.UpdateSecurityStampAsync(adminUser);
        }
    }
    return mapper.ToScim(user);
}]]>PATCH handling
- Read the body into a `PatchRequest` (schema `urn:ietf:params:scim:api:messages:2.0:PatchOp`).
- Run the registered normalizers (Entra, Okta) to turn known deviations into spec form.
- Apply each operation to an in-memory SCIM resource built from the current Xperience data.
- Validate the result (required attributes, read-only attributes unchanged, `userName` unique).
- Write the changes to Xperience in one transaction, then return the updated resource with 200.
Applying operations to an in-memory resource first means PUT and PATCH share the same validation and write code.
#2 Testing and compliance validation
Compliance is checked three ways: unit tests against the RFC examples, the IdP vendors' own validators, and end-to-end runs with real Okta and Entra tenants.
Level
What
Tool
Unit
Filter parser, PATCH engine, schema validation, error responses
xUnit with the request examples from RFC 7644
Unit
Normalizers
Captured Okta and Entra request bodies as fixtures
Integration
Full user and group lifecycle against a test database
`WebApplicationFactory` and a local Xperience instance
Integration
Installer on a project that already has custom user fields
Local Xperience instance with Continuous Integration enabled
Vendor validator
Entra request patterns
Microsoft's SCIM Validator (to confirm the current tool and URL)
Vendor validator
Okta request patterns
Okta's SCIM test suite from its developer docs (to confirm the current tool)
End to end
Okta custom app and Entra non-gallery app pointed at a test environment
Entra "Provision on demand", Okta assignment changes
End to end
Entra does not send a repeat update every cycle once `externalId` is stored and returned
Entra provisioning logs over several cycles
Acceptance checks
- Assigning a user in Okta and in Entra creates an enabled Xperience admin user who can then sign in with SSO, with no duplicate account.
- A user who signed in with SSO before being provisioned is adopted, not duplicated.
- Unassigning or disabling the user disables them in Xperience, and an open admin session ends at the next security stamp check.
- Reassigning the user enables the same account again.
- Adding and removing a group member adds and removes the mapped role, and a role granted by two groups stays until both are removed.
- A pushed group with no matching role appears as unmapped and grants nothing.
- Renaming a group in the IdP keeps its role mapping.
- The last enabled Administrator cannot be disabled through SCIM.
- A revoked token gets 401 on the next request.
- Installing the extension keeps existing custom user fields.
- Works the same in a Kentico SaaS environment as self-hosted.
#2 Decisions and open questions
All earlier questions are answered. Groups is in the first release, and group renames in the IdP keep the existing role mapping.
Question
Answer
Effect on the design
Groups in the first release
Yes. Admins change what a person can access in the IdP when their job changes
Lifecycle and roles is the default mode; a job change is a group membership change pushed over SCIM
Group renames
Supported. Groups are linked to roles by ID, so a rename in the IdP never changes the mapping
Name matching only runs for unmapped groups; administrators remap groups in the admin UI
Extra user data
Two custom columns on the extensible `CMS_User` table
`UserGUID` is the SCIM user ID; `UserScimExternalId` and `UserScimManaged` replace a separate user link table
Ending sessions
Admin auth uses ASP.NET Core Identity security stamp validation, every 30 minutes by default, configurable
Call `AdminUserManager.UpdateSecurityStampAsync` on deactivation and role removal
SSO matching
`UserInfo.UserIsExternal` marks an account that external sign-in attaches to
Set on every user the extension creates
Just-in-time creation
Always on; cannot be turned off. A user with no roles has no access
Adopt these accounts when SCIM provisions the person
Deleting users
Safe, except for the last Administrator. Content shows "(user deleted)" as creator or modifier
`DELETE` deletes the user; no delete setting
Extra attributes
Not needed. Offboarding is what customers ask for
Enterprise extension stays unmapped
Product roadmap
SCIM is not on the roadmap. The Lab is for gathering customer feedback
A native feature may need a new token and a database migration, so keep the Lab tables and columns simple and document their schema
Marketplace listings
Not worth it for a Lab
Customers use a custom Okta app or a non-gallery Entra app
Group rename example
- The IdP creates group "ContentEditors". No role exists, so it is stored as unmapped.
- An administrator creates a ContentEditors role and maps the group to it. Members get the role.
- The IdP renames the group to "ContentManagers". The stored name changes; the mapping to the ContentEditors role stays.
- An administrator creates a ContentManagers role and remaps the group to it. Members lose ContentEditors (unless another mapped group grants it) and get ContentManagers.
- The IdP renames the group back to "ContentEditors". The stored name changes; the mapping stays on ContentManagers and does not switch back.
Sources: Xperience docs: Administration external authentication, Xperience docs: Administration forms authentication, security stamp validation, Xperience API: Users, Xperience API: Roles, RFC 7643, RFC 7644
