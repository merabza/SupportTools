using System;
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

public sealed class InstallProgramAction : ToolAction
{
    private readonly Func<string, bool>? _confirmReinstall;
    private readonly bool _forceInstall;
    private readonly string _appName;
    private readonly string _environmentName;
    private readonly FileStorageData _fileStorageForDownload;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly InstallerBaseParameters _installerBaseParameters;
    private readonly ILogger _logger;
    private readonly string _parametersFileDateMask;
    private readonly string _parametersFileExtension;
    private readonly string _programArchiveDateMask;
    private readonly string _programArchiveExtension;
    private readonly string _projectName;
    private readonly string? _spaEnvMode;

    //private string? _installingProgramVersion;

    public InstallProgramAction(string appName, ILogger logger, IHttpClientFactory httpClientFactory,
        InstallerBaseParameters installerBaseParameters, string programArchiveDateMask, string programArchiveExtension,
        string parametersFileDateMask, string parametersFileExtension, FileStorageData fileStorageForDownload,
        string projectName, string environmentName, string? spaEnvMode, bool forceInstall,
        Func<string, bool>? confirmReinstall, bool useConsole) : base(logger, "Install service", null, null,
        useConsole)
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
    }

    protected override async ValueTask<bool> RunAction(CancellationToken cancellationToken = default)
    {
        //კლიენტის შექმნა
        IIProjectsManagerWithFileStorage? projectManager =
            ProjectsManagersFactory.CreateProjectsManagerWithFileStorage(_appName, _logger, _httpClientFactory,
                _fileStorageForDownload, _installerBaseParameters, UseConsole);

        if (projectManager is null)
        {
            _logger.LogError("agentClient does not created. project {ProjectName}/{EnvironmentName} does not updated",
                _projectName, _environmentName);
            return false;
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Installing {ProjectName}/{EnvironmentName} by web agent...", _projectName,
                _environmentName);
        }

        //Web-აგენტის საშუალებით ინსტალაციის პროცესის გაშვება.
        //აუცილებელი დაინსტალირების გარეშე უკვე დაინსტალირებული ბოლო ვერსიისთვის გადაინსტალირება ეკითხება
        Result<ProgramInstallResult> installProgramResult = _forceInstall
            ? await InstallProgram(projectManager, true, cancellationToken)
            : await ReinstallOffer.Install(force => InstallProgram(projectManager, force, cancellationToken),
                _confirmReinstall, _logger, _projectName, _environmentName);

        if (installProgramResult.IsFailure)
        {
            _logger.LogError("Error when Install program project {ProjectName}/{EnvironmentName}", _projectName,
                _environmentName);
            installProgramResult.Error.PrintErrorsOnConsole();
            return false;
        }

        return true;
    }

    private ValueTask<Result<ProgramInstallResult>> InstallProgram(IIProjectsManagerWithFileStorage projectManager,
        bool forceInstall, CancellationToken cancellationToken)
    {
        return projectManager.InstallProgram(_projectName, _environmentName, _programArchiveDateMask,
            _programArchiveExtension, _parametersFileDateMask, _parametersFileExtension, _spaEnvMode, forceInstall,
            cancellationToken);
    }
}
