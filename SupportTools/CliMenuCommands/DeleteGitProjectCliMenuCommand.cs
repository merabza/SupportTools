using System;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.LibDataInput;
using ParametersManagement.LibParameters;
using SupportToolsData;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.CliMenuCommands;

public sealed class DeleteGitProjectCliMenuCommand : CliMenuCommand
{
    private readonly string _gitProjectName;
    private readonly Func<string, bool> _inputConfirmation;
    private readonly IParametersManager _parametersManager;
    private readonly string _projectName;
    private readonly EProjectRecordKind _recordKind;

    public DeleteGitProjectCliMenuCommand(IParametersManager parametersManager, string projectName,
        string gitProjectName) : this(parametersManager, projectName, gitProjectName, EProjectRecordKind.Project)
    {
    }

    //recordKind: git იშლება პროექტიდან ან პროექტის შაბლონიდან
    public DeleteGitProjectCliMenuCommand(IParametersManager parametersManager, string projectName,
        string gitProjectName, EProjectRecordKind recordKind) : this(parametersManager, projectName, gitProjectName,
        recordKind, question => Inputer.InputBool(question, false, false))
    {
    }

    //დადასტურების შეკითხვა პარამეტრადაა გამოტანილი, რომ ტესტებმა პასუხი თვითონ მიაწოდონ
    // ReSharper disable once ConvertToPrimaryConstructor
    internal DeleteGitProjectCliMenuCommand(IParametersManager parametersManager, string projectName,
        string gitProjectName, EProjectRecordKind recordKind, Func<string, bool> inputConfirmation) : base(
        "Delete Git Project", EMenuAction.LevelUp, EMenuAction.Reload, gitProjectName)
    {
        _inputConfirmation = inputConfirmation;
        _parametersManager = parametersManager;
        _projectName = projectName;
        _gitProjectName = gitProjectName;
        _recordKind = recordKind;
    }

    protected override async ValueTask<bool> RunBody(CancellationToken cancellationToken = default)
    {
        var parameters = (SupportToolsParameters)_parametersManager.Parameters;

        ProjectModel? project = parameters.GetProjectRecord(_projectName, _recordKind);

        if (project is null || !project.GitProjectNames.Contains(_gitProjectName))
        {
            StShared.WriteErrorLine(
                $"Git Project with name {_gitProjectName} does not exists in project {_projectName}", true);
            return false;
        }

        if (!_inputConfirmation(
                $"This will Delete Git Project with Name {_gitProjectName}, from this project. are you sure?"))
        {
            return false;
        }

        project.RemoveGit(_gitProjectName);

        await _parametersManager.Save(parameters,
            $"Git Project with Name {_gitProjectName} in project {_projectName} is deleted.", null, cancellationToken);

        MenuAction = EMenuAction.LevelUp;
        return true;
    }
}
