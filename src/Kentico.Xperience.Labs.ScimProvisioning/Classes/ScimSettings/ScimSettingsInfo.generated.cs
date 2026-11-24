using System;
using System.Data;

using CMS;
using CMS.DataEngine;
using CMS.Helpers;
using Kentico.Xperience.Labs.ScimProvisioning;

[assembly: RegisterObjectType(typeof(ScimSettingsInfo), ScimSettingsInfo.OBJECT_TYPE)]

namespace Kentico.Xperience.Labs.ScimProvisioning
{
    /// <summary>
    /// Data container class for <see cref="ScimSettingsInfo"/>.
    /// </summary>
    public partial class ScimSettingsInfo : AbstractInfo<ScimSettingsInfo, IInfoProvider<ScimSettingsInfo>>, IInfoWithId
    {
        /// <summary>
        /// Object type.
        /// </summary>
        public const string OBJECT_TYPE = "kenticolabsscimprovisioning.scimsettings";


        /// <summary>
        /// Type information.
        /// </summary>
        public static readonly ObjectTypeInfo TYPEINFO = new ObjectTypeInfo(typeof(IInfoProvider<ScimSettingsInfo>), OBJECT_TYPE, "KenticoLabsScimProvisioning.ScimSettings", "ScimSettingsID", "ScimSettingsLastModified", null, null, null, null, null, null)
        {
            TouchCacheDependencies = true,
        };


        /// <summary>
        /// Scim settings ID.
        /// </summary>
        [DatabaseField]
        public virtual int ScimSettingsID
        {
            get => ValidationHelper.GetInteger(GetValue(nameof(ScimSettingsID)), 0);
            set => SetValue(nameof(ScimSettingsID), value);
        }


        /// <summary>
        /// Scim settings mode.
        /// </summary>
        [DatabaseField]
        public virtual string ScimSettingsMode
        {
            get => ValidationHelper.GetString(GetValue(nameof(ScimSettingsMode)), String.Empty);
            set => SetValue(nameof(ScimSettingsMode), value);
        }


        /// <summary>
        /// Scim settings allow administrator role mapping.
        /// </summary>
        [DatabaseField]
        public virtual bool ScimSettingsAllowAdministratorRoleMapping
        {
            get => ValidationHelper.GetBoolean(GetValue(nameof(ScimSettingsAllowAdministratorRoleMapping)), false);
            set => SetValue(nameof(ScimSettingsAllowAdministratorRoleMapping), value);
        }


        /// <summary>
        /// Scim settings adoption exclusions.
        /// </summary>
        [DatabaseField]
        public virtual string ScimSettingsAdoptionExclusions
        {
            get => ValidationHelper.GetString(GetValue(nameof(ScimSettingsAdoptionExclusions)), String.Empty);
            set => SetValue(nameof(ScimSettingsAdoptionExclusions), value, String.Empty);
        }


        /// <summary>
        /// Scim settings log retention days.
        /// </summary>
        [DatabaseField]
        public virtual int ScimSettingsLogRetentionDays
        {
            get => ValidationHelper.GetInteger(GetValue(nameof(ScimSettingsLogRetentionDays)), 30);
            set => SetValue(nameof(ScimSettingsLogRetentionDays), value);
        }


        /// <summary>
        /// Scim settings rate limit per minute.
        /// </summary>
        [DatabaseField]
        public virtual int ScimSettingsRateLimitPerMinute
        {
            get => ValidationHelper.GetInteger(GetValue(nameof(ScimSettingsRateLimitPerMinute)), 600);
            set => SetValue(nameof(ScimSettingsRateLimitPerMinute), value);
        }


        /// <summary>
        /// Scim settings last modified.
        /// </summary>
        [DatabaseField]
        public virtual DateTime ScimSettingsLastModified
        {
            get => ValidationHelper.GetDateTime(GetValue(nameof(ScimSettingsLastModified)), DateTimeHelper.ZERO_TIME);
            set => SetValue(nameof(ScimSettingsLastModified), value);
        }


        /// <summary>
        /// Deletes the object using appropriate provider.
        /// </summary>
        protected override void DeleteObject()
        {
            Provider.Delete(this);
        }


        /// <summary>
        /// Updates the object using appropriate provider.
        /// </summary>
        protected override void SetObject()
        {
            Provider.Set(this);
        }


        /// <summary>
        /// Creates an empty instance of the <see cref="ScimSettingsInfo"/> class.
        /// </summary>
        public ScimSettingsInfo()
            : base(TYPEINFO)
        {
        }


        /// <summary>
        /// Creates a new instances of the <see cref="ScimSettingsInfo"/> class from the given <see cref="DataRow"/>.
        /// </summary>
        /// <param name="dr">DataRow with the object data.</param>
        public ScimSettingsInfo(DataRow dr)
            : base(TYPEINFO, dr)
        {
        }
    }
}