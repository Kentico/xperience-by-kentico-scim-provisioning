using System;
using System.Data;
using System.Collections.Generic;
using System.Linq;

using CMS;
using CMS.DataEngine;
using CMS.Helpers;
using Kentico.Xperience.Labs.ScimProvisioning;

[assembly: RegisterObjectType(typeof(ScimGroupInfo), ScimGroupInfo.OBJECT_TYPE)]

namespace Kentico.Xperience.Labs.ScimProvisioning
{
    /// <summary>
    /// Data container class for <see cref="ScimGroupInfo"/>.
    /// </summary>
    public partial class ScimGroupInfo : AbstractInfo<ScimGroupInfo, IInfoProvider<ScimGroupInfo>>, IInfoWithId, IInfoWithGuid
    {
        /// <summary>
        /// Object type.
        /// </summary>
        public const string OBJECT_TYPE = "kenticolabsscimprovisioning.scimgroup";


        /// <summary>
        /// Type information.
        /// </summary>
        public static readonly ObjectTypeInfo TYPEINFO = new ObjectTypeInfo(typeof(IInfoProvider<ScimGroupInfo>), OBJECT_TYPE, "KenticoLabsScimProvisioning.ScimGroup", "ScimGroupID", "ScimGroupLastModified", "ScimGroupGuid", null, "ScimGroupDisplayName", null, null, null)
        {
            TouchCacheDependencies = true,
            DependsOn = new List<ObjectDependency>()
            {
                new ObjectDependency("ScimGroupRoleID", "cms.role", ObjectDependencyEnum.NotRequired),
            },
        };


        /// <summary>
        /// Scim group ID.
        /// </summary>
        [DatabaseField]
        public virtual int ScimGroupID
        {
            get => ValidationHelper.GetInteger(GetValue(nameof(ScimGroupID)), 0);
            set => SetValue(nameof(ScimGroupID), value);
        }


        /// <summary>
        /// Scim group guid.
        /// </summary>
        [DatabaseField]
        public virtual Guid ScimGroupGuid
        {
            get => ValidationHelper.GetGuid(GetValue(nameof(ScimGroupGuid)), Guid.Empty);
            set => SetValue(nameof(ScimGroupGuid), value);
        }


        /// <summary>
        /// Scim group display name.
        /// </summary>
        [DatabaseField]
        public virtual string ScimGroupDisplayName
        {
            get => ValidationHelper.GetString(GetValue(nameof(ScimGroupDisplayName)), String.Empty);
            set => SetValue(nameof(ScimGroupDisplayName), value);
        }


        /// <summary>
        /// Scim group external id.
        /// </summary>
        [DatabaseField]
        public virtual string ScimGroupExternalId
        {
            get => ValidationHelper.GetString(GetValue(nameof(ScimGroupExternalId)), String.Empty);
            set => SetValue(nameof(ScimGroupExternalId), value, String.Empty);
        }


        /// <summary>
        /// Scim group role ID.
        /// </summary>
        [DatabaseField]
        public virtual int ScimGroupRoleID
        {
            get => ValidationHelper.GetInteger(GetValue(nameof(ScimGroupRoleID)), 0);
            set => SetValue(nameof(ScimGroupRoleID), value, 0);
        }


        /// <summary>
        /// Scim group created.
        /// </summary>
        [DatabaseField]
        public virtual DateTime ScimGroupCreated
        {
            get => ValidationHelper.GetDateTime(GetValue(nameof(ScimGroupCreated)), DateTimeHelper.ZERO_TIME);
            set => SetValue(nameof(ScimGroupCreated), value);
        }


        /// <summary>
        /// Scim group last modified.
        /// </summary>
        [DatabaseField]
        public virtual DateTime ScimGroupLastModified
        {
            get => ValidationHelper.GetDateTime(GetValue(nameof(ScimGroupLastModified)), DateTimeHelper.ZERO_TIME);
            set => SetValue(nameof(ScimGroupLastModified), value);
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
        /// Creates an empty instance of the <see cref="ScimGroupInfo"/> class.
        /// </summary>
        public ScimGroupInfo()
            : base(TYPEINFO)
        {
        }


        /// <summary>
        /// Creates a new instances of the <see cref="ScimGroupInfo"/> class from the given <see cref="DataRow"/>.
        /// </summary>
        /// <param name="dr">DataRow with the object data.</param>
        public ScimGroupInfo(DataRow dr)
            : base(TYPEINFO, dr)
        {
        }
    }
}