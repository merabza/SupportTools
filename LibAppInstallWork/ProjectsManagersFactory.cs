using System.Net.Http;
using AppCliTools.LibDataInput;
using LibAppInstallWork.Models;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibFileParameters.Models;
using ToolsManagement.ApiClientsManagement;
using ToolsManagement.Installer.ProjectManagers;
using WebAgentContracts.WebAgentProjectsApiContracts;

namespace LibAppInstallWork;

public static class ProjectsManagersFactory
{
    public static IIProjectsManagerWithFileStorage? CreateProjectsManagerWithFileStorage(string appName, ILogger logger,
        IHttpClientFactory httpClientFactory, FileStorageData fileStorageForUpload,
        InstallerBaseParameters installerBaseParameters, bool useConsole)
    {
        if (installerBaseParameters.WebAgentForInstall is not null &&
            installerBaseParameters.LocalInstallerSettings is not null)
        {
            logger.LogError("Both ApiClient Settings and Installer Settings are specified. must be only one");
            return null;
        }

        if (installerBaseParameters.WebAgentForInstall is not null)
        {
            var projectsApiClient = new ProjectsApiClient(logger, httpClientFactory,
                installerBaseParameters.WebAgentForInstall.Server, installerBaseParameters.WebAgentForInstall.ApiKey,
                useConsole);
            return new ProjectsManagerRemoteWithFileStorage(projectsApiClient);
        }

        if (installerBaseParameters.LocalInstallerSettings is not null)
        {
            //გამორთული სერვისის განახლებამდე ინსტალერი აქედან ეკითხება მომხმარებელს; კონსოლის გარეშე ეს შეცდომაა
            return new ProjectsManagerLocalWithFileStorage(appName, logger, false, fileStorageForUpload,
                installerBaseParameters.LocalInstallerSettings, null, null,
                useConsole ? question => Inputer.InputBool(question, false, false) : null);
        }

        logger.LogError("Both ApiClient Settings and Installer Settings are not specified");
        return null;
    }

    public static IProjectsManager? CreateProjectsManager(ILogger logger, IHttpClientFactory httpClientFactory,
        ApiClientSettingsDomain? programUpdaterWebAgent, string? installFolder, bool useConsole)
    {
        if (programUpdaterWebAgent is not null && installFolder is not null)
        {
            logger.LogError("Both ApiClient Settings and Installer Settings are specified. must be only one");
            return null;
        }

        if (programUpdaterWebAgent is not null)
        {
            var projectsApiClient = new ProjectsApiClient(logger, httpClientFactory, programUpdaterWebAgent.Server,
                programUpdaterWebAgent.ApiKey, useConsole);
            return new ProjectsManagerRemote(projectsApiClient);
        }

        if (!string.IsNullOrWhiteSpace(installFolder))
        {
            return new ProjectsManagerLocal(logger, false, installFolder, null, null);
        }

        logger.LogError("Both ApiClient Settings and install Folder are not specified");
        return null;
    }
}
