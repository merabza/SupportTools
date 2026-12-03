using AppCliTools.CliMenu;
using LibGitWork.CliMenuCommands;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;

namespace SupportTools.CliMenuCommands;

public sealed class GitProjectSubMenuCliMenuCommand : CliMenuCommand
{
    private readonly string _gitProjectName;
    private readonly ILogger _logger;
    private readonly IParametersManager _parametersManager;
    private readonly string _projectName;

    // ReSharper disable once ConvertToPrimaryConstructor
    public GitProjectSubMenuCliMenuCommand(ILogger logger, IParametersManager parametersManager, string projectName,
        string gitProjectName) : base(gitProjectName, EMenuAction.LoadSubMenu)
    {
        _logger = logger;
        _parametersManager = parametersManager;
        _projectName = projectName;
        _gitProjectName = gitProjectName;
    }

    public override CliMenuSet GetSubMenu()
    {
        //git-ის პროექტის მენიუს შექმნა
        var gitProjectSubMenuSet = new CliMenuSet(_gitProjectName);

        //გიტის პროექტის წაშლა ამ პროექტიდან
        var deleteGitProjectCommand =
            new DeleteGitProjectCliMenuCommand(_parametersManager, _projectName, _gitProjectName);
        gitProjectSubMenuSet.AddMenuItem(deleteGitProjectCommand);

        gitProjectSubMenuSet.AddMenuItem(new GitSyncCliMenuCommand(_logger, _parametersManager, _projectName,
            _gitProjectName));

        //გიტის ფოლდერში .gitignore ფაილის შექმნა GitIgnorePatternName შაბლონიდან
        gitProjectSubMenuSet.AddMenuItem(new CreateGitIgnoreCliMenuCommand(_logger, _parametersManager, _projectName,
            _gitProjectName));

        //მიმდინარე გიტის .gitignore ფაილის ახალ შაბლონად შენახვა
        gitProjectSubMenuSet.AddMenuItem(new SaveGitIgnoreAsNewTemplateCliMenuCommand(_logger, _parametersManager,
            _projectName, _gitProjectName));

        //პროექტის მენიუში დაბრუნება
        gitProjectSubMenuSet.AddEscapeCommand("Exit to Git menu");

        return gitProjectSubMenuSet;
    }
}
