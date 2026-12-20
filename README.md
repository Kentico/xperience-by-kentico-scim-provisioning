# Xperience by Kentico Labs: SCIM Provisioning

[![Kentico Labs](https://img.shields.io/badge/Kentico_Labs-grey?labelColor=orange&logo=data:image/svg+xml;base64,PHN2ZyBjbGFzcz0ic3ZnLWljb24iIHN0eWxlPSJ3aWR0aDogMWVtOyBoZWlnaHQ6IDFlbTt2ZXJ0aWNhbC1hbGlnbjogbWlkZGxlO2ZpbGw6IGN1cnJlbnRDb2xvcjtvdmVyZmxvdzogaGlkZGVuOyIgdmlld0JveD0iMCAwIDEwMjQgMTAyNCIgdmVyc2lvbj0iMS4xIiB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciPjxwYXRoIGQ9Ik05NTYuMjg4IDgwNC40OEw2NDAgMjc3LjQ0VjY0aDMyYzE3LjYgMCAzMi0xNC40IDMyLTMycy0xNC40LTMyLTMyLTMyaC0zMjBjLTE3LjYgMC0zMiAxNC40LTMyIDMyczE0LjQgMzIgMzIgMzJIMzg0djIxMy40NEw2Ny43MTIgODA0LjQ4Qy00LjczNiA5MjUuMTg0IDUxLjIgMTAyNCAxOTIgMTAyNGg2NDBjMTQwLjggMCAxOTYuNzM2LTk4Ljc1MiAxMjQuMjg4LTIxOS41MnpNMjQxLjAyNCA2NDBMNDQ4IDI5NS4wNFY2NGgxMjh2MjMxLjA0TDc4Mi45NzYgNjQwSDI0MS4wMjR6IiAgLz48L3N2Zz4=)](https://github.com/Kentico/.github/blob/main/SUPPORT.md#labs-limited-support) [![CI: Build and Test](https://github.com/Kentico/xperience-by-kentico-scim-provisioning/actions/workflows/ci.yml/badge.svg)](https://github.com/Kentico/xperience-by-kentico-scim-provisioning/actions/workflows/ci.yml)
[![CI: Build and Test](https://github.com/Kentico/xperience-by-kentico-scim-provisioning/actions/workflows/ci.yml/badge.svg)](https://github.com/Kentico/xperience-by-kentico-scim-provisioning/actions/workflows/ci.yml)

## Description

Provisions Xperience by Kentico administration users and roles from identity providers like Okta and Microsoft Entra ID through SCIM 2.0. The identity provider creates, updates, disables, and deletes administration users as people join, change jobs, and leave, without waiting for them to sign in. Sign-in still goes through the administration's single sign-on (OIDC) or forms authentication.

### Features

- SCIM 2.0 `/Users` and `/Groups` endpoint (`/scim/v2`), with discovery documents, filtering, pagination, PUT, and PATCH
- Accepts both Okta-style and Entra-style requests, including Entra's known PATCH quirks
- Offboarding: deactivation disables the user and ends open administration sessions at the next security stamp check
- Adopts accounts that already exist (for example, created by SSO sign-in) instead of creating duplicates
- Maps identity provider groups to existing roles; a role granted by two groups stays until the user leaves both
- Lifecycle only mode for applications that sync roles from sign-in claims
- Bearer tokens created in the administration (shown once, hashed in the database), per-token rate limit, request log
- Protects the last enabled Administrator

Tested end to end against a local mock identity provider; not yet verified against real Okta or Entra tenants or Kentico SaaS. See [Limitations](./docs/Usage-Guide.md#limitations).

## Screenshots

The **SCIM Provisioning (Labs)** application under **Configuration** shows the endpoint to give the identity provider, manages its bearer tokens, maps identity provider groups to roles, and lists managed users and SCIM requests.

![Overview with the SCIM base URL and counts](./images/screenshots/admin-scim-overview.png)

![Token list with an active and a revoked token](./images/screenshots/admin-scim-tokens.png)

![A new token, shown once](./images/screenshots/admin-scim-new-token.png)

![Groups and the roles they grant](./images/screenshots/admin-scim-groups.png)

![Users managed by the identity provider](./images/screenshots/admin-scim-managed-users.png)

![Request log](./images/screenshots/admin-scim-activity.png)

![Settings](./images/screenshots/admin-scim-settings.png)

## Requirements

### Library Version Matrix

| Xperience Version | Library Version |
| ----------------- | --------------- |
| >= 32.0.2         | 1.0.0           |

### Dependencies

- [ASP.NET Core 10.0](https://dotnet.microsoft.com/en-us/download)
- [Xperience by Kentico](https://docs.kentico.com)

## Quick Start

1. Install the package:

   ```powershell
   dotnet add package Kentico.Xperience.Labs.ScimProvisioning.Admin
   ```

1. Register it in `Program.cs`:

   ```csharp
   using Kentico.Xperience.Labs.ScimProvisioning;

   builder.Services.AddScimProvisioning(builder.Configuration);
   // ...
   app.UseKentico();
   // ...
   app.MapScimProvisioning();
   ```

1. In the administration, open **Configuration** → **SCIM Provisioning (Labs)**, copy the base URL from **Overview**, and create a token on **Tokens**.
1. Enter both in your identity provider's SCIM provisioning settings (Okta: SCIM connector base URL and HTTP Header token; Entra: Tenant URL with `?aadOptscim062020` and Secret Token).

## Full Instructions

View the [Usage Guide](./docs/Usage-Guide.md) for more detailed instructions, and [How It Works](./docs/How-It-Works.md) for diagrams of the admin workflows, the request pipeline, and the data model.

## Contributing

To see the guidelines for Contributing to Kentico open source software, please see [Kentico's `CONTRIBUTING.md`](https://github.com/Kentico/.github/blob/main/CONTRIBUTING.md) for more information and follow the [Kentico's `CODE_OF_CONDUCT`](https://github.com/Kentico/.github/blob/main/CODE_OF_CONDUCT.md).

Instructions and technical details for contributing to **this** project can be found in [Contributing Setup](./docs/Contributing-Setup.md).

## License

Distributed under the MIT License. See [`LICENSE.md`](./LICENSE.md) for more information.

## Support

[![Kentico Labs](https://img.shields.io/badge/Kentico_Labs-grey?labelColor=orange&logo=data:image/svg+xml;base64,PHN2ZyBjbGFzcz0ic3ZnLWljb24iIHN0eWxlPSJ3aWR0aDogMWVtOyBoZWlnaHQ6IDFlbTt2ZXJ0aWNhbC1hbGlnbjogbWlkZGxlO2ZpbGw6IGN1cnJlbnRDb2xvcjtvdmVyZmxvdzogaGlkZGVuOyIgdmlld0JveD0iMCAwIDEwMjQgMTAyNCIgdmVyc2lvbj0iMS4xIiB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciPjxwYXRoIGQ9Ik05NTYuMjg4IDgwNC40OEw2NDAgMjc3LjQ0VjY0aDMyYzE3LjYgMCAzMi0xNC40IDMyLTMycy0xNC40LTMyLTMyLTMyaC0zMjBjLTE3LjYgMC0zMiAxNC40LTMyIDMyczE0LjQgMzIgMzIgMzJIMzg0djIxMy40NEw2Ny43MTIgODA0LjQ4Qy00LjczNiA5MjUuMTg0IDUxLjIgMTAyNCAxOTIgMTAyNGg2NDBjMTQwLjggMCAxOTYuNzM2LTk4Ljc1MiAxMjQuMjg4LTIxOS41MnpNMjQxLjAyNCA2NDBMNDQ4IDI5NS4wNFY2NGgxMjh2MjMxLjA0TDc4Mi45NzYgNjQwSDI0MS4wMjR6IiAgLz48L3N2Zz4=)](https://github.com/Kentico/.github/blob/main/SUPPORT.md#labs-limited-support)

This project has **Kentico Labs limited support**.

See [`SUPPORT.md`](https://github.com/Kentico/.github/blob/main/SUPPORT.md#labs-limited-support) for more information.

For any security issues see [`SECURITY.md`](https://github.com/Kentico/.github/blob/main/SECURITY.md).
