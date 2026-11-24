using System;

using CMS.EmailEngine;

using Kentico.Membership;
using Kentico.Xperience.Admin.Base.Authentication;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DancingGoat;

/// <summary>
/// Configures email sending and local development options from the configuration ('appsettings.Development.json',
/// 'appsettings.CI.json'). Kept out of 'Program.cs' so Dancing Goat template updates do not conflict with it.
/// </summary>
public static class LocalEnvironmentConfiguration
{
    private const string SMTP_SECTION = "SmtpOptions";
    private const string SYSTEM_EMAIL_SECTION = "SystemEmailOptions";
    private const string EMAIL_QUEUE_SECTION = "EmailQueueOptions";
    private const string ADMIN_EXPIRE_MINUTES_CONFIGURATION_KEY = "AdminIdentityOptions:ExpireTimeSpanMinutes";
    private const string ADMIN_SECURITY_STAMP_INTERVAL_CONFIGURATION_KEY = "AdminSecurityStampValidatorOptions:ValidationInterval";


    /// <summary>
    /// Registers SMTP (the fallback for system emails, notifications, and every email channel without its own
    /// configuration), binds <see cref="SmtpOptions"/>, <see cref="SystemEmailOptions"/>, and <see cref="EmailQueueOptions"/>
    /// to their sections and, when <c>AdminIdentityOptions:ExpireTimeSpanMinutes</c> is set, overrides the administration
    /// authentication cookie expiration. When <c>AdminSecurityStampValidatorOptions:ValidationInterval</c> is set, it
    /// replaces the administration security stamp check interval (30 minutes by default; <c>00:00:00</c> checks every request,
    /// so SCIM deactivation ends open sessions at once).
    /// </summary>
    /// <remarks>
    /// <c>CMSProcessContactActionsInterval</c> needs no registration; Xperience reads it from the configuration.
    /// </remarks>
    /// <param name="builder">The web application builder.</param>
    public static void AddDancingGoatLocalEnvironment(this WebApplicationBuilder builder)
    {
        builder.Services.AddXperienceSmtp();
        builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SMTP_SECTION));
        builder.Services.Configure<SystemEmailOptions>(builder.Configuration.GetSection(SYSTEM_EMAIL_SECTION));
        builder.Services.Configure<EmailQueueOptions>(builder.Configuration.GetSection(EMAIL_QUEUE_SECTION));

        if (builder.Configuration.GetValue<int?>(ADMIN_EXPIRE_MINUTES_CONFIGURATION_KEY) is { } minutes)
        {
            // Post-configuration wins over the demo expiration set in 'Program.cs'
            builder.Services.PostConfigure<AdminIdentityOptions>(options =>
                options.AuthenticationOptions.ExpireTimeSpan = TimeSpan.FromMinutes(minutes));
        }

        if (builder.Configuration.GetValue<TimeSpan?>(ADMIN_SECURITY_STAMP_INTERVAL_CONFIGURATION_KEY) is { } interval)
        {
            builder.Services.Configure<AdminSecurityStampValidatorOptions>(options => options.ValidationInterval = interval);
        }
    }
}
