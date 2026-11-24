# Slice 1 – SCIM protocol layer

Pure .NET SCIM 2.0 code with no Xperience dependency (PLAN D3). Slice 3 builds the Xperience mapping and endpoints on top of it, so keep the public surface small, documented, and easy to call.

## Location and ownership

- Code: `src/Kentico.Xperience.Labs.ScimProvisioning/Protocol/**`, `src/Kentico.Xperience.Labs.ScimProvisioning/Normalization/**`
- Tests: `tests/Kentico.Xperience.Labs.ScimProvisioning.Tests/Protocol/**`, `.../Normalization/**`, `.../Fixtures/**`
- Types `internal` unless slice 3/admin needs them public; tests see internals (`InternalsVisibleTo` exists).
- Don't edit other files except to add packages (avoid; System.Text.Json is enough).

## Contents

1. **Constants**: schema URNs (core User, Group, Enterprise User, ListResponse, PatchOp, Error, ServiceProviderConfig, ResourceType, Schema), media types (`application/scim+json`, `application/json`).
2. **Resource representation**: a mutable JSON-backed SCIM resource (e.g. wrapper over `JsonObject`) used by the PATCH engine, plus typed helpers / DTOs for User and Group so slice 3 maps to and from Xperience without hand-writing JSON. Attribute names are case-insensitive (RFC 7643 §2.1). Include `meta` (`resourceType`, `created`, `lastModified`, `location`).
   - User attributes supported: `id`, `externalId`, `userName`, `name.givenName`, `name.familyName`, `name.formatted` (optional), `displayName` (read-only computed), `emails` (multi-valued: value/type/primary), `active`, `groups` (read-only), `meta`. Accept and ignore `password` and the Enterprise User extension.
   - Group: `id`, `externalId`, `displayName`, `members` (value/display/$ref), `meta`.
3. **ListResponse** and **Error** (`status` as string, `scimType`, `detail`). A `ScimException` type with factory methods (`NotFound`, `BadRequest(scimType, detail)`, `Conflict` (`uniqueness`), `InvalidFilter`, `InvalidPath`, `InvalidValue`, `Mutability`, `NoTarget`, `Unauthorized`, `Forbidden`, `TooMany`, `NotImplemented`) that slice 3's endpoint filter turns into responses.
4. **Filter parser** (RFC 7644 §3.4.2.2): parse to an AST; support `eq` (case-insensitive for `userName` and other caseExact=false attributes) and `and`; attribute paths incl. sub-attributes (`emails.value`, `name.givenName`) and `emails[type eq "work"]`-style value paths at least as far as PATCH paths need. Every other operator (`ne co sw ew gt ge lt le pr or not`) → `invalidFilter` 400. Expose a way for slice 3 to translate the supported AST into a query: e.g. return a simple list of `(attributePath, value)` equality terms joined by `and`, rejecting anything else. Also an in-memory evaluator (needed for PATCH value filters like `members[value eq "42"]`).
5. **Pagination helpers**: `startIndex` (1-based, <1 treated as 1), `count` (negative → 0, max 100 server cap), `totalResults`, `itemsPerPage`.
6. **`attributes` / `excludedAttributes` projection** on a serialized resource (RFC 7644 §3.4.2.5; `id`, `schemas`, `meta.resourceType` always returned). Entra sends `excludedAttributes=members`.
7. **PATCH engine** (RFC 7644 §3.5.2): parse `PatchOp` request (validate `schemas`), apply `add` / `replace` / `remove` with and without `path`, including:
   - pathless `add`/`replace` with an object value (merge),
   - sub-attribute paths (`name.familyName`), complex multi-valued `add` (append, de-dup by `value`),
   - value filter paths (`members[value eq "x"]`, `emails[type eq "work"].value`),
   - `remove` without path → `noTarget`; `remove` on multi-valued with filter removes matches,
   - `replace` on multi-valued replaces the whole collection.
   Read-only attributes (`id`, `meta`, `groups`, `displayName` on User) must be rejected with `mutability` when targeted by path, and ignored when in a pathless value object. Engine is spec-strict; leniency lives in normalizers.
   Output: the modified resource plus enough change info for slice 3 (e.g. which top-level attributes changed; for Groups, members added / removed so slice 3 can write memberships without diffing).
8. **PUT support**: a helper that applies a full replacement body to an existing resource (read-only attributes kept from current, `password` dropped), so PUT and PATCH share validation (source plan "PATCH handling").
9. **Validation**: required `userName` (User) / `displayName` (Group); `active` must be boolean after normalization.
10. **Discovery documents**: builders for `/ServiceProviderConfig` (patch true, bulk false, filter true maxResults 100, changePassword false, sort false, etag false, authenticationSchemes oauthbearertoken), `/ResourceTypes` and `/Schemas` with a flag to include or omit Group (PLAN D8). Location URLs from a base URL parameter.
11. **Normalizers** (`IScimRequestNormalizer`, run on a PATCH body before the engine, source plan "What this means for the implementation"):
    - op names case-insensitive (`Add`, `Replace`, `Remove`),
    - `"True"`/`"False"` (any case) strings → booleans for boolean attributes (`active`),
    - dotted attribute names inside a pathless value object (`{"name.givenName": "x"}`) → nested,
    - Entra member removal with no path filter but members listed in `value` (`{"op":"Remove","path":"members","value":[{"value":"id"}]}`) → `members[value eq "id"]` removals,
    - unknown/extension URN-prefixed paths for the Enterprise extension → ignored, not errors.
    A composite normalizer runs all registered ones; idempotent on spec-correct input.
12. **JSON**: a shared `JsonSerializerOptions` (camelCase, ignore nulls, case-insensitive read).

## Tests (NUnit)

- Filter parser: RFC 7644 examples, supported vs `invalidFilter`, quoting/escaping, case-insensitivity.
- PATCH engine: RFC 7644 §3.5.2 examples (add members, remove member by filter, replace all members, replace `active`, pathless replace), read-only rejections, `noTarget`.
- Normalizers: fixtures in `Fixtures/` with captured-style Okta and Entra bodies (author them from the vendors' documented formats: Entra `"active":"False"`, `"op":"Replace"`, pathless `{"op":"Add","value":{"name.givenName":"..."}}`, member removal in value; Okta PUT user body with `password`, Okta group PUT).
- Projection, pagination, discovery shape, error serialization.

## Done when

- `dotnet build` of the core project and `dotnet test tests/Kentico.Xperience.Labs.ScimProvisioning.Tests` pass, `dotnet format --no-restore` clean.
- A short API summary at the end of this file (`## API summary`) listing the entry points slice 3 should call.

## API summary

All types are `internal` in `Kentico.Xperience.Labs.ScimProvisioning` (slice 3 lives in the same assembly) except `ScimException`, which is public (Sonar S3871). Namespaces follow folders: `Protocol`, `Protocol.Schema`, `Protocol.Resources`, `Protocol.Filtering`, `Protocol.Patch`, `Protocol.Discovery`, `Normalization`.

### Request bodies and JSON

- `ScimJson.ParseObjectAsync(Stream body, CancellationToken)` / `ScimJson.ParseObject(string)` → case-insensitive `JsonObject`; bad JSON, non-object, or attributes differing only by case → 400 `invalidSyntax`.
- `ScimJson.Serialize(JsonNode)` → response text (relaxed escaping). Content type: `ScimMediaTypes.Scim`; accept `ScimMediaTypes.Scim` and `ScimMediaTypes.Json`.
- `ScimJson.SerializerOptions` (camelCase, nulls omitted, case-insensitive read), `ScimJson.ToStringLiteral(string)`.

### Schemas

- `ScimResourceSchema.User`, `ScimResourceSchema.Group`: pass to every entry point below.
- `schema.GetLocation(string baseUrl, string id)` → `meta.location` and `Location` header.

### Typed resources (map Xperience ⇄ SCIM)

- `ScimUser` (`Id`, `ExternalId`, `UserName`, `Name` {`GivenName`, `FamilyName`, `Formatted`}, `DisplayName`, `Emails` [`Value`, `Type`, `Primary`], `Active` (default true), `Groups` [`Value`, `Ref`, `Display`, `Type`], `Meta`), `JsonObject ToJson()`, `static ScimUser FromJson(JsonObject)`, `string? GetPrimaryEmail()` (primary → first work → first).
- `ScimGroup` (`Id`, `ExternalId`, `DisplayName`, `Members` [`Value`, `Display`, `Ref`, `Type`], `Meta`), `ToJson()`, `FromJson(...)`.
- `ScimMeta` (`ResourceType`, `Created`, `LastModified`, `Location`, `Version`).

### Writes: `ScimRequestProcessor` (register singleton; `new ScimRequestProcessor()` uses default normalizers)

- `JsonObject PrepareCreate(ScimResourceSchema schema, JsonObject body)`: POST. Drops read-only (`id`, `meta`, `groups`, User `displayName`), `password`, unknown and extension attributes; `"True"`/`"False"` → bool; validates required (`userName` / `displayName`) and types. Then `ScimUser.FromJson(...)`.
- `ScimChangeResult Replace(ScimResourceSchema schema, JsonObject current, JsonObject body)`: PUT. Read-write attributes from body (omitted ones cleared), read-only kept from `current`.
- `ScimChangeResult Patch(ScimResourceSchema schema, JsonObject current, JsonObject body)`: PATCH = `ScimPatchRequest.Parse` → `IScimRequestNormalizer.Normalize` → `ScimPatchEngine.Apply` (validates).
- `ScimChangeResult`: `JsonObject Resource` (new copy), `IReadOnlySet<string> ChangedAttributes` (canonical top-level names), `bool HasChanges`, `bool IsChanged(string)`, `IReadOnlyList<string> MembersAdded` / `MembersRemoved` (Group `members.value`, case-insensitive; empty for User).
- `current` is built by slice 3: `mapper.ToScim(userInfo).ToJson()`. For groups it must contain all current members, or the member diff and de-dup are wrong.
- Uniqueness (`userName` 409), last-administrator (`mutability`), and not-found checks belong to slice 3.

### Lists

- `ScimFilterTranslator.ParseEqualityTerms(string? filter, ScimResourceSchema schema)` → `IReadOnlyList<ScimEqualityTerm(string AttributePath, ScimFilterValue Value, bool CaseExact)>`, terms joined by `and`, canonical paths (`userName`, `externalId`, `displayName`, `emails.value`, `id`, ...). Empty for no filter. Slice 3 throws `ScimException.InvalidFilter(...)` for paths it cannot query. `ScimFilterValue.StringValue` / `BooleanValue` / `NumberValue` by `Kind`.
- `ScimPagination.Parse(string? startIndex, string? count)` (or `Create(int?, int?)`) → `StartIndex`, `Count`, `Skip`; `count` defaults to and is capped at `ScimPagination.MaxCount` (100).
- `ScimProjection.Apply(JsonObject resource, ScimResourceSchema schema, string? attributes, string? excludedAttributes)` per resource (also for single GET and write responses).
- `ScimListResponse.Create(IEnumerable<JsonObject> resources, int totalResults, ScimPagination page)`.
- In memory: `ScimFilterParser.Parse(string)` → `ScimFilter`, `filter.Matches(JsonObject, schema)`.

### Discovery (`Protocol.Discovery.ScimDiscovery`; `includeGroups` = mode is LifecycleAndRoles)

- `GetServiceProviderConfig(string baseUrl, string? documentationUri = null)`
- `GetResourceTypes(baseUrl, includeGroups)`, `GetResourceType(baseUrl, name, includeGroups)` (null → 404)
- `GetSchemas(baseUrl, includeGroups)`, `GetSchema(baseUrl, id, includeGroups)` (null → 404)

### Errors

- `ScimException` (`StatusCode`, `ScimType`, `Detail`), factories: `NotFound`, `BadRequest(scimType, detail)`, `Conflict` (409 `uniqueness`), `InvalidFilter`, `InvalidPath`, `InvalidValue`, `InvalidSyntax`, `Mutability`, `NoTarget`, `TooMany` (400 `tooMany`), `Unauthorized` (401), `Forbidden` (403), `TooManyRequests` (429), `NotImplemented` (501).
- Endpoint filter: `ScimJson.Serialize(ex.ToError().ToJson())` with status `ex.StatusCode` (`status` is written as a string). Add `WWW-Authenticate: Bearer` for 401 and `Retry-After` for 429.

### Normalizers (`Normalization`)

- `IScimRequestNormalizer.Normalize(ScimPatchRequest, ScimResourceSchema)`; `CompositeScimRequestNormalizer.CreateDefault()` runs, in order: `OperationNameNormalizer` (`Add` → `add`), `MemberRemovalValueNormalizer` (Entra `remove members` with ids in `value` → `members[value eq "id"]`), `DottedAttributeNameNormalizer` (pathless keys like `name.givenName` / `emails[type eq "work"].value` / URN-prefixed → separate ops with that path), `UnsupportedAttributeNormalizer` (drops extension URNs, `password`, and core attributes outside the subset such as `title`), `UserDisplayNameNormalizer` (drops path ops on User `displayName`), `BooleanStringNormalizer` (`"False"` → `false` for boolean attributes).
- Don't register the composite and the individual normalizers all as `IScimRequestNormalizer` in DI (the composite would receive itself); register `CreateDefault()`.

### Decisions taken in slice 1

- User `displayName` is read-only (computed); a PATCH path targeting it fails with `mutability` in the engine, but Entra's default mapping sends it, so `UserDisplayNameNormalizer` drops those ops.
- The engine is strict on unknown attributes (`invalidPath` / `invalidValue`); `UnsupportedAttributeNormalizer` drops them for IdPs. Full bodies (POST/PUT) drop unknown attributes silently. Unknown sub-attributes inside complex values are dropped by the engine.
- `add` with a value filter that matches nothing creates a value from the filter's `eq` terms (Entra `emails[type eq "work"].value`); `replace` with no match → `noTarget`; `remove` with no match → no-op (idempotent).
- `replace` on a single complex attribute (`name`) merges sub-attributes (RFC 7644 §3.5.2.3), also without path.
- `members.value` is required and compared case-insensitively.
- Adding a value equal to an existing one (by `value`) merges its other sub-attributes; setting `primary: true` clears it on the others.
- The Enterprise extension is not declared in `/ResourceTypes` `schemaExtensions` or `/Schemas` (accepted, ignored).
- `ScimException.TooMany` is the RFC 400 `tooMany`; the rate-limit 429 is `TooManyRequests`.
