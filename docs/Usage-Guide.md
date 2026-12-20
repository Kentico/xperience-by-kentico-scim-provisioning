# Usage Guide

SCIM Provisioning (Labs) adds a [SCIM 2.0](https://datatracker.ietf.org/doc/html/rfc7644) service provider endpoint to an Xperience by Kentico application. An identity provider (IdP) such as Okta or Microsoft Entra ID uses it to create, update, disable, and delete **administration users** and to manage their **role membership** through groups. Website members are not covered.

SCIM handles the account lifecycle. Sign-in still goes through Xperience's [administration external authentication](https://docs.kentico.com/documentation/developers-and-admins/configuration/users/administration-registration-and-authentication/administration-external-authentication) (OIDC) or forms authentication.

For diagrams of the admin workflows, the request pipeline, and the data model, see [How It Works](./How-It-Works.md).

> **Verification status.** The library is tested end to end against a local mock IdP that sends Okta-style and Entra-style requests, including their known quirks (`examples/MockIdp`). It has **not yet been verified** against real Okta or Entra tenants, their SCIM validators, or Kentico SaaS. The Okta and Entra steps below follow the vendors' documentation.

## Installation

Add the package to your Xperience by Kentico application:

```powershell
dotnet add package Kentico.Xperience.Labs.ScimProvisioning.Admin
```

The `.Admin` package depends on `Kentico.Xperience.Labs.ScimProvisioning`, so both are installed.

Register the services and map the endpoint in `Program.cs`:

```csharp
using Kentico.Xperience.Labs.ScimProvisioning;

builder.Services.AddScimProvisioning(builder.Configuration);

// ...

app.UseKentico();

// ...

app.Kentico().MapRoutes();
app.MapScimProvisioning();
```

- `MapScimProvisioning()` maps the endpoint under `/scim/v2`. Call it after `app.UseKentico()`.
- The SCIM routes use their own bearer token scheme. They do not change the default authentication scheme, the admin cookie, or antiforgery, and need no `UseRateLimiter()`.
- On first start the library creates its database objects: the "Kentico Labs - SCIM Provisioning" module (code name `CMS.Labs.ScimProvisioning`, see [Module classes in the administration](#module-classes-in-the-administration)), five classes (`KenticoLabsScimProvisioning.*`) with their tables (`KenticoLabsScimProvisioning_ScimGroup`, `KenticoLabsScimProvisioning_ScimGroupMember`, `KenticoLabsScimProvisioning_ScimToken`, `KenticoLabsScimProvisioning_ScimRequestLog`, `KenticoLabsScimProvisioning_ScimSettings`), and two custom columns on the user class (`UserScimExternalId`, `UserScimManaged`). It creates only what is missing and keeps your own custom user fields.

## Configuration

`appsettings.json` (all optional):

```json
{
  "KenticoLabsScimProvisioning": {
    "RequireHttps": true,
    "AdoptLocalAccounts": false,
    "Mode": "LifecycleAndRoles",
    "AllowAdministratorRoleMapping": false,
    "AdoptionExclusions": [],
    "LogRetentionDays": 30,
    "RateLimitPerMinute": 600
  }
}
```

- `RequireHttps` always applies. Requests over HTTP get `403` (no redirect). Set it to `false` only for local development.
- **Behind a proxy or load balancer that ends HTTPS** (for example Azure Application Gateway, Front Door, Cloudflare, or nginx), the proxy calls the application over HTTP. Unless the application trusts the proxy's `X-Forwarded-Proto` header, every SCIM request looks like HTTP and gets `403`. Configure [forwarded headers](https://learn.microsoft.com/aspnet/core/host-and-deploy/proxy-load-balancer) with your proxy in `KnownProxies` or `KnownNetworks`, instead of turning `RequireHttps` off. The same setting makes the SCIM base URL correct.
- `AdoptLocalAccounts` always applies. See [Adoption of existing accounts](#adoption-of-existing-accounts).
- The other values are defaults. Once an administrator saves the **Settings** page, the saved values apply instead. Each instance caches the settings for 30 seconds.

## Administration

The **SCIM Provisioning (Labs)** application is in the **Configuration** category. By default only the Administrator role can use it. Its permissions:

| Permission | Allows |
| --- | --- |
| View | open the application |
| Update | create, revoke, and delete tokens, map and unmap groups, stop managing users, save settings |

> **Treat Update as administrator access.** A user with Update can allow mapping to the Administrator role and map a group to it. They can also create a token and give it to any SCIM client, which can create users and give them any role that a group name matches. Grant Update only to roles you would trust with the Administrator role. The same applies in the IdP: whoever manages the Xperience app's users and groups there decides who gets which role.

Pages:

| Page | What it does |
| --- | --- |
| Overview | the SCIM base URL to give the IdP (`https://<your domain>/scim/v2`), mode, counts, time of the last request |
| Tokens | create a token (name, expiry 90, 180, or 365 days, or none). The token is shown **once**; copy it into the IdP. Several tokens can be active at once, so you can rotate: create a new one, update the IdP, revoke the old one. A revoked token gets `401` on its next request |
| Groups | IdP groups and the role each one grants. Unmapped groups are listed first. Select a group to map it to a role or change the mapping |
| Managed users | users the IdP manages. **Stop managing** clears the link (the user and its roles stay); the IdP adopts the user again on its next create request |
| Activity | log of SCIM requests (no bodies, no tokens), newest first, kept for the retention days |
| Settings | mode, Administrator role mapping, adoption exclusions, log retention, rate limit |

### Module classes in the administration

The library's module, **Kentico Labs - SCIM Provisioning**, uses the code name `CMS.Labs.ScimProvisioning`. The `CMS` prefix keeps Xperience's code generator (`--kxp-codegen`) from generating C# classes in your project that duplicate the Info classes the package already ships.

Xperience therefore treats it as a default system module: in the **Modules** application its settings are read-only, and its **Classes** tab hides the library's classes outside development mode (`CMSDevelopmentMode` application setting). An empty **Classes** tab does not mean the tables or object types are missing. Manage SCIM through the **SCIM Provisioning (Labs)** application. Keep the module code name unchanged.

### Modes

| Mode | Resources | Use when |
| --- | --- | --- |
| Lifecycle and roles (default) | `/Users`, `/Groups` | the IdP should manage role membership |
| Lifecycle only | `/Users` | you already sync roles from sign-in claims and only need account creation and offboarding. `/Groups` returns `404` |

### Group mapping

- A group the IdP pushes is mapped to the role whose **code name** equals the group name (for example, group `DancingGoat.ArticleReviewer` → role with that code name). This happens without a review in Xperience: anyone who can create groups for the app in the IdP can grant any role this way. Other groups are stored as unmapped and grant nothing until you map them on the Groups page.
- Mapping is by role ID, so a group renamed in the IdP keeps its role. Name matching runs only for unmapped groups.
- For every role that at least one group maps to, SCIM is the source of truth: a user has the role exactly when they belong to a mapped group that grants it. A manual assignment of such a role can be removed on the next membership change. Roles with no mapping are never touched.
- A role granted by two groups stays until the user leaves both.
- Groups are never mapped to the Administrator role unless **Allow mapping groups to the Administrator role** is on. Anyone who controls such a group in the IdP can then create administrators.
- The library never creates roles. Create them in the **Roles** application first.

## Provisioning behavior

| IdP event | SCIM request | Xperience |
| --- | --- | --- |
| user assigned | `GET /Users?filter=userName eq "…"`, then `POST /Users` | creates an enabled user with administration access, `UserIsExternal` set, and managed by SCIM. A `password` attribute is ignored |
| user assigned, account exists | `POST /Users` with the same `userName` | adopts the existing user (no duplicate). See [Adoption of existing accounts](#adoption-of-existing-accounts) |
| profile changed | `PUT` (Okta) or `PATCH` (Entra) | updates first name, last name, email, user name |
| user unassigned or disabled | `active: false` | disables the user and updates its security stamp; roles stay |
| user reactivated | `active: true` | enables the same user |
| user deleted (Entra) | `DELETE /Users/{id}` | deletes the user and its group memberships. Content keeps its history |
| group pushed | `POST /Groups` | stores the group; maps it when its name matches a role code name |
| member added or removed | `PATCH` or `PUT /Groups/{id}` | adds or removes the mapped role; removal updates the security stamp |
| group deleted | `DELETE /Groups/{id}` | removes the group and recomputes its members' roles |

- The SCIM user ID is the user's GUID. Only users managed by SCIM are visible over SCIM.
- Xperience requires a unique, valid email for administration users: a duplicate email gets `409`, an invalid one `400`.
- The last enabled user with the Administrator role cannot be disabled, deleted, or lose that role through SCIM (`400`, `scimType: mutability`).
- Each write runs in one database transaction.

### Adoption of existing accounts

When the IdP creates a user whose `userName` already belongs to an account SCIM does not manage, the library adopts that account instead of creating a second one.

- Accounts created by SSO sign-in (`UserIsExternal` set) are adopted.
- Accounts that sign in with a local password are not adopted (`409`), unless `AdoptLocalAccounts` is `true` in configuration. This stops a SCIM client from taking over an existing local administrator: with a changed email it could request a password reset.
- Even when local accounts are adopted, SCIM never changes their email. Other profile changes apply.
- The built-in `administrator` and users in **Adoption exclusions** are never adopted (`409`).

## Set up Okta

> Not yet verified against a real Okta tenant.

1. In the Okta Admin Console, create a custom app integration (App Integration Wizard) for Xperience, or use the app you already use for admin SSO, and enable **SCIM provisioning** on it.
1. **Provisioning** → **Integration**:
   - **SCIM connector base URL**: the base URL from the Overview page, for example `https://www.example.com/scim/v2`
   - **Unique identifier field for users**: `userName`
   - **Supported provisioning actions**: Push New Users, Push Profile Updates, Push Groups
   - **Authentication Mode**: HTTP Header; **Authorization**: the token from the Tokens page
1. **Provisioning** → **To App**: enable Create Users, Update User Attributes, Deactivate Users.
1. Map the Okta attribute that Xperience reads as the user name on SSO sign-in to `userName` (see [Run alongside admin SSO](#run-alongside-admin-sso)).
1. Assign users, and use **Push Groups** for the groups that should grant roles.

Okta sends profile changes and deactivation as `PUT` built from its last `GET`, never deletes users, and updates groups with `PUT`. The endpoint handles all of these.

## Set up Microsoft Entra ID

> Not yet verified against a real Entra tenant.

1. In the Microsoft Entra admin center, **Enterprise applications** → **New application** → **Create your own application** → "Integrate any other application you don't find in the gallery (Non-gallery)". You can also use the enterprise application of your admin SSO registration.
1. **Provisioning** → **Get started** → **Provisioning Mode**: Automatic.
1. **Admin Credentials**:
   - **Tenant URL**: the base URL with the flag that turns on Entra's spec-compliant PATCH, for example `https://www.example.com/scim/v2?aadOptscim062020`
   - **Secret Token**: the token from the Tokens page
   - **Test Connection**
1. **Mappings**: map the Entra attribute that Xperience reads as the user name on SSO sign-in (usually `userPrincipalName`) to `userName`. Keep `emails[type eq "work"].value`, `name.givenName`, `name.familyName`, `active`, and `externalId`; other attributes are ignored. Keep the group mapping (`displayName`, `members`) unless you use Lifecycle only mode.
1. **Users and groups**: assign the users and the groups that should grant roles.
1. Set **Provisioning Status** to On. Entra runs an initial cycle, then incremental cycles about every 40 minutes. **Provision on demand** sends one user right away.

The endpoint also accepts Entra's requests without `?aadOptscim062020` (string `"True"`/`"False"`, capitalized operations, dotted attribute names, member removals in `value`).

## Run alongside admin SSO

SCIM owns the account; OIDC owns sign-in. They work together when both use the same user name.

- **One matching key.** The SCIM `userName` must equal the claim Xperience reads as the user name on sign-in (`UserNameClaimName`, default `preferred_username`). Map both to the user principal name or work email. Users the library creates have `UserIsExternal` set, so SSO sign-in attaches to them instead of creating a second account.
- **One source of truth for roles.** If SCIM manages roles, keep `UserSynchronizationFrequency` at `Never` (the default) so sign-in does not overwrite them. If you sync roles from claims (`FirstLogin` or `Always`), use Lifecycle only mode.
- **Accounts created on sign-in are adopted.** Xperience creates a user on the first SSO sign-in, which cannot be turned off. Such a user has no roles until SCIM provisions the person; the library then adopts the existing account.
- **Disabled users cannot sign in.** Xperience blocks sign-in for a disabled user.

## Offboarding and open sessions

Deactivation disables the user and writes a new security stamp. Removing a role through groups also writes a new stamp. Deleting a user removes the account the session belongs to (not covered by the end-to-end tests). Other changes (name, email, user name, adoption, added roles) keep the stamp, so open sessions continue. Xperience's administration compares the stamp in the session cookie with the database at an interval, 30 minutes by default, and signs the user out when it differs.

What the end-to-end tests show (forms authentication, DancingGoat):

- A **disabled** user's open session ended on the next request even with the default 30-minute interval.
- A **removed role** ended the session on the next request only with the interval set to zero. With the default interval, expect up to 30 minutes.

For faster offboarding, lower the interval. Zero checks every request, at a small cost per request:

```csharp
using Kentico.Xperience.Admin.Base.Authentication;

builder.Services.Configure<AdminSecurityStampValidatorOptions>(options =>
    options.ValidationInterval = TimeSpan.Zero);
```

## Continuous Integration

If you use Xperience [Continuous Integration](https://docs.kentico.com/documentation/developers-and-admins/ci-cd/continuous-integration), the library's module, its classes, and the changed user class (`cms.user` with the two new columns) are serialized like other objects; commit them. Tokens, groups, the request log, and settings are never serialized (tokens must not reach source control). Users the IdP creates are ordinary users and are serialized if your repository includes users; treat them as environment data.

## Limitations

| Area | Support |
| --- | --- |
| Filtering | `eq`, combined with up to 3 `and`, on `userName`, `externalId`, `emails.value`, `displayName` (groups) and a few more user attributes. Other operators and grouping parentheses return `400 invalidFilter` |
| Request size | filters and PATCH paths up to 512 characters; bodies up to 1 MB (`413`); PATCH requests up to 100 operations, each `value` array up to 1000 items (`400 invalidValue`). Sized for what Okta and Entra send; report a real request that goes over |
| Request log | a rejected request (`401`, `403`, `429`) is logged once per client and minute; the next entry counts the ones skipped |
| Pagination | 1-based `startIndex`, `count` up to 100 |
| Sorting, ETags, Bulk, change password | not supported (declared in `/ServiceProviderConfig`) |
| `/Me` | returns `501` |
| Enterprise User extension | accepted, ignored |
| Other user attributes (`title`, `phoneNumbers`, …) | ignored |
| Authentication | bearer tokens only; no OAuth 2.0 client credentials |
| Base URL | built from the request; behind a proxy it is correct only with forwarded headers configured |
| Web farm | settings changes reach other instances within 30 seconds |
| Kentico SaaS | not verified |

## Uninstall

1. Remove the IdP's provisioning configuration and revoke the tokens.
1. Remove `AddScimProvisioning` and `MapScimProvisioning` from `Program.cs`, remove the package, and deploy. The library recreates its schema on start, so do this before the next step.
1. Back up the database, then remove the schema. The script below has not been tested on customer databases; review it first.

```sql
-- Library tables
DROP TABLE IF EXISTS [KenticoLabsScimProvisioning_ScimGroupMember];
DROP TABLE IF EXISTS [KenticoLabsScimProvisioning_ScimGroup];
DROP TABLE IF EXISTS [KenticoLabsScimProvisioning_ScimToken];
DROP TABLE IF EXISTS [KenticoLabsScimProvisioning_ScimRequestLog];
DROP TABLE IF EXISTS [KenticoLabsScimProvisioning_ScimSettings];

-- Class and module records
DELETE FROM [CMS_Class] WHERE [ClassName] LIKE N'KenticoLabsScimProvisioning.%';
DELETE FROM [CMS_Resource] WHERE [ResourceName] = N'CMS.Labs.ScimProvisioning';
```

Then remove the two user fields `UserScimExternalId` and `UserScimManaged` from the user class in the **Modules** application, so the columns and the class definition change together (not verified). Role permissions granted for the application may remain; they have no effect without it. If you use Continuous Integration, serialize the changes and commit them.
