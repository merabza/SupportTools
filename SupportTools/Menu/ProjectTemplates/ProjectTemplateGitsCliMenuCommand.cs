using System;
using System.Linq;
using System.Net.Http;
using AppCliTools.CliMenu;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportToolsData;
using SupportToolsData.Models;

namespace SupportTools.Menu.ProjectTemplates;

//პროექტის შაბლონის git-ების სია: git-ის დამატება და ამოშლა. სინქრონიზაციისა და ფაილების ბრძანებები, რაც პროექტის
//Git მენიუშია, შაბლონს არ აქვს, რადგან შაბლონს ფოლდერი არ აქვს
public sealed class ProjectTemplateGitsCliMenuCommand : CliMenuCommand
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger _logger;
    private readonly IParametersManager _parametersManager;
    private readonly string _templateName;

    // ReSharper disable once ConvertToPrimaryConstructor
    public ProjectTemplateGitsCliMenuCommand(ILogger logger, IHttpClientFactory httpClientFactory,
        IParametersManager parametersManager, string templateName) : base("Git", EMenuAction.LoadSubMenu)
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _parametersManager = parametersManager;
        _templateName = templateName;
    }

    public override CliMenuSet GetSubMenu()
    {
        var gitSubMenuSet = new CliMenuSet("Git Projects");

        gitSubMenuSet.AddMenuItem(new NewGitCliMenuCommand(_logger, _httpClientFactory, _parametersManager,
            _templateName, EProjectRecordKind.Template));

        var parameters = (SupportToolsParameters)_parametersManager.Parameters;
        ProjectModel? template = parameters.GetProjectRecord(_templateName, EProjectRecordKind.Template);

        foreach (string gitProjectName in (template?.GitProjectNames ?? []).OrderBy(o => o, StringComparer.Ordinal))
        {
            gitSubMenuSet.AddMenuItem(new ProjectTemplateGitCliMenuCommand(_parametersManager, _templateName,
                gitProjectName));
        }

        gitSubMenuSet.AddEscapeCommand();

        return gitSubMenuSet;
    }
}
