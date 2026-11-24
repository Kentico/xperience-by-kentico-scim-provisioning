using System;
using System.Data;

using CMS;
using CMS.DataEngine;
using CMS.Helpers;
using Kentico.Xperience.Labs.ScimProvisioning;

[assembly: RegisterObjectType(typeof(ScimTokenInfo), ScimTokenInfo.OBJECT_TYPE)]

namespace Kentico.Xperience.Labs.ScimProvisioning
{
    /// <summary>
    /// Data container class for <see cref="ScimTokenInfo"/>.
    /// </summary>
    public partial class ScimTokenInfo : AbstractInfo<ScimTokenInfo, IInfoProvider<ScimTokenInfo>>, IInfoWithId, IInfoWithGuid
    {
        /// <summary>
        /// Object type.
        /// </summary>
        public const string OBJECT_TYPE = "kenticolabsscimprovisioning.scimtoken";


        /// <summary>
        /// Type information.
        /// </summary>
        public static readonly ObjectTypeInfo TYPEINFO = new ObjectTypeInfo(typeof(IInfoProvider<ScimTokenInfo>), OBJECT_TYPE, "KenticoLabsScimProvisioning.ScimToken", "ScimTokenID", null, "ScimTokenGuid", null, "ScimTokenName", null, null, null)
        {
            TouchCacheDependencies = true,
        };


        /// <summary>
        /// Scim token ID.
        /// </summary>
        [DatabaseField]
        public virtual int ScimTokenID
        {
            get => ValidationHelper.GetInteger(GetValue(nameof(ScimTokenID)), 0);
            set => SetValue(nameof(ScimTokenID), value);
        }


        /// <summary>
        /// Scim token guid.
        /// </summary>
        [DatabaseField]
        public virtual Guid ScimTokenGuid
        {
            get => ValidationHelper.GetGuid(GetValue(nameof(ScimTokenGuid)), Guid.Empty);
            set => SetValue(nameof(ScimTokenGuid), value);
        }


        /// <summary>
        /// Scim token name.
        /// </summary>
        [DatabaseField]
        public virtual string ScimTokenName
        {
            get => ValidationHelper.GetString(GetValue(nameof(ScimTokenName)), String.Empty);
            set => SetValue(nameof(ScimTokenName), value);
        }


        /// <summary>
        /// Scim token prefix.
        /// </summary>
        [DatabaseField]
        public virtual string ScimTokenPrefix
        {
            get => ValidationHelper.GetString(GetValue(nameof(ScimTokenPrefix)), String.Empty);
            set => SetValue(nameof(ScimTokenPrefix), value);
        }


        /// <summary>
        /// Scim token hash.
        /// </summary>
        [DatabaseField]
        public virtual string ScimTokenHash
        {
            get => ValidationHelper.GetString(GetValue(nameof(ScimTokenHash)), String.Empty);
            set => SetValue(nameof(ScimTokenHash), value);
        }


        /// <summary>
        /// Scim token created.
        /// </summary>
        [DatabaseField]
        public virtual DateTime ScimTokenCreated
        {
            get => ValidationHelper.GetDateTime(GetValue(nameof(ScimTokenCreated)), DateTimeHelper.ZERO_TIME);
            set => SetValue(nameof(ScimTokenCreated), value);
        }


        /// <summary>
        /// Scim token expires at.
        /// </summary>
        [DatabaseField]
        public virtual DateTime ScimTokenExpiresAt
        {
            get => ValidationHelper.GetDateTime(GetValue(nameof(ScimTokenExpiresAt)), DateTimeHelper.ZERO_TIME);
            set => SetValue(nameof(ScimTokenExpiresAt), value, DateTimeHelper.ZERO_TIME);
        }


        /// <summary>
        /// Scim token last used at.
        /// </summary>
        [DatabaseField]
        public virtual DateTime ScimTokenLastUsedAt
        {
            get => ValidationHelper.GetDateTime(GetValue(nameof(ScimTokenLastUsedAt)), DateTimeHelper.ZERO_TIME);
            set => SetValue(nameof(ScimTokenLastUsedAt), value, DateTimeHelper.ZERO_TIME);
        }


        /// <summary>
        /// Scim token revoked.
        /// </summary>
        [DatabaseField]
        public virtual bool ScimTokenRevoked
        {
            get => ValidationHelper.GetBoolean(GetValue(nameof(ScimTokenRevoked)), false);
            set => SetValue(nameof(ScimTokenRevoked), value);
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
        /// Creates an empty instance of the <see cref="ScimTokenInfo"/> class.
        /// </summary>
        public ScimTokenInfo()
            : base(TYPEINFO)
        {
        }


        /// <summary>
        /// Creates a new instances of the <see cref="ScimTokenInfo"/> class from the given <see cref="DataRow"/>.
        /// </summary>
        /// <param name="dr">DataRow with the object data.</param>
        public ScimTokenInfo(DataRow dr)
            : base(TYPEINFO, dr)
        {
        }
    }
}