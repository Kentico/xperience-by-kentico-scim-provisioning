# How It Works

Diagrams for SCIM Provisioning (Labs): the admin workflows, the path of a SCIM request through the library, and the data it stores. They add to the [Usage Guide](./Usage-Guide.md), which has the settings, steps, and limits in prose.

Examples use a fictional company, Contoso, at `https://contoso.example`. Page names in **bold** are pages of the **SCIM Provisioning (Labs)** application.

- [Admin workflows](#admin-workflows)
  - [Set up Microsoft Entra ID](#set-up-microsoft-entra-id)
  - [Set up Okta](#set-up-okta)
  - [Rotate a token](#rotate-a-token)
  - [Offboard users and remove access](#offboard-users-and-remove-access)
- [Request pipeline](#request-pipeline)
  - [Authentication, rate limit, routing, and logging](#authentication-rate-limit-routing-and-logging)
  - [Write requests: from body to transaction](#write-requests-from-body-to-transaction)
  - [User writes: create, adopt, update, disable](#user-writes-create-adopt-update-disable)
  - [Group writes and role recompute](#group-writes-and-role-recompute)
- [Data model](#data-model)
  - [Tables and relationships](#tables-and-relationships)
  - [Who reads and writes what: SCIM requests](#who-reads-and-writes-what-scim-requests)
  - [Who reads and writes what: administration pages](#who-reads-and-writes-what-administration-pages)

## Admin workflows

### Set up Microsoft Entra ID

Who does what, in order, when Contoso connects Entra. The roles must exist in the **Roles** application first; the library never creates roles. A group whose name equals a role code name (`Contoso.Editor` here) is mapped when Entra pushes it. Other groups (`Marketing EU`) grant nothing until someone maps them on **Groups**.

```mermaid
sequenceDiagram
    autonumber
    actor Admin as Contoso admin
    participant UI as SCIM Provisioning (Labs)
    participant Entra as Microsoft Entra ID
    participant SCIM as /scim/v2
    participant DB as Xperience database

    Admin->>UI: Overview: copy base URL https://contoso.example/scim/v2
    Admin->>UI: Tokens: Create token "Entra", expiry 365 days
    UI->>DB: ScimToken row (prefix and SHA-256 hash only)
    UI-->>Admin: token xpscim_... shown once
    Admin->>Entra: Admin Credentials: Tenant URL + ?aadOptscim062020, Secret Token
    Admin->>Entra: Mappings: userPrincipalName to userName
    Admin->>Entra: Users and groups: assign Dana, groups Contoso.Editor and Marketing EU
    Admin->>Entra: Provisioning Status On
    Entra->>SCIM: GET /Users?filter=userName eq "dana@contoso.example"
    SCIM-->>Entra: 200, no results
    Entra->>SCIM: POST /Users
    SCIM->>DB: new UserInfo (enabled, UserIsExternal, UserScimManaged)
    SCIM-->>Entra: 201, id = UserGUID
    Entra->>SCIM: POST /Groups, PATCH /Groups/{id} with members
    SCIM->>DB: Contoso.Editor mapped to role Contoso.Editor, Dana gets the role
    SCIM->>DB: Marketing EU stored unmapped, grants nothing
    Admin->>UI: Groups: select Marketing EU, Map role page, pick a role
    UI->>DB: ScimGroupRoleID set, members' roles recomputed
    Admin->>UI: Activity and Managed users: check status codes and users
```

### Set up Okta

The same endpoint serves Okta, but Okta sends different requests. It sends profile changes and deactivation as `PUT` with the full user, updates group membership with `PUT`, and never deletes users. A user removed from the app in Okta is disabled in Xperience, not deleted.

```mermaid
sequenceDiagram
    autonumber
    actor Admin as Contoso admin
    participant Okta
    participant SCIM as /scim/v2
    participant DB as Xperience database

    Admin->>Okta: Integration: base URL, userName as unique id, HTTP Header + token
    Admin->>Okta: To App: Create Users, Update User Attributes, Deactivate Users
    Admin->>Okta: Assign Dana, Push Groups: Contoso.Editor
    Okta->>SCIM: GET /Users?filter=userName eq "dana@contoso.example"
    Okta->>SCIM: POST /Users
    SCIM->>DB: create user, or adopt an SSO account with that userName
    Okta->>SCIM: POST /Groups, then PUT /Groups/{id} with the member list
    SCIM->>DB: group mapped by name, Dana gets the role
    Note over Okta,SCIM: later, Dana's last name changes
    Okta->>SCIM: PUT /Users/{id} with the full user
    SCIM->>DB: update name, email, userName
    Note over Okta,SCIM: later, Dana is unassigned
    Okta->>SCIM: PUT /Users/{id} with active false
    SCIM->>DB: UserEnabled false, new security stamp, roles stay
```

### Rotate a token

Several tokens can be active at once, so rotation has no downtime. A request with a revoked or expired token gets `401` at once; no cache delays it. **Delete** only works on revoked or expired tokens, so one click cannot cut off an identity provider.

```mermaid
sequenceDiagram
    autonumber
    actor Admin as Contoso admin
    participant UI as Tokens page
    participant IdP as Identity provider
    participant SCIM as /scim/v2

    Note over IdP,SCIM: IdP uses token A
    Admin->>UI: Create token B
    UI-->>Admin: token B shown once
    Admin->>IdP: replace token A with token B
    IdP->>SCIM: requests with token B
    SCIM->>SCIM: token B "Last used" updated, at most once a minute
    Admin->>UI: check "Last used" of token B, then Revoke token A
    IdP->>SCIM: any request still using token A
    SCIM-->>IdP: 401, WWW-Authenticate Bearer
    Admin->>UI: Delete token A (allowed only after revoke or expiry)
```

### Offboard users and remove access

What each way of removing access changes in Xperience, and when an open admin session ends. Only a disable and a role removal write a new security stamp; Xperience signs the user out at its next stamp check (30 minutes by default, see [Offboarding and open sessions](./Usage-Guide.md#offboarding-and-open-sessions)). **Stop managing** removes SCIM's control but keeps the user's roles and access.

```mermaid
flowchart TD
    A["Unassign or disable user in IdP"] --> A1["PATCH or PUT /Users/{id}<br/>active false"]
    A1 --> G1{"Last enabled<br/>Administrator?"}
    G1 -- yes --> R1["400 mutability<br/>nothing changes"]
    G1 -- no --> A2["UserEnabled false<br/>new security stamp<br/>roles and memberships stay"]

    B["Remove user from group in IdP"] --> B1["PATCH or PUT /Groups/{id}<br/>member removed"]
    B1 --> B2{"Group mapped<br/>to a role?"}
    B2 -- no --> B3["membership row deleted<br/>roles unchanged"]
    B2 -- yes --> B4["role removed unless another<br/>mapped group grants it<br/>new security stamp"]

    C["Delete user in IdP (Entra)"] --> C1["DELETE /Users/{id}"]
    C1 --> G2{"Last enabled<br/>Administrator?"}
    G2 -- yes --> R1
    G2 -- no --> C2["memberships deleted<br/>user deleted"]

    D["Stop managing on Managed users page"] --> D1["UserScimManaged false<br/>memberships deleted<br/>roles and access stay"]
    D1 --> D2["IdP gets 404 for this user<br/>next POST /Users adopts it again<br/>(same adoption rules)"]
```

## Request pipeline

### Authentication, rate limit, routing, and logging

Every request under `/scim/v2` passes these checks in this order. The `ScimBearer` handler checks HTTPS before it reads the token. Rejected requests (`401`, `403`, `429`) are logged once per client and minute, so a flood does not fill the request log. Every other response, including errors, gets one row in the **Activity** log.

```mermaid
flowchart TD
    IN(["Request to /scim/v2/..."]) --> H{"RequireHttps on<br/>and request is HTTP?"}
    H -- yes --> E403["403 SCIM Error"]
    H -- no --> B{"Authorization:<br/>Bearer header?"}
    B -- no --> E401["401 + WWW-Authenticate: Bearer"]
    B -- yes --> T{"xpscim_ prefix found,<br/>hash matches,<br/>not revoked, not expired?"}
    T -- no --> E401
    T -- yes --> LU["ScimTokenLastUsedAt updated<br/>at most once a minute"]
    E403 --> LR["Request log, sampled:<br/>1 row per client IP and minute"]
    E401 --> LR
    LU --> RL{"Over RateLimitPerMinute<br/>for this token?"}
    RL -- yes --> E429["429 + Retry-After"]
    E429 --> LR2["Request log, sampled:<br/>1 row per token and minute"]
    RL -- no --> RT{"Route"}
    RT --> D["/ServiceProviderConfig<br/>/ResourceTypes, /Schemas"]
    RT --> U["/Users, /Users/{guid}"]
    RT --> G["/Groups, /Groups/{guid}"]
    RT --> NI["/Me, /Bulk: 501"]
    RT --> NF["anything else: 404"]
    D --> OUT["Response<br/>ScimException: its status<br/>other exception: 500"]
    U --> OUT
    G --> OUT
    NI --> OUT
    NF --> OUT
    OUT --> LOG["Request log row:<br/>method, path, status, resource,<br/>outcome, token prefix (no body)"]
```

### Write requests: from body to transaction

`POST`, `PUT`, and `PATCH` share these steps before anything is written. Normalizers turn known Entra deviations into spec form and run for `PATCH` only; `POST` and `PUT` bodies are sanitized instead. A request that changes nothing returns `200` without a database write. Every write runs in one transaction, so a rejection in the last step leaves no partial change.

```mermaid
flowchart TD
    IN(["POST, PUT, or PATCH"]) --> CT{"Content type<br/>scim+json, json, or none?"}
    CT -- no --> E415["415"]
    CT -- yes --> SZ{"Body up to 1 MB?"}
    SZ -- no --> E413["413"]
    SZ -- yes --> JS{"One JSON object,<br/>no duplicate keys?"}
    JS -- no --> E400S["400 invalidSyntax"]
    JS -- yes --> MO{"/Groups in<br/>Lifecycle only mode?"}
    MO -- yes --> E404["404"]
    MO -- no --> CUR{"PUT, PATCH: resource exists<br/>and user is SCIM-managed?"}
    CUR -- no --> E404
    CUR -- "yes, or POST" --> KIND{"Method"}
    KIND -- "POST, PUT" --> SAN["Sanitize: drop id, meta, groups,<br/>user displayName, password,<br/>unknown attributes, extensions<br/>'True'/'False' to booleans"]
    KIND -- PATCH --> PP["Parse PatchOp: 1 to 100 operations,<br/>up to 1000 items per value"]
    PP -- error --> E400P
    PP --> NORM["Normalizers, in order: operation names,<br/>member removal in value, dotted names,<br/>unsupported attributes,<br/>user displayName, boolean strings"]
    NORM --> ENG["Patch engine: paths and filters<br/>up to 512 characters, eq and up to 3 and"]
    ENG -- error --> E400P["400 invalidSyntax, invalidPath,<br/>invalidFilter, noTarget,<br/>mutability, invalidValue"]
    SAN --> VAL{"Required attributes<br/>and types valid?"}
    ENG --> VAL
    VAL -- no --> E400V["400 invalidValue"]
    VAL -- "yes, POST" --> TX
    VAL -- "yes, PUT, PATCH" --> CH{"Any change?"}
    CH -- no --> NC["200 'No changes', no write"]
    CH -- yes --> TX["Transaction in global admin context:<br/>user or group rules"]
```

### User writes: create, adopt, update, disable

The rules `ScimUserService` applies inside the transaction. A `POST` for a user name that already exists adopts that account only when it is safe: never the built-in `administrator` or an excluded name, and a local-password account only when `AdoptLocalAccounts` is on. A local-password account never gets its email changed, so its password resets cannot go to the IdP.

```mermaid
flowchart TD
    P(["POST /Users"]) --> F{"User with this userName?<br/>case-insensitive"}
    F -- no --> EM{"Email valid<br/>and unused?"}
    EM -- invalid --> E400["400 invalidValue"]
    EM -- in use --> E409["409 uniqueness"]
    EM -- yes --> NEW["New UserInfo: enabled from active,<br/>UserIsExternal, administration access,<br/>no password, UserScimManaged"]
    F -- yes --> M{"Already managed?"}
    M -- yes --> E409
    M -- no --> X{"administrator or in<br/>Adoption exclusions?"}
    X -- yes --> E409
    X -- no --> L{"Local password and<br/>AdoptLocalAccounts off?"}
    L -- yes --> E409
    L -- no --> AP["Apply values, set UserScimManaged"]

    U(["PUT or PATCH /Users/{id}"]) --> AP
    AP --> UN{"userName changed and<br/>taken by another user?"}
    UN -- yes --> E409U["409 uniqueness"]
    UN -- no --> KE{"Local-password user?"}
    KE -- yes --> NAME["Update names, userName, externalId<br/>email kept"]
    KE -- no --> EM2{"New email valid<br/>and unused?"}
    EM2 -- no --> E400U["400 invalidValue or<br/>409 uniqueness"]
    EM2 -- yes --> NAME2["Update names, userName,<br/>email, externalId"]
    NAME --> ACT{"active changed?"}
    NAME2 --> ACT
    ACT -- "true to false" --> LA{"Last enabled<br/>Administrator?"}
    LA -- yes --> E400M["400 mutability"]
    LA -- no --> DIS["Disable, new security stamp"]
    ACT -- "false to true" --> EN["Enable"]
```

### Group writes and role recompute

Groups only grant roles through a mapping to an existing role. For every role at least one group maps to, a user has the role exactly when they belong to a mapped group that grants it; other roles are never touched. Membership changes in an unmapped group change no roles. The same recompute runs when an admin maps or unmaps a group on **Groups**.

```mermaid
flowchart TD
    C(["POST /Groups"]) --> DUP{"displayName exists?"}
    DUP -- yes --> E409["409 uniqueness"]
    DUP -- no --> NM
    R(["PUT or PATCH /Groups/{id}<br/>renames an unmapped group"]) --> NM{"Role whose code name<br/>equals the group name?"}
    NM -- no --> UNM["Stored unmapped, grants nothing"]
    NM -- "yes, Administrator and<br/>mapping not allowed" --> UNM
    NM -- yes --> MAP["ScimGroupRoleID = role"]
    UI(["Map role page or Unmap"]) --> ADM{"Administrator role and<br/>mapping not allowed?"}
    ADM -- yes --> E400A["400 mutability"]
    ADM -- no --> UIMAP["ScimGroupRoleID set or cleared<br/>(same role: 'No changes')"]
    UIMAP --> SYNC
    R2(["PUT or PATCH /Groups/{id}<br/>members change"]) --> MEM
    DEL(["DELETE /Groups/{id}"]) --> DELG["Memberships and group deleted"]
    DELG --> MAPPED
    MAP --> MEM
    UNM --> MEM["Members added (managed users only,<br/>unknown ids ignored) or removed"]
    MEM --> MAPPED{"Group mapped, or<br/>mapping just changed?"}
    MAPPED -- no --> DONE["No role changes"]
    MAPPED -- yes --> SYNC["For each affected user<br/>(all members after Map role or Unmap):<br/>granted roles vs current roles,<br/>only for roles groups map to"]
    SYNC --> LA{"Removes Administrator from<br/>the last enabled one?"}
    LA -- yes --> E400M["400 mutability, transaction rolled back"]
    LA -- no --> APPLY["Add and remove CMS_UserRole rows"]
    APPLY --> ST{"Any role removed?"}
    ST -- yes --> STAMP["New security stamp"]
    ST -- no --> DONE2["Done"]
```

## Data model

### Tables and relationships

The library adds five tables and two columns on the user table. A group points at a role; the IdP owns groups and memberships, Xperience admins own the mapping. Roles granted through mappings are ordinary `CMS_UserRole` rows. The request log keeps only the token prefix, not a link, so it survives token deletion. None of the five tables is serialized by Continuous Integration.

```mermaid
erDiagram
    CMS_User {
        int UserID PK
        guid UserGUID "SCIM id"
        string UserName "SCIM userName"
        bool UserEnabled "SCIM active"
        bool UserIsExternal
        string UserSecurityStamp
        string UserScimExternalId "added"
        bool UserScimManaged "added"
    }
    CMS_Role {
        int RoleID PK
        string RoleName "code name"
    }
    CMS_UserRole {
        int UserID FK
        int RoleID FK
    }
    ScimGroup {
        int ScimGroupID PK
        guid ScimGroupGuid "SCIM id"
        string ScimGroupDisplayName
        string ScimGroupExternalId
        int ScimGroupRoleID FK "0 = unmapped"
    }
    ScimGroupMember {
        int ScimGroupMemberID PK
        int ScimGroupMemberGroupID FK
        int ScimGroupMemberUserID FK
    }
    ScimToken {
        int ScimTokenID PK
        string ScimTokenName
        string ScimTokenPrefix
        string ScimTokenHash "SHA-256"
        datetime ScimTokenExpiresAt
        datetime ScimTokenLastUsedAt
        bool ScimTokenRevoked
    }
    ScimRequestLog {
        int ScimRequestLogID PK
        datetime ScimRequestLogTime
        string ScimRequestLogMethod
        string ScimRequestLogPath
        int ScimRequestLogStatus
        string ScimRequestLogOutcome
        string ScimRequestLogTokenPrefix "copy, no FK"
    }
    ScimSettings {
        int ScimSettingsID PK "one row"
        string ScimSettingsMode
        bool ScimSettingsAllowAdministratorRoleMapping
        string ScimSettingsAdoptionExclusions
        int ScimSettingsLogRetentionDays
        int ScimSettingsRateLimitPerMinute
    }

    CMS_User ||--o{ CMS_UserRole : has
    CMS_Role ||--o{ CMS_UserRole : "granted by"
    CMS_Role |o--o{ ScimGroup : "mapped from"
    ScimGroup ||--o{ ScimGroupMember : contains
    CMS_User ||--o{ ScimGroupMember : "member of"
    ScimToken |o..o{ ScimRequestLog : "prefix only"
```

Table names in the database have the prefix `KenticoLabsScimProvisioning_` (for example `KenticoLabsScimProvisioning_ScimGroup`).

### Who reads and writes what: SCIM requests

Which component touches which table while it handles a SCIM request. Solid arrows write, dotted arrows only read, thick arrows are calls. Settings are read through a 30-second cache on each instance.

```mermaid
flowchart LR
    subgraph Components
        AUTH["ScimBearer handler"]
        FLT["Endpoint filter<br/>rate limit + request log"]
        US["ScimUserService"]
        GS["ScimGroupService"]
        RS["ScimRoleSynchronizer<br/>+ last-admin guard"]
    end
    subgraph Tables
        TOK[("ScimToken")]
        LOG[("ScimRequestLog")]
        SET[("ScimSettings")]
        USR[("CMS_User")]
        GRP[("ScimGroup")]
        MEM[("ScimGroupMember")]
        ROL[("CMS_Role")]
        UR[("CMS_UserRole")]
    end
    AUTH -.->|"find by prefix"| TOK
    AUTH -->|"LastUsedAt"| TOK
    FLT -.->|"rate limit, retention"| SET
    FLT -->|"insert, delete expired<br/>at most hourly"| LOG
    AUTH -->|"sampled rejections"| LOG
    US -.->|"mode, exclusions"| SET
    US -->|"create, update, delete"| USR
    US -->|"delete on user delete"| MEM
    US -.->|"groups in response"| GRP
    GS -.->|"mode, admin mapping"| SET
    GS -->|"create, update, delete"| GRP
    GS -->|"add, remove"| MEM
    GS -.->|"name match"| ROL
    GS -.->|"managed users only"| USR
    GS ==>|"calls"| RS
    US ==>|"guard on disable, delete"| RS
    RS -.-> MEM
    RS -.-> ROL
    RS -.->|"current roles"| UR
    RS -->|"add, remove"| UR
    RS -->|"security stamp"| USR
```

### Who reads and writes what: administration pages

The administration changes SCIM data only through these pages; all writes need the Update permission. **Map role** and **Unmap** call the same role recompute as a SCIM group write. **Stop managing** deletes memberships but runs no recompute, so roles stay.

```mermaid
flowchart LR
    subgraph Pages["SCIM Provisioning (Labs)"]
        OV["Overview"]
        TK["Tokens"]
        GR["Groups + Map role"]
        MU["Managed users"]
        AC["Activity"]
        ST["Settings"]
    end
    subgraph Tables
        TOK[("ScimToken")]
        LOG[("ScimRequestLog")]
        SET[("ScimSettings")]
        USR[("CMS_User")]
        GRP[("ScimGroup")]
        MEM[("ScimGroupMember")]
        UR[("CMS_UserRole")]
    end
    OV -.->|"counts, last request"| TOK
    OV -.-> LOG
    OV -.-> USR
    OV -.-> GRP
    OV -.->|"mode"| SET
    TK -->|"create, revoke, delete"| TOK
    GR -->|"ScimGroupRoleID"| GRP
    GR -.->|"member counts"| MEM
    GR -->|"recompute"| UR
    MU -->|"UserScimManaged false"| USR
    MU -->|"delete memberships"| MEM
    AC -.-> LOG
    ST -->|"save, cache reset"| SET
```
