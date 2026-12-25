using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LibAppInstallWork.Models;
using LibAppInstallWork.ToolCommands.HtmlUpdater;
using ParametersManagement.LibParameters;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;
using ToolsManagement.Installer.Maintenance;

namespace LibAppInstallWork.ToolCommands.MaintenancePage;

public sealed class MaintenancePageParameters : IParameters
{
    private const string PageFileNameInPublicHtml = "index.html";

    private MaintenancePageParameters(string siteDomain, string? pageFileName,
        InstallerBaseParameters installerBaseParameters)
    {
        SiteDomain = siteDomain;
        PageFileName = pageFileName;
        InstallerBaseParameters = installerBaseParameters;
    }

    public string SiteDomain { get; }

    //დროებითი გვერდის ფაილი ჩართვისთვის; null — გამორთვა
    public string? PageFileName { get; }
    public InstallerBaseParameters InstallerBaseParameters { get; }

    public bool CheckBeforeSave()
    {
        return true;
    }

    public static async ValueTask<MaintenancePageParameters?> Create(SupportToolsParameters supportToolsParameters,
        string projectName, ServerInfoModel serverInfo, bool turnOn, CancellationToken cancellationToken = default)
    {
        string? siteDomain = serverInfo.SiteDomain?.Trim();
        if (!MaintenancePageSwitcher.IsValidSiteDomain(siteDomain))
        {
            StShared.WriteErrorLine(
                $"Site Domain of server {serverInfo.GetItemKey()} must be a lower-case domain name, like app.example.ge",
                true);
            return null;
        }

        string? pageFileName = null;
        if (turnOn)
        {
            (pageFileName, string? error) = FindPageFile(supportToolsParameters, projectName);
            if (pageFileName is null)
            {
                StShared.WriteErrorLine(error ?? "The maintenance page is not found", true);
                return null;
            }
        }

        var installerBaseParameters =
            await InstallerBaseParameters.Create(supportToolsParameters, projectName, serverInfo, cancellationToken);
        return installerBaseParameters is null
            ? null
            : new MaintenancePageParameters(siteDomain!, pageFileName, installerBaseParameters);
    }

    //გვერდი პროექტის MaintenanceGitName git-ის ლოკალურ ფოლდერშია:
    //{ProjectFolderName}\{GitProjectFolderName}\public_html\index.html
    private static (string?, string?) FindPageFile(SupportToolsParameters supportToolsParameters, string projectName)
    {
        ProjectModel project = supportToolsParameters.GetProjectRequired(projectName);
        string? gitName = project.MaintenanceGitName;
        if (string.IsNullOrWhiteSpace(gitName))
        {
            return (null, $"Maintenance Git Name is not specified for project {projectName}");
        }

        if (!project.GitProjectNames.Contains(gitName, StringComparer.OrdinalIgnoreCase))
        {
            return (null, $"Maintenance git {gitName} is not one of the gits of project {projectName}");
        }

        string? gitFolderName = supportToolsParameters.Gits
            .FirstOrDefault(x => string.Equals(x.Key, gitName, StringComparison.OrdinalIgnoreCase)).Value
            ?.GitProjectFolderName;
        if (string.IsNullOrWhiteSpace(project.ProjectFolderName) || string.IsNullOrWhiteSpace(gitFolderName))
        {
            return (null, $"The folder of maintenance git {gitName} is not known");
        }

        string pageFileName = Path.Combine(project.ProjectFolderName, gitFolderName,
            HtmlUpdaterParameters.PublicHtmlFolderName, PageFileNameInPublicHtml);
        return File.Exists(pageFileName)
            ? (pageFileName, null)
            : (null, $"Maintenance page {pageFileName} is not found; sync the gits of the project or create the page");
    }
}
