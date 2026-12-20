using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using LibAppInstallWork.Models;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibFileParameters.Models;
using SystemTools.BackgroundTasks;
using SystemTools.SharedKernel;
using SystemTools.SystemToolsShared;
using ToolsManagement.Installer.ProjectManagers;
using WebAgentContracts.WebAgentProjectsApiContracts.V1.Responses;

// ReSharper disable ConvertToPrimaryConstructor

namespace LibAppInstallWork.ToolActions;

public sealed class InstallServiceAction : ToolAction
{
    private readonly Func<string, bool>? _confirmReinstall;
    private readonly bool _forceInstall;
    private readonly string _appName;
    private readonly string _appSettingsJsonFileName;
    private readonly string _environmentName;
    private readonly FileStorageData _fileStorageForDownload;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly InstallerBaseParameters _installerBaseParameters;
    private readonly ILogger _logger;
    private readonly string _parametersFileDateMask;
    private readonly string _parametersFileExtension;
    private readonly IReadOnlyCollection<int> _portsToOpen;
    private readonly string _programArchiveDateMask;
    private readonly string _programArchiveExtension;
    private readonly string? _projectDescription;
    private readonly string _projectName;
    private readonly string? _serviceDescriptionSignature;
    private readonly string _serviceUserName;
    private readonly string? _spaEnvMode;

    public InstallServiceAction(string appName, ILogger logger, IHttpClientFactory httpClientFactory,
        InstallerBaseParameters installerBaseParameters, string programArchiveDateMask, string programArchiveExtension,
        string parametersFileDateMask, string parametersFileExtension, FileStorageData fileStorageForDownload,
        string projectName, string environmentName, string serviceUserName, string appSettingsJsonFileName,
        string? serviceDescriptionSignature, string? projectDescription, IReadOnlyCollection<int> portsToOpen,
        string? spaEnvMode, bool forceInstall, Func<string, bool>? confirmReinstall, bool useConsole) : base(logger,
        "Install service", null, null, useConsole)
    {
        _spaEnvMode = spaEnvMode;
        _forceInstall = forceInstall;
        _confirmReinstall = confirmReinstall;
        _appName = appName;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _installerBaseParameters = installerBaseParameters;
        _programArchiveDateMask = programArchiveDateMask;
        _programArchiveExtension = programArchiveExtension;
        _parametersFileDateMask = parametersFileDateMask;
        _parametersFileExtension = parametersFileExtension;
        _fileStorageForDownload = fileStorageForDownload;
        _projectName = projectName;
        _environmentName = environmentName;
        _serviceUserName = serviceUserName;
        _appSettingsJsonFileName = appSettingsJsonFileName;
        _serviceDescriptionSignature = serviceDescriptionSignature;
        _projectDescription = projectDescription;
        _portsToOpen = portsToOpen;
    }

    public string? InstallingProgramVersion { get; private set; }

    protected override async ValueTask<bool> RunAction(CancellationToken cancellationToken = default)
    {
        //კლიენტის შექმნა
        IIProjectsManagerWithFileStorage? projectManager =
            ProjectsManagersFactory.CreateProjectsManagerWithFileStorage(_appName, _logger, _httpClientFactory,
                _fileStorageForDownload, _installerBaseParameters, UseConsole);

        if (projectManager is null)
        {
            _logger.LogError("agentClient does not created. project {_projectName}/{_environmentName} does not updated",
                _projectName, _environmentName);
            return false;
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Installing {_projectName}/{_environmentName} by web agent...", _projectName,
                _environmentName);
        }

        //Web-აგენტის საშუალებით ინსტალაციის პროცესის გაშვება.
        //აუცილებელი დაინსტალირების გარეშე უკვე დაინსტალირებული ბოლო ვერსიისთვის გადაინსტალირება ეკითხება
        Result<ProgramInstallResult> installServiceResult = _forceInstall
            ? await InstallService(projectManager, true, cancellationToken)
            : await ReinstallOffer.Install(force => InstallService(projectManager, force, cancellationToken),
                _confirmReinstall, _logger, _projectName, _environmentName);

        if (installServiceResult.IsFailure)
        {
            _logger.LogError("Error when Install service project {_projectName}/{_environmentName}", _projectName,
                _environmentName);
            installServiceResult.Error.PrintErrorsOnConsole();
            return false;
        }

        InstallingProgramVersion = installServiceResult.Value.Version;
        return true;
    }

    private ValueTask<Result<ProgramInstallResult>> InstallService(IIProjectsManagerWithFileStorage projectManager,
        bool forceInstall, CancellationToken cancellationToken)
    {
        return projectManager.InstallService(_projectName, _environmentName, _serviceUserName,
            Path.GetFileName(_appSettingsJsonFileName), _programArchiveDateMask, _programArchiveExtension,
            _parametersFileDateMask, _parametersFileExtension, _serviceDescriptionSignature, _projectDescription,
            _portsToOpen, _spaEnvMode, forceInstall, cancellationToken);
    }
}
