using CMS.DataEngine;
using CMS.Membership;

namespace Kentico.Xperience.Labs.ScimProvisioning.Installation;

/// <summary>
/// One database column the module needs.
/// </summary>
internal sealed record ScimFieldDefinition(
    string Name,
    string DataType,
    bool AllowEmpty,
    int Size = 0,
    string? DefaultValue = null,
    string? ReferenceToObjectType = null,
    ObjectDependencyEnum ReferenceType = ObjectDependencyEnum.NotRequired);

/// <summary>
/// Code generation columns of a class, for classes whose columns the generator would infer wrongly from their names.
/// <c>null</c> means no such column.
/// </summary>
internal sealed record ScimCodeGenerationColumns(string? CodeNameColumn, string? DisplayNameColumn, string? GuidColumn);

/// <summary>
/// One module class: code name, display name, primary key column, other columns, and optional code generation columns.
/// </summary>
internal sealed record ScimClassDefinition(
    string ClassName,
    string DisplayName,
    string PrimaryKey,
    IReadOnlyList<ScimFieldDefinition> Fields,
    ScimCodeGenerationColumns? CodeGeneration = null)
{
    public string TableName => ClassName.Replace('.', '_');
}

/// <summary>
/// The schema of the SCIM module. <see cref="ScimModuleInstaller"/> creates whatever is missing at startup, in
/// DancingGoat and in customer databases alike. Class code names come from the generated Info classes
/// (<c>KenticoLabsScimProvisioning.&lt;Entity&gt;</c>, see <see cref="ScimModuleNames.ClassNamespace"/>).
/// </summary>
internal static class ScimSchemaDefinition
{
    public static ScimClassDefinition Group { get; } = new(
        ScimGroupInfo.TYPEINFO.ObjectClassName,
        "SCIM group",
        nameof(ScimGroupInfo.ScimGroupID),
        [
            new(nameof(ScimGroupInfo.ScimGroupGuid), FieldDataType.Guid, AllowEmpty: false),
            new(nameof(ScimGroupInfo.ScimGroupDisplayName), FieldDataType.Text, AllowEmpty: false, Size: 450),
            new(nameof(ScimGroupInfo.ScimGroupExternalId), FieldDataType.Text, AllowEmpty: true, Size: 255),
            new(nameof(ScimGroupInfo.ScimGroupRoleID), FieldDataType.Integer, AllowEmpty: true, ReferenceToObjectType: RoleInfo.OBJECT_TYPE, ReferenceType: ObjectDependencyEnum.NotRequired),
            new(nameof(ScimGroupInfo.ScimGroupCreated), FieldDataType.DateTime, AllowEmpty: false),
            new(nameof(ScimGroupInfo.ScimGroupLastModified), FieldDataType.DateTime, AllowEmpty: false),
        ]);

    public static ScimClassDefinition GroupMember { get; } = new(
        ScimGroupMemberInfo.TYPEINFO.ObjectClassName,
        "SCIM group member",
        nameof(ScimGroupMemberInfo.ScimGroupMemberID),
        [
            new(nameof(ScimGroupMemberInfo.ScimGroupMemberGroupID), FieldDataType.Integer, AllowEmpty: false, ReferenceToObjectType: ScimGroupInfo.OBJECT_TYPE, ReferenceType: ObjectDependencyEnum.Required),
            new(nameof(ScimGroupMemberInfo.ScimGroupMemberUserID), FieldDataType.Integer, AllowEmpty: false, ReferenceToObjectType: UserInfo.OBJECT_TYPE, ReferenceType: ObjectDependencyEnum.Required),
        ]);

    public static ScimClassDefinition Token { get; } = new(
        ScimTokenInfo.TYPEINFO.ObjectClassName,
        "SCIM token",
        nameof(ScimTokenInfo.ScimTokenID),
        [
            new(nameof(ScimTokenInfo.ScimTokenGuid), FieldDataType.Guid, AllowEmpty: false),
            new(nameof(ScimTokenInfo.ScimTokenName), FieldDataType.Text, AllowEmpty: false, Size: 200),
            new(nameof(ScimTokenInfo.ScimTokenPrefix), FieldDataType.Text, AllowEmpty: false, Size: 16),
            new(nameof(ScimTokenInfo.ScimTokenHash), FieldDataType.Text, AllowEmpty: false, Size: 100),
            new(nameof(ScimTokenInfo.ScimTokenCreated), FieldDataType.DateTime, AllowEmpty: false),
            new(nameof(ScimTokenInfo.ScimTokenExpiresAt), FieldDataType.DateTime, AllowEmpty: true),
            new(nameof(ScimTokenInfo.ScimTokenLastUsedAt), FieldDataType.DateTime, AllowEmpty: true),
            new(nameof(ScimTokenInfo.ScimTokenRevoked), FieldDataType.Boolean, AllowEmpty: false, DefaultValue: "false"),
        ],
        // A free-text name, not a code name: without this the generator makes ScimTokenName the code name column
        new ScimCodeGenerationColumns(
            CodeNameColumn: null,
            DisplayNameColumn: nameof(ScimTokenInfo.ScimTokenName),
            GuidColumn: nameof(ScimTokenInfo.ScimTokenGuid)));

    public static ScimClassDefinition RequestLog { get; } = new(
        ScimRequestLogInfo.TYPEINFO.ObjectClassName,
        "SCIM request log",
        nameof(ScimRequestLogInfo.ScimRequestLogID),
        [
            new(nameof(ScimRequestLogInfo.ScimRequestLogTime), FieldDataType.DateTime, AllowEmpty: false),
            new(nameof(ScimRequestLogInfo.ScimRequestLogMethod), FieldDataType.Text, AllowEmpty: false, Size: 10),
            new(nameof(ScimRequestLogInfo.ScimRequestLogPath), FieldDataType.Text, AllowEmpty: false, Size: 450),
            new(nameof(ScimRequestLogInfo.ScimRequestLogStatus), FieldDataType.Integer, AllowEmpty: false),
            new(nameof(ScimRequestLogInfo.ScimRequestLogResourceType), FieldDataType.Text, AllowEmpty: true, Size: 20),
            new(nameof(ScimRequestLogInfo.ScimRequestLogResourceId), FieldDataType.Text, AllowEmpty: true, Size: 100),
            new(nameof(ScimRequestLogInfo.ScimRequestLogOutcome), FieldDataType.Text, AllowEmpty: false, Size: 450),
            new(nameof(ScimRequestLogInfo.ScimRequestLogTokenPrefix), FieldDataType.Text, AllowEmpty: true, Size: 16),
        ]);

    public static ScimClassDefinition Settings { get; } = new(
        ScimSettingsInfo.TYPEINFO.ObjectClassName,
        "SCIM settings",
        nameof(ScimSettingsInfo.ScimSettingsID),
        [
            new(nameof(ScimSettingsInfo.ScimSettingsMode), FieldDataType.Text, AllowEmpty: false, Size: 30),
            new(nameof(ScimSettingsInfo.ScimSettingsAllowAdministratorRoleMapping), FieldDataType.Boolean, AllowEmpty: false, DefaultValue: "false"),
            new(nameof(ScimSettingsInfo.ScimSettingsAdoptionExclusions), FieldDataType.LongText, AllowEmpty: true),
            new(nameof(ScimSettingsInfo.ScimSettingsLogRetentionDays), FieldDataType.Integer, AllowEmpty: false, DefaultValue: "30"),
            new(nameof(ScimSettingsInfo.ScimSettingsRateLimitPerMinute), FieldDataType.Integer, AllowEmpty: false, DefaultValue: "600"),
            new(nameof(ScimSettingsInfo.ScimSettingsLastModified), FieldDataType.DateTime, AllowEmpty: false),
        ]);

    /// <summary>
    /// Module classes in creation order (referenced classes first).
    /// </summary>
    public static IReadOnlyList<ScimClassDefinition> Classes { get; } = [Group, GroupMember, Token, RequestLog, Settings];

    /// <summary>
    /// Custom columns on <c>CMS.User</c>.
    /// </summary>
    public static IReadOnlyList<ScimFieldDefinition> UserFields { get; } =
    [
        new(ScimUserColumns.ExternalId, FieldDataType.Text, AllowEmpty: true, Size: 255),
        new(ScimUserColumns.Managed, FieldDataType.Boolean, AllowEmpty: false, DefaultValue: "false"),
    ];

    /// <summary>
    /// Indexes the class definitions cannot express: name, table, columns, unique.
    /// </summary>
    public static IReadOnlyList<(string Name, string Table, string Columns, bool Unique)> Indexes { get; } =
    [
        ($"IX_{Group.TableName}_ScimGroupGuid", Group.TableName, "[ScimGroupGuid]", true),
        ($"IX_{GroupMember.TableName}_GroupID_UserID", GroupMember.TableName, "[ScimGroupMemberGroupID], [ScimGroupMemberUserID]", true),
        ($"IX_{GroupMember.TableName}_UserID", GroupMember.TableName, "[ScimGroupMemberUserID]", false),
        ($"IX_{Token.TableName}_ScimTokenPrefix", Token.TableName, "[ScimTokenPrefix]", false),
        ($"IX_{RequestLog.TableName}_ScimRequestLogTime", RequestLog.TableName, "[ScimRequestLogTime]", false),
    ];
}
