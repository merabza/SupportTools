using AppCliTools.CliMenu;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportToolsData;

namespace SupportTools.Menu.ProjectTemplates;

//პროექტის შაბლონის ერთი git: მისი ამოშლა შაბლონიდან
public sealed class ProjectTemplateGitCliMenuCommand : CliMenuCommand
{
    private readonly string _gitProjectName;
    private readonly IParametersManager _parametersManager;
    private readonly string _templateName;

    // ReSharper disable once ConvertToPrimaryConstructor
    public ProjectTemplateGitCliMenuCommand(IParametersManager parametersManager, string templateName,
        string gitProjectName) : base(gitProjectName, EMenuAction.LoadSubMenu)
    {
        _parametersManager = parametersManager;
        _templateName = templateName;
        _gitProjectName = gitProjectName;
    }

    public override CliMenuSet GetSubMenu()
    {
        var gitProjectSubMenuSet = new CliMenuSet(_gitProjectName);

        gitProjectSubMenuSet.AddMenuItem(new DeleteGitProjectCliMenuCommand(_parametersManager, _templateName,
            _gitProjectName, EProjectRecordKind.Template));

        gitProjectSubMenuSet.AddEscapeCommand("Exit to Git menu");

        return gitProjectSubMenuSet;
    }
}
