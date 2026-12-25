//Created by ProjectMainClassCreator at 12/22/2020 19:46:17

using System;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliParameters;
using LibAppInstallWork.BuiltPackages;
using LibAppInstallWork.ToolActions;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;

namespace LibAppInstallWork.ToolCommands.ProgPublisher;

public sealed class ProgramPublisherToolCommand : ToolCommand
{
    private const string ActionName = "Publishing App";
    private const string ActionDescription = "Publishing App";
    private readonly Func<string, bool> _confirmRebuild;
    private readonly ILogger _logger;
    private readonly ProgramPublisherParameters _parameters;

    public ProgramPublisherToolCommand(ILogger logger, ProgramPublisherParameters parameters,
        IParametersManager parametersManager) : this(logger, parameters, parametersManager, RebuildQuestion.Ask)
    {
    }

    //აუცილებელი დაბილდვის კითხვა პარამეტრადაა გამოტანილი, რომ ტესტებმა კონსოლი არ წაიკითხონ
    // ReSharper disable once ConvertToPrimaryConstructor
    internal ProgramPublisherToolCommand(ILogger logger, ProgramPublisherParameters parameters,
        IParametersManager parametersManager, Func<string, bool> confirmRebuild) : base(logger, ActionName, parameters,
        parametersManager, ActionDescription)
    {
        _confirmRebuild = confirmRebuild;
        _logger = logger;
        _parameters = parameters;
    }

    protected override async ValueTask<bool> RunAction(CancellationToken cancellationToken = default)
    {
        //1. შევქმნათ საინსტალაციო პაკეტი და ავტვირთოთ ფაილსაცავში (თუ ბოლო პაკეტი ახალია, მხოლოდ თანხმობის შემთხვევაში)
        var createPackageAndUpload = new CreatePackageAndUpload(_logger, _parameters.ProjectName,
            _parameters.MainProjectFileName, _parameters.ServerInfo, _parameters.WorkFolder, _parameters.DateMask,
            _parameters.Runtime, _parameters.RedundantFileNames, _parameters.UploadTempExtension,
            _parameters.FileStorageForExchange, _parameters.SmartSchemaForLocal, _parameters.SmartSchemaForExchange,
            _parameters.BuiltPackageReuse, _confirmRebuild);
        return await createPackageAndUpload.Run(cancellationToken);
    }
}
