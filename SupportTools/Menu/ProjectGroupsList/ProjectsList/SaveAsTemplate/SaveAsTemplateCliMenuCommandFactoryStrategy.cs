using AppCliTools.CliMenu;
using ParametersManagement.LibParameters;

namespace SupportTools.Menu.ProjectGroupsList.ProjectsList.SaveAsTemplate;

// ReSharper disable once ClassNeverInstantiated.Global
public sealed class SaveAsTemplateCliMenuCommandFactoryStrategy : IMenuCommandFactoryStrategy
{
    private readonly SupportToolsMenuParameters _menuParameters;
    private readonly IParametersManager _parametersManager;

    // ReSharper disable once ConvertToPrimaryConstructor
    public SaveAsTemplateCliMenuCommandFactoryStrategy(SupportToolsMenuParameters menuParameters,
        IParametersManager parametersManager)
    {
        _menuParameters = menuParameters;
        _parametersManager = parametersManager;
    }

    public CliMenuCommand CreateMenuCommand()
    {
        return new SaveAsTemplateCliMenuCommand(_parametersManager, _menuParameters.ProjectName);
    }
}
