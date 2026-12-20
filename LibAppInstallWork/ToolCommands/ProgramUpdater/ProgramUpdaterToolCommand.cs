using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliParameters;
using AppCliTools.LibDataInput;
using LibAppInstallWork.ToolActions;
using LibAppInstallWork.ToolCommands.ProgPublisher;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;

// ReSharper disable ConvertToPrimaryConstructor

namespace LibAppInstallWork.ToolCommands.ProgramUpdater;

public sealed class ProgramUpdaterToolCommand : ToolCommand
{
    private const string ActionName = "Update App";
    private const string ActionDescription = "Update App";
    private readonly string _appName;
    private readonly Func<string, bool>? _confirmReinstall;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger _logger;

    public ProgramUpdaterToolCommand(string appName, ILogger logger, IHttpClientFactory httpClientFactory,
        ProgramUpdaterParameters programUpdaterParameters, IParametersManager parametersManager,
        bool useConsole) : this(appName, logger, httpClientFactory, programUpdaterParameters, parametersManager,
        useConsole, useConsole ? question => Inputer.InputBool(question, false, false) : null)
    {
    }

    //გადაინსტალირების კითხვა პარამეტრადაა გამოტანილი, რომ ტესტებმა კონსოლი არ წაიკითხონ; null - კითხვა არ ისმება
    internal ProgramUpdaterToolCommand(string appName, ILogger logger, IHttpClientFactory httpClientFactory,
        ProgramUpdaterParameters programUpdaterParameters, IParametersManager parametersManager, bool useConsole,
        Func<string, bool>? confirmReinstall) : base(logger, ActionName, programUpdaterParameters, parametersManager,
        ActionDescription, useConsole)
    {
        _confirmReinstall = confirmReinstall;
        _appName = appName;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
    }

    private ProgramUpdaterParameters ProgramUpdaterParameters => (ProgramUpdaterParameters)Par;

    protected override async ValueTask<bool> RunAction(CancellationToken cancellationToken = default)
    {
        string projectName = ProgramUpdaterParameters.ProgramPublisherParameters.ProjectName;
        string? environmentName = ProgramUpdaterParameters.ProgramPublisherParameters.ServerInfo.EnvironmentName;

        if (string.IsNullOrEmpty(environmentName))
        {
            _logger.LogError("Environment {EnvironmentName} is empty", environmentName);
            return false;
        }

        //1. შევქმნათ საინსტალაციო პაკეტი და ავტვირთოთ ფაილსაცავში
        ProgramPublisherParameters programPublisherParameters = ProgramUpdaterParameters.ProgramPublisherParameters;

        var createPackageAndUpload = new CreatePackageAndUpload(_logger, programPublisherParameters.ProjectName,
            programPublisherParameters.MainProjectFileName, programPublisherParameters.ServerInfo,
            programPublisherParameters.WorkFolder, programPublisherParameters.DateMask,
            programPublisherParameters.Runtime, programPublisherParameters.RedundantFileNames,
            programPublisherParameters.UploadTempExtension, programPublisherParameters.FileStorageForExchange,
            programPublisherParameters.SmartSchemaForLocal, programPublisherParameters.SmartSchemaForExchange,
            programPublisherParameters.BuiltPackageReuse);

        if (!await createPackageAndUpload.Run(cancellationToken))
        {
            return false;
        }

        //3. გავუშვათ ინსტალაციის პროცესი, ამ პროცესის დასრულების შემდეგ უნდა მივიღოთ დაინსტალირებისას დადგენილი პროგრამის ვერსია.
        var installProgramAction = new InstallProgramAction(_appName, _logger, _httpClientFactory,
            ProgramUpdaterParameters.InstallerBaseParameters, ProgramUpdaterParameters.ProgramArchiveDateMask,
            ProgramUpdaterParameters.ProgramArchiveExtension, ProgramUpdaterParameters.ParametersFileDateMask,
            ProgramUpdaterParameters.ParametersFileExtension, ProgramUpdaterParameters.FileStorageForDownload,
            projectName, environmentName, programPublisherParameters.ServerInfo.SpaEnvMode, false, _confirmReinstall,
            UseConsole);

        if (await installProgramAction.Run(cancellationToken))
        {
            return true;
        }

        _logger.LogError("project {ProjectName} not updated", projectName);
        return false;
    }
}
