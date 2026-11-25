using System.Globalization;
using System.Text.Json.Nodes;

using CMS.DataEngine;
using CMS.Helpers;
using CMS.Membership;

using Kentico.Xperience.Labs.ScimProvisioning.Protocol;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Filtering;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Resources;
using Kentico.Xperience.Labs.ScimProvisioning.Protocol.Schema;
using Kentico.Xperience.Labs.ScimProvisioning.Settings;

using Microsoft.Extensions.Options;

namespace Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

/// <summary>
/// SCIM Users mapped to Xperience administration users (source plan "Data model mapping", "Provisioning lifecycle").
/// Only users with <see cref="ScimUserColumns.Managed"/> set are addressable; the SCIM id is <c>UserGUID</c>.
/// Each write runs in one <see cref="CMSTransactionScope"/>.
/// </summary>
internal sealed class ScimUserService(
    IUserInfoProvider userProvider,
    IInfoProvider<ScimGroupInfo> groupProvider,
    IInfoProvider<ScimGroupMemberInfo> memberProvider,
    ScimAdministratorGuard administratorGuard,
    IScimSettingsService settingsService,
    IOptionsMonitor<ScimProvisioningOptions> options,
    ScimRequestProcessor processor,
    TimeProvider timeProvider)
{
    public ScimListResult List(string? filter, ScimPagination page, string baseUrl)
    {
        var terms = ScimFilterTranslator.ParseEqualityTerms(filter, ScimResourceSchema.User);

        var query = ManagedUsers();
        if (!terms.All(term => TryApplyTerm(query, term)))
        {
            return new ScimListResult([], 0);
        }

        int total = query.Count;
        if (page.Count == 0 || page.Skip >= total)
        {
            return new ScimListResult([], total);
        }

        query.OrderBy(nameof(UserInfo.UserID));
        query.Offset = page.Skip;
        query.MaxRecords = page.Count;
        var users = query.ToList();

        var groups = LoadGroups(users.Select(u => u.UserID));
        return new ScimListResult([.. users.Select(u => ToJson(u, groups, baseUrl))], total);
    }

    public JsonObject Get(Guid id, string baseUrl)
    {
        var user = GetManagedUser(id);
        return ToJson(user, LoadGroups([user.UserID]), baseUrl);
    }

    public ScimWriteResult Create(JsonObject body, string baseUrl)
    {
        var prepared = processor.PrepareCreate(ScimResourceSchema.User, body);
        var values = ScimUserMapper.FromScim(ScimUser.FromJson(prepared));

        UserInfo user;
        string outcome;
        using (ScimActionContext.Enter())
        using (var scope = new CMSTransactionScope())
        {
            var existing = FindByUserName(values.UserName, excludeUserId: 0);
            if (existing is null)
            {
                user = CreateUser(values);
                outcome = "Created user";
            }
            else
            {
                user = Adopt(existing, values);
                outcome = "Adopted existing user";
            }

            scope.Commit();
        }

        return Result(user, baseUrl, outcome);
    }

    public ScimWriteResult Replace(Guid id, JsonObject body, string baseUrl) =>
        Update(id, baseUrl, current => processor.Replace(ScimResourceSchema.User, current, body));

    public ScimWriteResult Patch(Guid id, JsonObject body, string baseUrl) =>
        Update(id, baseUrl, current => processor.Patch(ScimResourceSchema.User, current, body));

    public string Delete(Guid id)
    {
        var user = GetManagedUser(id);
        administratorGuard.EnsureNotLastAdministrator(user, "delete");

        using (ScimActionContext.Enter())
        using (var scope = new CMSTransactionScope())
        {
            memberProvider.BulkDelete(
                new WhereCondition().WhereEquals(nameof(ScimGroupMemberInfo.ScimGroupMemberUserID), user.UserID),
                new BulkDeleteSettings());
            userProvider.Delete(user);
            scope.Commit();
        }

        return "Deleted user";
    }

    /// <summary>
    /// Stops managing a user, for the administration: clears <see cref="ScimUserColumns.Managed"/> and the user's SCIM
    /// group memberships. The user, its roles, and its external id stay; the identity provider adopts the user again on
    /// its next <c>POST /Users</c> with the same user name.
    /// </summary>
    /// <returns><see langword="false"/> when the user does not exist or is not managed.</returns>
    public bool StopManaging(int userId)
    {
        var user = userProvider.Get(userId);
        if (user is null || !IsManaged(user))
        {
            return false;
        }

        using (ScimActionContext.Enter())
        using (var scope = new CMSTransactionScope())
        {
            memberProvider.BulkDelete(
                new WhereCondition().WhereEquals(nameof(ScimGroupMemberInfo.ScimGroupMemberUserID), user.UserID),
                new BulkDeleteSettings());
            user.SetValue(ScimUserColumns.Managed, false);
            userProvider.Set(user);
            scope.Commit();
        }

        return true;
    }

    private ScimWriteResult Update(Guid id, string baseUrl, Func<JsonObject, ScimChangeResult> change)
    {
        var user = GetManagedUser(id);
        var current = ToJson(user, LoadGroups([user.UserID]), baseUrl);
        var result = change(current);
        if (!result.HasChanges)
        {
            return new ScimWriteResult(current, FormatId(user.UserGUID), "No changes");
        }

        var values = ScimUserMapper.FromScim(ScimUser.FromJson(result.Resource));
        string outcome;
        using (ScimActionContext.Enter())
        using (var scope = new CMSTransactionScope())
        {
            outcome = Apply(user, values);
            userProvider.Set(user);
            scope.Commit();
        }

        return Result(user, baseUrl, outcome);
    }

    private UserInfo CreateUser(ScimUserValues values)
    {
        EnsureEmailAllowed(values.Email, userId: 0);
        var now = timeProvider.GetLocalNow().DateTime;
        var user = new UserInfo
        {
            UserGUID = Guid.NewGuid(),
            UserName = values.UserName,
            FirstName = values.FirstName,
            LastName = values.LastName,
            Email = values.Email,
            UserEnabled = values.Active,
            UserIsExternal = true,
            UserAdministrationAccess = true,
            UserCreated = now,
        };

        // Users created by SCIM sign in through the identity provider only
        user.SetValue("UserPassword", string.Empty);
        user.SetValue(ScimUserColumns.ExternalId, values.ExternalId);
        user.SetValue(ScimUserColumns.Managed, true);
        userProvider.Set(user);
        return user;
    }

    private UserInfo Adopt(UserInfo existing, ScimUserValues values)
    {
        if (IsManaged(existing))
        {
            throw ScimException.Conflict($"A user with userName '{values.UserName}' already exists.");
        }

        if (!settingsService.GetSettings().CanAdopt(existing.UserName))
        {
            throw ScimException.Conflict($"A user with userName '{values.UserName}' already exists and is excluded from SCIM adoption.");
        }

        if (!CanAdoptAccount(existing.UserIsExternal, options.CurrentValue.AdoptLocalAccounts))
        {
            throw ScimException.Conflict(
                $"A user with userName '{values.UserName}' already exists and signs in with a local password; SCIM adopts only accounts created by SSO sign-in.");
        }

        Apply(existing, values);
        existing.SetValue(ScimUserColumns.Managed, true);
        userProvider.Set(existing);
        return existing;
    }

    /// <summary>
    /// Whether an existing, unmanaged account may be adopted: accounts created by SSO sign-in always,
    /// local-password accounts only when <see cref="ScimProvisioningOptions.AdoptLocalAccounts"/> is on.
    /// </summary>
    internal static bool CanAdoptAccount(bool isExternal, bool adoptLocalAccounts) => isExternal || adoptLocalAccounts;

    private string Apply(UserInfo user, ScimUserValues values)
    {
        var changes = new List<string>();
        if (!string.Equals(user.UserName, values.UserName, StringComparison.Ordinal))
        {
            if (FindByUserName(values.UserName, user.UserID) is not null)
            {
                throw ScimException.Conflict($"A user with userName '{values.UserName}' already exists.");
            }

            user.UserName = values.UserName;
            changes.Add("userName");
        }

        user.FirstName = values.FirstName;
        user.LastName = values.LastName;

        // Local-password users keep their email: a changed email would send their password resets to the identity provider's
        // address (Xperience also requires an email for them)
        bool keepEmail = !user.UserIsExternal;
        if (!keepEmail && !string.Equals(user.Email, values.Email, StringComparison.OrdinalIgnoreCase))
        {
            EnsureEmailAllowed(values.Email, user.UserID);
        }

        if (!keepEmail)
        {
            user.Email = values.Email;
        }

        user.SetValue(ScimUserColumns.ExternalId, values.ExternalId);

        if (user.UserEnabled && !values.Active)
        {
            administratorGuard.EnsureNotLastAdministrator(user, "disable");
            user.UserEnabled = false;
            // Open administration sessions end at the next security stamp check (PLAN D16)
            user.UserSecurityStamp = ScimSecurityStamp.Create();
            return "Deactivated user";
        }

        if (!user.UserEnabled && values.Active)
        {
            user.UserEnabled = true;
            return "Reactivated user";
        }

        return changes.Count > 0 ? "Updated user (userName changed)" : "Updated user";
    }

    private ScimWriteResult Result(UserInfo user, string baseUrl, string outcome) =>
        new(ToJson(user, LoadGroups([user.UserID]), baseUrl), FormatId(user.UserGUID), outcome);

    private UserInfo GetManagedUser(Guid id)
    {
        var user = id == Guid.Empty ? null : ManagedUsers().WhereEquals(nameof(UserInfo.UserGUID), id).TopN(1).FirstOrDefault();
        return user ?? throw ScimException.NotFound($"User '{FormatId(id)}' not found.");
    }

    private UserInfo? FindByUserName(string userName, int excludeUserId)
    {
        var query = userProvider.Get().WhereEquals(nameof(UserInfo.UserName), userName);
        if (excludeUserId > 0)
        {
            query.WhereNotEquals(nameof(UserInfo.UserID), excludeUserId);
        }

        // The database collation compares case-insensitively; also check here in case it does not (RFC 7643 userName caseExact=false)
        return query.ToList().Find(u => string.Equals(u.UserName, userName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Xperience requires a valid email that no other user has for users with administration access.
    /// </summary>
    private void EnsureEmailAllowed(string email, int userId)
    {
        if (email.Length == 0)
        {
            return;
        }

        if (!ValidationHelper.IsEmail(email))
        {
            throw ScimException.InvalidValue($"'{email}' is not a valid email address.");
        }

        var query = userProvider.Get().WhereEquals(nameof(UserInfo.Email), email);
        if (userId > 0)
        {
            query.WhereNotEquals(nameof(UserInfo.UserID), userId);
        }

        if (query.Count > 0)
        {
            throw ScimException.Conflict($"Another user already has the email '{email}'.");
        }
    }

    private ObjectQuery<UserInfo> ManagedUsers() => userProvider.Get().WhereTrue(ScimUserColumns.Managed);

    private static bool TryApplyTerm(ObjectQuery<UserInfo> query, ScimEqualityTerm term)
    {
        string path = term.AttributePath;
        if (string.Equals(path, ScimAttributeNames.Active, StringComparison.OrdinalIgnoreCase))
        {
            if (term.Value.BooleanValue is not { } active)
            {
                throw ScimException.InvalidFilter("'active' must be compared with true or false.");
            }

            query.WhereEquals(nameof(UserInfo.UserEnabled), active);
            return true;
        }

        string value = term.Value.StringValue
            ?? throw ScimException.InvalidFilter($"'{path}' must be compared with a string.");

        if (string.Equals(path, ScimAttributeNames.Id, StringComparison.OrdinalIgnoreCase))
        {
            if (!Guid.TryParse(value, out var id))
            {
                return false;
            }

            query.WhereEquals(nameof(UserInfo.UserGUID), id);
            return true;
        }

        string column = ColumnForPath(path)
            ?? throw ScimException.InvalidFilter($"Filtering on '{path}' is not supported.");
        query.WhereEquals(column, value);
        return true;
    }

    private static string? ColumnForPath(string path) => path.ToLowerInvariant() switch
    {
        "username" => nameof(UserInfo.UserName),
        "externalid" => ScimUserColumns.ExternalId,
        "emails.value" => nameof(UserInfo.Email),
        "name.givenname" => nameof(UserInfo.FirstName),
        "name.familyname" => nameof(UserInfo.LastName),
        _ => null,
    };

    private Dictionary<int, List<ScimGroupReferenceRecord>> LoadGroups(IEnumerable<int> userIds)
    {
        var result = new Dictionary<int, List<ScimGroupReferenceRecord>>();
        var ids = userIds.ToList();
        if (ids.Count == 0 || !settingsService.GetSettings().GroupsEnabled)
        {
            return result;
        }

        var memberships = memberProvider.Get()
            .WhereIn(nameof(ScimGroupMemberInfo.ScimGroupMemberUserID), ids)
            .ToList();
        if (memberships.Count == 0)
        {
            return result;
        }

        var groups = groupProvider.Get()
            .WhereIn(nameof(ScimGroupInfo.ScimGroupID), memberships.Select(m => m.ScimGroupMemberGroupID).Distinct().ToList())
            .ToDictionary(g => g.ScimGroupID);

        foreach (var membership in memberships)
        {
            if (!groups.TryGetValue(membership.ScimGroupMemberGroupID, out var group))
            {
                continue;
            }

            if (!result.TryGetValue(membership.ScimGroupMemberUserID, out var list))
            {
                list = [];
                result[membership.ScimGroupMemberUserID] = list;
            }

            list.Add(new ScimGroupReferenceRecord(group.ScimGroupGuid, group.ScimGroupDisplayName));
        }

        return result;
    }

    private static JsonObject ToJson(UserInfo user, Dictionary<int, List<ScimGroupReferenceRecord>> groups, string baseUrl)
    {
        var record = new ScimUserRecord(
            user.UserGUID,
            user.UserName,
            user.FirstName,
            user.LastName,
            user.Email,
            user.UserEnabled,
            user.GetValue(ScimUserColumns.ExternalId) as string,
            user.UserCreated,
            user.UserLastModified);

        var userGroups = groups.TryGetValue(user.UserID, out var list) ? list : [];
        return ScimUserMapper.ToScim(record, userGroups, baseUrl).ToJson();
    }

    private static bool IsManaged(UserInfo user) => user.GetBooleanValue(ScimUserColumns.Managed, false);

    private static string FormatId(Guid id) => id.ToString("D", CultureInfo.InvariantCulture);
}
