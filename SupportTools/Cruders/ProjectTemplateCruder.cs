using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters;
using AppCliTools.CliParameters.CliMenuCommands;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.SelectProjectAllowTools;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.ServerInfosList;
using SupportTools.Menu.ProjectTemplates;
using SupportToolsData;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.Cruders;

//პროექტების შაბლონები (ProjectModelTemplates): იგივე პარამეტრები და რედაქტორები, რაც პროექტს — ველები,
//Redundant File Names, git-ები, დასაშვები ინსტრუმენტები და სერვერები — და შაბლონიდან ახალი პროექტის შექმნა
public sealed class ProjectTemplateCruder : ParCruder<ProjectModel>
{
    private readonly IApplication _application;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger _logger;
    private readonly IServiceProvider _serviceProvider;

    // ReSharper disable once ConvertToPrimaryConstructor
    public ProjectTemplateCruder(IApplication application, IServiceProvider serviceProvider, ILogger logger,
        IHttpClientFactory httpClientFactory, IParametersManager parametersManager,
        Dictionary<string, ProjectModel> currentValuesDictionary) : base(parametersManager, currentValuesDictionary,
        "Project Template", "Project Templates")
    {
        _application = application;
        _serviceProvider = serviceProvider;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        ProjectCruder.AddFieldEditors(FieldEditors, application, logger, httpClientFactory, parametersManager);
    }

    public static ProjectTemplateCruder Create(IApplication application, IServiceProvider serviceProvider,
        ILogger logger, IHttpClientFactory httpClientFactory, IParametersManager parametersManager)
    {
        var parameters = (SupportToolsParameters)parametersManager.Parameters;
        return new ProjectTemplateCruder(application, serviceProvider, logger, httpClientFactory, parametersManager,
            parameters.ProjectModelTemplates);
    }

    protected override void CheckFieldsEnables(ItemData itemData, string? lastEditedFieldName = null)
    {
        ProjectCruder.EnableFields((ProjectModel)itemData, EnableFieldByName);
    }

    public override void FillDetailsSubMenu(CliMenuSet itemSubMenuSet, string itemName)
    {
        //შაბლონის მიხედვით ახალი პროექტის შექმნა (ჩანაწერის წაშლისა და რედაქტირების ბრძანებების შემდეგ)
        itemSubMenuSet.AddMenuItem(new CreateProjectFromTemplateCliMenuCommand(ParametersManager, itemName));

        base.FillDetailsSubMenu(itemSubMenuSet, itemName);

        var parameters = (SupportToolsParameters)ParametersManager.Parameters;
        ProjectModel? template = parameters.GetProjectRecord(itemName, EProjectRecordKind.Template);
        if (template is null)
        {
            return;
        }

        var redundantFileNameCruder =
            new RedundantFileNameCruder(ParametersManager, itemName, EProjectRecordKind.Template);
        itemSubMenuSet.AddMenuItem(new NewItemCliMenuCommand(redundantFileNameCruder, itemName,
            $"Create New {redundantFileNameCruder.CrudName}"));
        foreach (string mask in template.RedundantFileNames)
        {
            itemSubMenuSet.AddMenuItem(new ItemSubMenuCliMenuCommand(redundantFileNameCruder, mask, itemName, true));
        }

        itemSubMenuSet.AddMenuItem(
            new ProjectTemplateGitsCliMenuCommand(_logger, _httpClientFactory, ParametersManager, itemName));

        itemSubMenuSet.AddMenuItem(new SelectProjectAllowToolsCliMenuCommand(ParametersManager, itemName,
            EProjectRecordKind.Template));

        var serverInfoCruder = ServerInfoCruder.Create(_application, _serviceProvider, _logger, _httpClientFactory,
            ParametersManager, itemName, EProjectRecordKind.Template);
        itemSubMenuSet.AddMenuItem(new NewItemCliMenuCommand(serverInfoCruder, serverInfoCruder.CrudNamePlural,
            $"New {serverInfoCruder.CrudName}"));

        foreach (KeyValuePair<string, ServerInfoModel> kvp in template.ServerInfos.OrderBy(o => o.Value.GetItemKey()))
        {
            itemSubMenuSet.AddMenuItem(new ServerInfoSubMenuCliMenuCommand(_application, _logger, _httpClientFactory,
                kvp.Value.GetItemKey(), ParametersManager, itemName, EProjectRecordKind.Template, kvp.Key,
                _serviceProvider));
        }
    }
}
