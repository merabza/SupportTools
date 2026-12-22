using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LibAppInstallWork.Models;
using ParametersManagement.LibFileParameters.Models;
using ParametersManagement.LibParameters;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace LibAppInstallWork.ToolCommands.HtmlUpdater;

public sealed class HtmlUpdaterParameters : IParameters
{
    public const string PublicHtmlFolderName = "public_html";

    // ReSharper disable once ConvertToPrimaryConstructor
    public HtmlUpdaterParameters(string projectName, string serverName, string environmentName, string publicHtmlFolder,
        string htmlDeployFolder, string workFolder, string archiveDateMask, string archiveExtension,
        string uploadTempExtension, FileStorageData fileStorageForExchange, SmartSchema smartSchemaForExchange,
        SmartSchema smartSchemaForLocal, InstallerBaseParameters installerBaseParameters)
    {
        ProjectName = projectName;
        ServerName = serverName;
        EnvironmentName = environmentName;
        PublicHtmlFolder = publicHtmlFolder;
        HtmlDeployFolder = htmlDeployFolder;
        WorkFolder = workFolder;
        ArchiveDateMask = archiveDateMask;
        ArchiveExtension = archiveExtension;
        UploadTempExtension = uploadTempExtension;
        FileStorageForExchange = fileStorageForExchange;
        SmartSchemaForExchange = smartSchemaForExchange;
        SmartSchemaForLocal = smartSchemaForLocal;
        InstallerBaseParameters = installerBaseParameters;
    }

    public string ProjectName { get; }
    public string ServerName { get; }
    public string EnvironmentName { get; }
    public string PublicHtmlFolder { get; }
    public string HtmlDeployFolder { get; }
    public string WorkFolder { get; }
    public string ArchiveDateMask { get; }
    public string ArchiveExtension { get; }
    public string UploadTempExtension { get; }
    public FileStorageData FileStorageForExchange { get; }
    public SmartSchema SmartSchemaForExchange { get; }
    public SmartSchema SmartSchemaForLocal { get; }
    public InstallerBaseParameters InstallerBaseParameters { get; }

    public bool CheckBeforeSave()
    {
        return true;
    }

    //createMissingPublicHtml: Download Html-ისთვის. Update Html-ს ცარიელი ფოლდერი სერვერის ფაილებს წაშლიდა
    public static async ValueTask<HtmlUpdaterParameters?> Create(SupportToolsParameters supportToolsParameters,
        string projectName, ServerInfoModel serverInfo, bool createMissingPublicHtml = false,
        CancellationToken cancellationToken = default)
    {
        ProjectModel project = supportToolsParameters.GetProjectRequired(projectName);

        if (string.IsNullOrWhiteSpace(serverInfo.ServerName) || string.IsNullOrWhiteSpace(serverInfo.EnvironmentName))
        {
            StShared.WriteErrorLine("Server name or environment name is not specified", true);
            return null;
        }

        if (string.IsNullOrWhiteSpace(serverInfo.HtmlDeployFolder))
        {
            StShared.WriteErrorLine($"Html Deploy Folder is not specified for server {serverInfo.GetItemKey()}", true);
            return null;
        }

        (string? publicHtmlFolder, string? error) =
            FindPublicHtmlFolder(supportToolsParameters, projectName, createMissingPublicHtml);
        if (publicHtmlFolder is null)
        {
            StShared.WriteErrorLine(error ?? "public_html folder is not found", true);
            return null;
        }

        if (string.IsNullOrWhiteSpace(supportToolsParameters.PublisherWorkFolder))
        {
            StShared.WriteErrorLine("PublisherWorkFolder is not specified", true);
            return null;
        }

        string? archiveDateMask = project.ProgramArchiveDateMask ?? supportToolsParameters.ProgramArchiveDateMask;
        if (string.IsNullOrWhiteSpace(archiveDateMask))
        {
            StShared.WriteErrorLine("programArchiveDateMask does not specified", true);
            return null;
        }

        string? archiveExtension = project.ProgramArchiveExtension ?? supportToolsParameters.ProgramArchiveExtension;
        if (string.IsNullOrWhiteSpace(archiveExtension))
        {
            StShared.WriteErrorLine("programArchiveExtension does not specified", true);
            return null;
        }

        if (string.IsNullOrWhiteSpace(supportToolsParameters.FileStorageNameForExchange) ||
            string.IsNullOrWhiteSpace(supportToolsParameters.SmartSchemaNameForExchange) ||
            string.IsNullOrWhiteSpace(supportToolsParameters.SmartSchemaNameForLocal))
        {
            StShared.WriteErrorLine(
                "FileStorageNameForExchange, SmartSchemaNameForExchange and SmartSchemaNameForLocal must be specified",
                true);
            return null;
        }

        var installerBaseParameters =
            await InstallerBaseParameters.Create(supportToolsParameters, projectName, serverInfo, cancellationToken);
        if (installerBaseParameters is null)
        {
            return null;
        }

        return new HtmlUpdaterParameters(projectName, serverInfo.ServerName, serverInfo.EnvironmentName,
            publicHtmlFolder, serverInfo.HtmlDeployFolder.Trim(), supportToolsParameters.PublisherWorkFolder,
            archiveDateMask, archiveExtension, supportToolsParameters.GetUploadTempExtensionOrDefault(),
            supportToolsParameters.GetFileStorageRequired(supportToolsParameters.FileStorageNameForExchange),
            supportToolsParameters.GetSmartSchemaRequired(supportToolsParameters.SmartSchemaNameForExchange),
            supportToolsParameters.GetSmartSchemaRequired(supportToolsParameters.SmartSchemaNameForLocal),
            installerBaseParameters);
    }

    //public_html პროექტის git-ის ლოკალურ ფოლდერშია: {ProjectFolderName}\{GitProjectFolderName}\public_html.
    //ზუსტად ერთ git-ს უნდა ჰქონდეს. createIfMissing-ით, როცა პროექტს ერთი git აქვს და მისი ფოლდერი არსებობს,
    //მაგრამ public_html არა, public_html იქმნება
    internal static (string?, string?) FindPublicHtmlFolder(SupportToolsParameters supportToolsParameters,
        string projectName, bool createIfMissing = false)
    {
        ProjectModel project = supportToolsParameters.GetProjectRequired(projectName);
        if (string.IsNullOrWhiteSpace(project.ProjectFolderName))
        {
            return (null, $"ProjectFolderName is not specified for project {projectName}");
        }

        //დროებითი გვერდის git-საც public_html აქვს, მაგრამ ის საიტის შიგთავსი არ არის
        List<string> siteGitNames =
        [
            .. project.GitProjectNames.Where(x =>
                !string.Equals(x, project.MaintenanceGitName, StringComparison.OrdinalIgnoreCase))
        ];
        List<string> candidates = [];
        foreach (string gitName in siteGitNames)
        {
            string? gitFolderName = supportToolsParameters.Gits.GetValueOrDefault(gitName)?.GitProjectFolderName;
            if (string.IsNullOrWhiteSpace(gitFolderName))
            {
                continue;
            }

            string folder = Path.Combine(project.ProjectFolderName, gitFolderName, PublicHtmlFolderName);
            if (Directory.Exists(folder))
            {
                candidates.Add(folder);
            }
        }

        candidates = [.. candidates.Distinct(StringComparer.OrdinalIgnoreCase)];
        if (candidates.Count == 0 && createIfMissing && siteGitNames.Count == 1)
        {
            string? gitFolderName = supportToolsParameters.Gits.GetValueOrDefault(siteGitNames[0])
                ?.GitProjectFolderName;
            if (!string.IsNullOrWhiteSpace(gitFolderName))
            {
                string gitFolder = Path.Combine(project.ProjectFolderName, gitFolderName);
                if (Directory.Exists(gitFolder))
                {
                    string folder = Path.Combine(gitFolder, PublicHtmlFolderName);
                    Directory.CreateDirectory(folder);
                    StShared.ConsoleWriteInformationLine(null, true, "Created folder {0}", folder);
                    return (folder, null);
                }
            }
        }

        return candidates.Count switch
        {
            1 => (candidates[0], null),
            0 => (null, $"None of the gits of project {projectName} has a {PublicHtmlFolderName} folder"),
            _ => (null,
                $"More than one git of project {projectName} has a {PublicHtmlFolderName} folder: {string.Join(", ", candidates)}")
        };
    }
}
