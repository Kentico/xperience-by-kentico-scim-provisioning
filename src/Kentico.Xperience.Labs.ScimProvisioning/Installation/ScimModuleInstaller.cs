using CMS.DataEngine;
using CMS.FormEngine;
using CMS.Membership;
using CMS.Modules;

using Microsoft.Extensions.Logging;

namespace Kentico.Xperience.Labs.ScimProvisioning.Installation;

/// <summary>
/// Creates the SCIM module, its classes, the two <c>CMS_User</c> columns, and indexes in databases that miss them
/// (NuGet customers). Creates only what is missing and never changes existing columns, so it is a no-op where the
/// schema exists. New user fields are merged into the existing <c>CMS.User</c> definition, so customers' own custom
/// user fields stay (source plan "Installing and removing the custom columns").
/// </summary>
internal sealed partial class ScimModuleInstaller(IInfoProvider<ResourceInfo> resourceProvider, ILogger<ScimModuleInstaller> logger)
{
    /// <summary>
    /// Creates what is missing. Failures are logged, not thrown, so the application still starts; SCIM requests
    /// then fail until the schema exists.
    /// </summary>
    public void Install()
    {
        try
        {
            var resource = EnsureResource();
            foreach (var definition in ScimSchemaDefinition.Classes)
            {
                EnsureClass(resource, definition);
            }

            EnsureFields(DataClassInfoProvider.GetDataClassInfo(UserInfo.OBJECT_TYPE, true), ScimSchemaDefinition.UserFields);
            EnsureIndexes();
        }
        catch (Exception ex)
        {
            LogInstallFailed(logger, ex);
        }
    }

    private ResourceInfo EnsureResource()
    {
        var resource = resourceProvider.Get(ScimModuleNames.ModuleName);
        if (resource is not null)
        {
            return resource;
        }

        resource = new ResourceInfo
        {
            ResourceName = ScimModuleNames.ModuleName,
            ResourceDisplayName = ScimModuleNames.ModuleDisplayName,
            ResourceDescription = "Provisions administration users and roles from identity providers through SCIM 2.0.",
            ResourceIsInDevelopment = false,
        };
        resourceProvider.Set(resource);
        LogCreated(logger, "module", ScimModuleNames.ModuleName);
        return resource;
    }

    private void EnsureClass(ResourceInfo resource, ScimClassDefinition definition)
    {
        var dataClass = DataClassInfoProvider.GetDataClassInfo(definition.ClassName, false);
        if (dataClass is not null)
        {
            EnsureFields(dataClass, definition.Fields);
            if (ApplyCodeGenerationSettings(dataClass, definition))
            {
                DataClassInfoProvider.ProviderObject.Set(dataClass);
                LogUpdatedCodeGeneration(logger, definition.ClassName);
            }

            return;
        }

        var form = FormHelper.GetBasicFormDefinition(definition.PrimaryKey);
        foreach (var field in definition.Fields)
        {
            form.AddFormItem(CreateField(field));
        }

        // New(objectType) takes the data class object type, not the class name
        dataClass = DataClassInfo.New(DataClassInfo.OBJECT_TYPE);
        dataClass.ClassName = definition.ClassName;
        dataClass.ClassDisplayName = definition.DisplayName;
        dataClass.ClassTableName = definition.TableName;
        dataClass.ClassResourceID = resource.ResourceID;
        dataClass.ClassType = ClassType.OTHER;
        dataClass.ClassFormDefinition = form.GetXmlDefinition();
        ApplyCodeGenerationSettings(dataClass, definition);

        // Saving a class creates its table from the form definition
        DataClassInfoProvider.ProviderObject.Set(dataClass);
        LogCreated(logger, "class", definition.ClassName);
    }

    // Sets the code generation columns the definition names; returns whether anything changed. The generator reads
    // them; without them it infers columns from their names (ScimTokenName would become a code name).
    private static bool ApplyCodeGenerationSettings(DataClassInfo dataClass, ScimClassDefinition definition)
    {
        if (definition.CodeGeneration is not { } wanted)
        {
            return false;
        }

        var settings = dataClass.ClassCodeGenerationSettingsInfo ?? new ClassCodeGenerationSettings();
        if (Same(settings.CodeNameColumn, wanted.CodeNameColumn)
            && Same(settings.DisplayNameColumn, wanted.DisplayNameColumn)
            && Same(settings.GuidColumn, wanted.GuidColumn))
        {
            return false;
        }

        settings.CodeNameColumn = wanted.CodeNameColumn;
        settings.DisplayNameColumn = wanted.DisplayNameColumn;
        settings.GuidColumn = wanted.GuidColumn;
        dataClass.ClassCodeGenerationSettingsInfo = settings;
        return true;

        static bool Same(string? current, string? expected) =>
            string.Equals(current ?? string.Empty, expected ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    private void EnsureFields(DataClassInfo dataClass, IReadOnlyList<ScimFieldDefinition> fields)
    {
        var form = new FormInfo(dataClass.ClassFormDefinition);
        var missing = fields.Where(f => !form.FieldExists(f.Name)).ToList();
        if (missing.Count == 0)
        {
            return;
        }

        foreach (var field in missing)
        {
            form.AddFormItem(CreateField(field));
            LogCreated(logger, "column", $"{dataClass.ClassName}.{field.Name}");
        }

        dataClass.ClassFormDefinition = form.GetXmlDefinition();

        // Saving the definition adds the new columns to the table
        DataClassInfoProvider.ProviderObject.Set(dataClass);
    }

    private static FormFieldInfo CreateField(ScimFieldDefinition definition)
    {
        var field = new FormFieldInfo
        {
            Name = definition.Name,
            DataType = definition.DataType,
            AllowEmpty = definition.AllowEmpty,
            Enabled = true,
            Visible = false,
            Guid = Guid.NewGuid(),
        };

        if (definition.Size > 0)
        {
            field.Size = definition.Size;
        }

        if (definition.DataType == FieldDataType.DateTime)
        {
            field.Precision = 7;
        }

        if (definition.DefaultValue is not null)
        {
            field.SetPropertyValue(FormFieldPropertyEnum.DefaultValue, definition.DefaultValue);
        }

        if (definition.ReferenceToObjectType is not null)
        {
            field.ReferenceToObjectType = definition.ReferenceToObjectType;
            field.ReferenceType = definition.ReferenceType;
        }

        return field;
    }

    private static void EnsureIndexes()
    {
        foreach (var (name, table, columns, unique) in ScimSchemaDefinition.Indexes)
        {
            string uniqueKeyword = unique ? "UNIQUE " : string.Empty;
            string sql = $"""
                IF OBJECT_ID(N'[dbo].[{table}]') IS NOT NULL
                    AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'{name}' AND object_id = OBJECT_ID(N'[dbo].[{table}]'))
                    CREATE {uniqueKeyword}NONCLUSTERED INDEX [{name}] ON [dbo].[{table}] ({columns});
                """;
            ConnectionHelper.ExecuteNonQuery(sql, null, QueryTypeEnum.SQLQuery);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "SCIM Provisioning could not create its database schema.")]
    private static partial void LogInstallFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "SCIM Provisioning installer created {Kind} {Name}.")]
    private static partial void LogCreated(ILogger logger, string kind, string name);

    [LoggerMessage(Level = LogLevel.Information, Message = "SCIM Provisioning installer updated the code generation settings of class {Name}.")]
    private static partial void LogUpdatedCodeGeneration(ILogger logger, string name);
}
