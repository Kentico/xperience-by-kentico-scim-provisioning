using System;
using System.Data;
using System.Collections.Generic;
using System.Linq;

using CMS;
using CMS.DataEngine;
using CMS.Helpers;
using Kentico.Xperience.Labs.ScimProvisioning;

[assembly: RegisterObjectType(typeof(ScimGroupMemberInfo), ScimGroupMemberInfo.OBJECT_TYPE)]

namespace Kentico.Xperience.Labs.ScimProvisioning
{
    /// <summary>
    /// Data container class for <see cref="ScimGroupMemberInfo"/>.
    /// </summary>
    public partial class ScimGroupMemberInfo : AbstractInfo<ScimGroupMemberInfo, IInfoProvider<ScimGroupMemberInfo>>, IInfoWithId
    {
        /// <summary>
        /// Object type.
        /// </summary>
        public const string OBJECT_TYPE = "kenticolabsscimprovisioning.scimgroupmember";


        /// <summary>
        /// Type information.
        /// </summary>
        public static readonly ObjectTypeInfo TYPEINFO = new ObjectTypeInfo(typeof(IInfoProvider<ScimGroupMemberInfo>), OBJECT_TYPE, "KenticoLabsScimProvisioning.ScimGroupMember", "ScimGroupMemberID", null, null, null, null, null, null, null)
        {
            TouchCacheDependencies = true,
            DependsOn = new List<ObjectDependency>()
            {
                new ObjectDependency("ScimGroupMemberGroupID", "kenticolabsscimprovisioning.scimgroup", ObjectDependencyEnum.Required),
                new ObjectDependency("ScimGroupMemberUserID", "cms.user", ObjectDependencyEnum.Required),
            },
        };


        /// <summary>
        /// Scim group member ID.
        /// </summary>
        [DatabaseField]
        public virtual int ScimGroupMemberID
        {
            get => ValidationHelper.GetInteger(GetValue(nameof(ScimGroupMemberID)), 0);
            set => SetValue(nameof(ScimGroupMemberID), value);
        }


        /// <summary>
        /// Scim group member group ID.
        /// </summary>
        [DatabaseField]
        public virtual int ScimGroupMemberGroupID
        {
            get => ValidationHelper.GetInteger(GetValue(nameof(ScimGroupMemberGroupID)), 0);
            set => SetValue(nameof(ScimGroupMemberGroupID), value);
        }


        /// <summary>
        /// Scim group member user ID.
        /// </summary>
        [DatabaseField]
        public virtual int ScimGroupMemberUserID
        {
            get => ValidationHelper.GetInteger(GetValue(nameof(ScimGroupMemberUserID)), 0);
            set => SetValue(nameof(ScimGroupMemberUserID), value);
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
        /// Creates an empty instance of the <see cref="ScimGroupMemberInfo"/> class.
        /// </summary>
        public ScimGroupMemberInfo()
            : base(TYPEINFO)
        {
        }


        /// <summary>
        /// Creates a new instances of the <see cref="ScimGroupMemberInfo"/> class from the given <see cref="DataRow"/>.
        /// </summary>
        /// <param name="dr">DataRow with the object data.</param>
        public ScimGroupMemberInfo(DataRow dr)
            : base(TYPEINFO, dr)
        {
        }
    }
}