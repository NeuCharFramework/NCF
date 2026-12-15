/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: Program.cs
    File description: Program related implementation

    Created by: Senparc - 20241119

    Modified by: Senparc - 20260702
    Change description: v0.11.0-preview2 synchronize changes within the master/main baseline and complete recursive dependency version handling

    Modified by: Senparc - 20260724
    Change description: v0.0.5 Updated module behavior and related support.

    Modified by: Senparc - 20261119
    Change description: v0.0.22 Updated module behavior, localization metadata, and English source comments

    Modified by: Senparc - 20261203
    Change description: v1.0.1-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.1-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Aspire.Hosting;
using Projects;
using Senparc.Ncf.Core.WebApi;
using System.Text;

var builder = DistributedApplication.CreateBuilder(args);

var accounts = builder.AddProject<Senparc_Xncf_Accounts>(
        NcfWebApiHelper.GetXncfProjectName<Senparc_Xncf_Accounts>(),
        launchProfileName: "https")
    .WithExternalHttpEndpoints();

var ncfWeb = builder.AddProject<Senparc_Web>(
        NcfWebApiHelper.GetXncfProjectName<Senparc_Web>(),
        launchProfileName: "http")
    .WithReference(accounts)
    .WithExternalHttpEndpoints();

var installerProjectPath = FindInstallerProjectPath();
if (installerProjectPath != null)
{
    // Source checkouts can run Installer as a separate Aspire project; package-only
    // Templates keep Installer inside Senparc.Web and do not invent a missing project.
    var installer = builder.AddProject(
            "installer",
            installerProjectPath,
            launchProfileName: "https")
        .WithExternalHttpEndpoints();
    ncfWeb.WithReference(installer);
}

// Keep legacy code page support used by existing modules.
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

builder.Build().Run();

static string? FindInstallerProjectPath()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory != null)
    {
        var candidate = Path.Combine(
            directory.FullName,
            "src",
            "Extensions",
            "System",
            "Senparc.Xncf.Installer",
            "[5930]Senparc.Xncf.Installer.csproj");
        if (File.Exists(candidate))
        {
            return candidate;
        }

        directory = directory.Parent;
    }

    return null;
}
