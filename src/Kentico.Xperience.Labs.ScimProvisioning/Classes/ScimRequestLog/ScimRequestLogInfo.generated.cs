using System;
using System.Data;

using CMS;
using CMS.DataEngine;
using CMS.Helpers;
using Kentico.Xperience.Labs.ScimProvisioning;

[assembly: RegisterObjectType(typeof(ScimRequestLogInfo), ScimRequestLogInfo.OBJECT_TYPE)]

namespace Kentico.Xperience.Labs.ScimProvisioning
{
    /// <summary>
    /// Data container class for <see cref="ScimRequestLogInfo"/>.
    /// </summary>
    public partial class ScimRequestLogInfo : AbstractInfo<ScimRequestLogInfo, IInfoProvider<ScimRequestLogInfo>>, IInfoWithId
    {
        /// <summary>
        /// Object type.
        /// </summary>
        public const string OBJECT_TYPE = "kenticolabsscimprovisioning.scimrequestlog";


        /// <summary>
        /// Type information.
        /// </summary>
        public static readonly ObjectTypeInfo TYPEINFO = new ObjectTypeInfo(typeof(IInfoProvider<ScimRequestLogInfo>), OBJECT_TYPE, "KenticoLabsScimProvisioning.ScimRequestLog", "ScimRequestLogID", null, null, null, null, null, null, null)
        {
            TouchCacheDependencies = true,
        };


        /// <summary>
        /// Scim request log ID.
        /// </summary>
        [DatabaseField]
        public virtual int ScimRequestLogID
        {
            get => ValidationHelper.GetInteger(GetValue(nameof(ScimRequestLogID)), 0);
            set => SetValue(nameof(ScimRequestLogID), value);
        }


        /// <summary>
        /// Scim request log time.
        /// </summary>
        [DatabaseField]
        public virtual DateTime ScimRequestLogTime
        {
            get => ValidationHelper.GetDateTime(GetValue(nameof(ScimRequestLogTime)), DateTimeHelper.ZERO_TIME);
            set => SetValue(nameof(ScimRequestLogTime), value);
        }


        /// <summary>
        /// Scim request log method.
        /// </summary>
        [DatabaseField]
        public virtual string ScimRequestLogMethod
        {
            get => ValidationHelper.GetString(GetValue(nameof(ScimRequestLogMethod)), String.Empty);
            set => SetValue(nameof(ScimRequestLogMethod), value);
        }


        /// <summary>
        /// Scim request log path.
        /// </summary>
        [DatabaseField]
        public virtual string ScimRequestLogPath
        {
            get => ValidationHelper.GetString(GetValue(nameof(ScimRequestLogPath)), String.Empty);
            set => SetValue(nameof(ScimRequestLogPath), value);
        }


        /// <summary>
        /// Scim request log status.
        /// </summary>
        [DatabaseField]
        public virtual int ScimRequestLogStatus
        {
            get => ValidationHelper.GetInteger(GetValue(nameof(ScimRequestLogStatus)), 0);
            set => SetValue(nameof(ScimRequestLogStatus), value);
        }


        /// <summary>
        /// Scim request log resource type.
        /// </summary>
        [DatabaseField]
        public virtual string ScimRequestLogResourceType
        {
            get => ValidationHelper.GetString(GetValue(nameof(ScimRequestLogResourceType)), String.Empty);
            set => SetValue(nameof(ScimRequestLogResourceType), value, String.Empty);
        }


        /// <summary>
        /// Scim request log resource id.
        /// </summary>
        [DatabaseField]
        public virtual string ScimRequestLogResourceId
        {
            get => ValidationHelper.GetString(GetValue(nameof(ScimRequestLogResourceId)), String.Empty);
            set => SetValue(nameof(ScimRequestLogResourceId), value, String.Empty);
        }


        /// <summary>
        /// Scim request log outcome.
        /// </summary>
        [DatabaseField]
        public virtual string ScimRequestLogOutcome
        {
            get => ValidationHelper.GetString(GetValue(nameof(ScimRequestLogOutcome)), String.Empty);
            set => SetValue(nameof(ScimRequestLogOutcome), value);
        }


        /// <summary>
        /// Scim request log token prefix.
        /// </summary>
        [DatabaseField]
        public virtual string ScimRequestLogTokenPrefix
        {
            get => ValidationHelper.GetString(GetValue(nameof(ScimRequestLogTokenPrefix)), String.Empty);
            set => SetValue(nameof(ScimRequestLogTokenPrefix), value, String.Empty);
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
        /// Creates an empty instance of the <see cref="ScimRequestLogInfo"/> class.
        /// </summary>
        public ScimRequestLogInfo()
            : base(TYPEINFO)
        {
        }


        /// <summary>
        /// Creates a new instances of the <see cref="ScimRequestLogInfo"/> class from the given <see cref="DataRow"/>.
        /// </summary>
        /// <param name="dr">DataRow with the object data.</param>
        public ScimRequestLogInfo(DataRow dr)
            : base(TYPEINFO, dr)
        {
        }
    }
}