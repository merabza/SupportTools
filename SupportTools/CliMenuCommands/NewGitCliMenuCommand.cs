using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SupportTools.Cruders;
using SupportToolsData;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.CliMenuCommands;

public sealed class NewGitCliMenuCommand : CliMenuCommand
{
    private readonly Func<CancellationToken, ValueTask<string?>> _inputGitName;
    private readonly ILogger _logger;
    private readonly IParametersManager _parametersManager;
    private readonly string _projectName;
    private readonly EProjectRecordKind _recordKind;

    //ახალი პროექტის შექმნის ამოცანა

    //recordKind: git ემატება პროექტს ან პროექტის შაბლონს
    public NewGitCliMenuCommand(ILogger logger, IHttpClientFactory httpClientFactory,
        IParametersManager parametersManager, string projectName,
        EProjectRecordKind recordKind = EProjectRecordKind.Project) : this(logger, parametersManager, projectName,
        recordKind,
        cancellationToken => GitCruder.Create(logger, httpClientFactory, parametersManager)
            .GetNameWithPossibleNewName("Git Name", null, null, false, cancellationToken))
    {
    }

    //git-ის სახელის შეყვანა პარამეტრადაა გამოტანილი, რომ ტესტებმა პასუხი თვითონ მიაწოდონ
    // ReSharper disable once ConvertToPrimaryConstructor
    internal NewGitCliMenuCommand(ILogger logger, IParametersManager parametersManager, string projectName,
        EProjectRecordKind recordKind, Func<CancellationToken, ValueTask<string?>> inputGitName) : base(
        "Add Git Project", EMenuAction.Reload)
    {
        _logger = logger;
        _inputGitName = inputGitName;
        _parametersManager = parametersManager;
        _projectName = projectName;
        _recordKind = recordKind;
    }

    protected override async ValueTask<bool> RunBody(CancellationToken cancellationToken = default)
    {
        Console.WriteLine("Add new Git started");

        string? newGitName = await _inputGitName(cancellationToken);

        if (string.IsNullOrWhiteSpace(newGitName))
        {
            StShared.WriteErrorLine("Name is empty", true);
            return false;
        }

        //მიმდინარე პარამეტრები
        var parameters = (SupportToolsParameters)_parametersManager.Parameters;
        ProjectModel? project = parameters.GetProjectRecord(_projectName, _recordKind);

        if (project is null)
        {
            StShared.WriteErrorLine($"project with name {_projectName} does not exists", true);
            return false;
        }

        List<string> gitProjectNames = project.GitProjectNames;

        //გადავამოწმოთ ხომ არ არსებობს იგივე სახელით სხვა პროექტი.
        if (gitProjectNames.Contains(newGitName))
        {
            StShared.WriteErrorLine(
                $"Git Project with Name {newGitName} in project {_projectName} is already exists. cannot create new record. ",
                true, _logger);
            return false;
        }

        gitProjectNames.Add(newGitName);

        //ცვლილებების შენახვა
        await _parametersManager.Save(parameters, "Add Git Project Finished", null, cancellationToken);

        return true;
    }
}
