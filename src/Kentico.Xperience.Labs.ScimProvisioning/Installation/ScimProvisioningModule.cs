using CMS;
using CMS.Base;
using CMS.Core;
using CMS.DataEngine;

using Kentico.Xperience.Labs.ScimProvisioning.Installation;

using Microsoft.Extensions.DependencyInjection;

[assembly: RegisterModule(typeof(ScimProvisioningModule))]

namespace Kentico.Xperience.Labs.ScimProvisioning.Installation;

/// <summary>
/// Runs the <see cref="ScimModuleInstaller"/> once the application is initialized.
/// </summary>
internal sealed class ScimProvisioningModule : Module
{
    private IServiceProvider? services;

    public ScimProvisioningModule()
        : base("Kentico.Xperience.Labs.ScimProvisioning")
    {
    }

    protected override void OnInit(ModuleInitParameters parameters)
    {
        base.OnInit(parameters);

        services = parameters.Services;
        ApplicationEvents.Initialized.Execute += Install;
    }

    private void Install(object? sender, EventArgs e) => services?.GetRequiredService<ScimModuleInstaller>().Install();
}
