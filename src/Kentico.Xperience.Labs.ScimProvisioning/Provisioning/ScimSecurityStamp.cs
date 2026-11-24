using System.Security.Cryptography;

namespace Kentico.Xperience.Labs.ScimProvisioning.Provisioning;

/// <summary>
/// New values for <c>UserInfo.UserSecurityStamp</c>. Administration sessions keep the stamp they signed in with;
/// the security stamp validator signs them out when it no longer matches (PLAN D16).
/// </summary>
internal static class ScimSecurityStamp
{
    /// <summary>
    /// A random stamp (20 bytes as hex, like ASP.NET Core Identity's 20-byte stamps).
    /// </summary>
    public static string Create() => Convert.ToHexString(RandomNumberGenerator.GetBytes(20));
}
