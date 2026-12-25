//Created by ProjectMainClassCreator at 12/22/2020 19:46:17

using System;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliParameters;
using LibAppInstallWork.BuiltPackages;
using LibAppInstallWork.ToolActions;
using LibAppInstallWork.ToolCommands.AppSettingsEncoder;
using LibAppInstallWork.ToolCommands.AppSettingsPreparer;
using LibAppInstallWork.ToolCommands.ProgPublisher;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;

// ReSharper disable ConvertToPrimaryConstructor

namespace LibAppInstallWork.ToolCommands;

public sealed class ServicePublisherToolCommand : ToolCommand
{
    private const string ActionName = "Publishing Service";
    private const string ActionDescription = "Publishing Service";
    private readonly AppSettingsEncoderParameters? _appSettingsEncoderParameters;
    private readonly AppSettingsPreparerParameters _appSettingsPreparerParameters;
    private readonly Func<string, bool> _confirmRebuild;
    private readonly ILogger _logger;

    public ServicePublisherToolCommand(ILogger logger, ProgramPublisherParameters parameters,
        AppSettingsPreparerParameters appSettingsPreparerParameters,
        AppSettingsEncoderParameters? appSettingsEncoderParametersForPublish, IParametersManager parametersManager) :
        this(logger, parameters, appSettingsPreparerParameters, appSettingsEncoderParametersForPublish,
            parametersManager, RebuildQuestion.Ask)
    {
    }

    //აუცილებელი დაბილდვის კითხვა პარამეტრადაა გამოტანილი, რომ ტესტებმა კონსოლი არ წაიკითხონ
    internal ServicePublisherToolCommand(ILogger logger, ProgramPublisherParameters parameters,
        AppSettingsPreparerParameters appSettingsPreparerParameters,
        AppSettingsEncoderParameters? appSettingsEncoderParametersForPublish, IParametersManager parametersManager,
        Func<string, bool> confirmRebuild) : base(logger, ActionName, parameters, parametersManager, ActionDescription)
    {
        _confirmRebuild = confirmRebuild;
        _logger = logger;
        _appSettingsPreparerParameters = appSettingsPreparerParameters;
        _appSettingsEncoderParameters = appSettingsEncoderParametersForPublish;
    }

    private ProgramPublisherParameters ProgramPublisherParameters => (ProgramPublisherParameters)Par;

    protected override async ValueTask<bool> RunAction(CancellationToken cancellationToken = default)
    {
        //1. შევქმნათ საინსტალაციო პაკეტი და ავტვირთოთ ფაილსაცავში (თუ ბოლო პაკეტი ახალია, მხოლოდ თანხმობის შემთხვევაში)
        var createPackageAndUpload = new CreatePackageAndUpload(_logger, ProgramPublisherParameters.ProjectName,
            ProgramPublisherParameters.MainProjectFileName, ProgramPublisherParameters.ServerInfo,
            ProgramPublisherParameters.WorkFolder, ProgramPublisherParameters.DateMask,
            ProgramPublisherParameters.Runtime, ProgramPublisherParameters.RedundantFileNames,
            ProgramPublisherParameters.UploadTempExtension, ProgramPublisherParameters.FileStorageForExchange,
            ProgramPublisherParameters.SmartSchemaForLocal, ProgramPublisherParameters.SmartSchemaForExchange,
            ProgramPublisherParameters.BuiltPackageReuse, _confirmRebuild);
        if (!await createPackageAndUpload.Run(cancellationToken))
        {
            return false;
        }

        if (_appSettingsEncoderParameters is not null)
        {
            //2. დავშიფროთ პარამეტრების ფაილი და ავტვირთოთ ფაილსაცავში
            //AppSettingsEncoderParameters appSettingsEncoderParameters =
            //    ProgramPublisherParameters.AppSettingsEncoderParameters;
            var encodeParametersAndUploadAction = new EncodeParametersAndUploadAction(_logger,
                _appSettingsEncoderParameters.AppSetEnKeysJsonFileName,
                _appSettingsPreparerParameters.AppSettingsJsonSourceFileName,
                _appSettingsEncoderParameters.AppSettingsEncodedJsonFileName, _appSettingsEncoderParameters.KeyPart1,
                _appSettingsEncoderParameters.KeyPart2, ProgramPublisherParameters.ProjectName,
                ProgramPublisherParameters.ServerInfo, ProgramPublisherParameters.DateMask,
                _appSettingsPreparerParameters.ParametersFileExtension,
                ProgramPublisherParameters.FileStorageForExchange, ProgramPublisherParameters.SmartSchemaForExchange);
            return await encodeParametersAndUploadAction.Run(cancellationToken);
        }

        var prepareParametersAndUploadAction = new PrepareParametersAndUploadAction(_logger,
            _appSettingsPreparerParameters.AppSettingsJsonSourceFileName, _appSettingsPreparerParameters.ProjectName,
            _appSettingsPreparerParameters.ServerInfo, _appSettingsPreparerParameters.DateMask,
            _appSettingsPreparerParameters.ParametersFileExtension,
            _appSettingsPreparerParameters.FileStorageForExchange, _appSettingsPreparerParameters.ExchangeSmartSchema);
        return await prepareParametersAndUploadAction.Run(cancellationToken);
    }
}
