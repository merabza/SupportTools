using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters;
using AppCliTools.CliParameters.FieldEditors;
using AppCliTools.CliParametersApiClientsEdit.FieldEditors;
using AppCliTools.CliParametersDataEdit.FieldEditors;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportTools.FieldEditors;
using SupportToolsData;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.Cruders;

public sealed class ServerInfoCruder : ParCruder<ServerInfoModel>
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger _logger;
    private readonly string _projectName;
    private readonly EProjectRecordKind _recordKind;
    private readonly IServiceProvider _serviceProvider;

    private ServerInfoCruder(IApplication application, ILogger logger, IHttpClientFactory httpClientFactory,
        IParametersManager parametersManager, Dictionary<string, ServerInfoModel> currentValuesDictionary,
        string projectName, EProjectRecordKind recordKind, IServiceProvider serviceProvider) : base(parametersManager,
        currentValuesDictionary, "Server", "Servers", true)
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _projectName = projectName;
        _recordKind = recordKind;
        _serviceProvider = serviceProvider;

        var parameters = (SupportToolsParameters)ParametersManager.Parameters;
        ProjectModel project = parameters.GetProjectRecord(_projectName, _recordKind) ??
                               throw new ArgumentNullException(nameof(projectName));

        FieldEditors.Add(new ServerDataNameFieldEditor(logger, httpClientFactory, nameof(ServerInfoModel.ServerName),
            ParametersManager));
        FieldEditors.Add(new EnvironmentNameFieldEditor(nameof(ServerInfoModel.EnvironmentName), ParametersManager));
        if (project.ProjectType == EProjectType.IsService)
        {
            //სიაში (None)-იც არის, რომელიც მნიშვნელობას ასუფთავებს
            FieldEditors.Add(new ApiClientNameFieldEditor(nameof(ServerInfoModel.WebAgentNameForCheck), logger,
                httpClientFactory, ParametersManager, true));
            //ახალი პორტის შეყვანისას App Settings Json Source File-ის Kestrel-ის პორტის შეცვლასაც გვთავაზობს
            FieldEditors.Add(new ServerSidePortFieldEditor(nameof(ServerInfoModel.ServerSidePort)));
            FieldEditors.Add(new TextFieldEditor(nameof(ServerInfoModel.ApiVersionId)));
            FieldEditors.Add(new TextFieldEditor(nameof(ServerInfoModel.ServiceUserName)));
        }

        //IsDbTools ტიპის პროექტის სერვერზე მხოლოდ ბაზის პარამეტრები ჩანს
        if (!project.IsDbTools())
        {
            FieldEditors.Add(new FilePathFieldEditor(nameof(ServerInfoModel.AppSettingsJsonSourceFileName)));
            FieldEditors.Add(new FilePathFieldEditor(nameof(ServerInfoModel.AppSettingsEncodedJsonFileName)));
            //ფრონტის .env ფაილის არჩევა publish-ის დროს (Vite-ის mode); ცარიელი — csproj-ის ნაგულისხმევი
            FieldEditors.Add(new TextFieldEditor(nameof(ServerInfoModel.SpaEnvMode)));
        }

        if (project.ProjectType == EProjectType.IsHtml)
        {
            //სერვერზე ფოლდერი, რომელშიც Update Html ფაილებს გაშლის
            FieldEditors.Add(new TextFieldEditor(nameof(ServerInfoModel.HtmlDeployFolder)));
        }

        if (project.ProjectType == EProjectType.IsService)
        {
            //პორტი App Settings Json Source File-იდან ჩანს, ამიტომ მის შემდეგაა
            FieldEditors.Add(new OpenPortFieldEditor(nameof(ServerInfoModel.OpenPort)));
        }

        if (project.CanHaveSite())
        {
            //საიტის დომენი, რომელსაც Turn On / Turn Off Maintenance Page გადართავს
            FieldEditors.Add(new TextFieldEditor(nameof(ServerInfoModel.SiteDomain)));
        }

        //FieldEditors.Add(new DatabasesExchangeParametersFieldEditor(_logger, httpClientFactory,
        //    nameof(ServerInfoModel.DatabasesExchangeParameters), parametersManager));
        //UsesDatabase-გამორთული პროექტის სერვერზე ბაზის პარამეტრები იმალება
        if (project.ShowsDatabase())
        {
            FieldEditors.Add(new DatabaseParametersFieldEditor(application, logger, httpClientFactory,
                nameof(ServerInfoModel.CurrentDatabaseParameters), parametersManager));
            FieldEditors.Add(new DatabaseParametersFieldEditor(application, logger, httpClientFactory,
                nameof(ServerInfoModel.NewDatabaseParameters), parametersManager));
        }
    }

    //recordKind: პროექტის ან პროექტის შაბლონის სერვერები
    public static ServerInfoCruder Create(IApplication application, IServiceProvider serviceProvider, ILogger logger,
        IHttpClientFactory httpClientFactory, IParametersManager parametersManager, string projectName,
        EProjectRecordKind recordKind = EProjectRecordKind.Project)
    {
        var parameters = (SupportToolsParameters)parametersManager.Parameters;
        Dictionary<string, ServerInfoModel> currentValuesDictionary =
            parameters.GetProjectRecord(projectName, recordKind)?.ServerInfos ??
            throw new ArgumentNullException(nameof(projectName));
        return new ServerInfoCruder(application, logger, httpClientFactory, parametersManager, currentValuesDictionary,
            projectName, recordKind, serviceProvider);
    }

    public override void FillDetailsSubMenu(CliMenuSet itemSubMenuSet, string itemName)
    {
        //შაბლონის სერვერზე მხოლოდ ველები და დასაშვები ინსტრუმენტების არჩევაა: შაბლონი არც კოპირდება სხვა პროექტში,
        //არც ფაილი აქვს შესამოწმებელი და არც ინსტრუმენტები ეშვება
        if (_recordKind == EProjectRecordKind.Template)
        {
            base.FillDetailsSubMenu(itemSubMenuSet, itemName);
            itemSubMenuSet.AddMenuItem(new SelectServerAllowToolsCliMenuCommand(ParametersManager, _projectName,
                itemName, EProjectRecordKind.Template));
            return;
        }

        //სერვერის დაკოპირება არჩეულ პროექტში (ჩანაწერის წაშლისა და რედაქტირების ბრძანებების შემდეგ)
        itemSubMenuSet.AddMenuItem(new CopyServerInfoCliMenuCommand(_logger, _httpClientFactory, ParametersManager,
            _projectName, itemName));

        base.FillDetailsSubMenu(itemSubMenuSet, itemName);

        var parameters = (SupportToolsParameters)ParametersManager.Parameters;
        ServerInfoModel? server = parameters.GetServerByProject(_projectName, itemName);
        ProjectModel? project = parameters.GetProject(_projectName);

        //App Settings Json Source File-ის შედარება მთავარი პროექტის appsettings.json-თან და User Secrets-თან (ველების
        //შემდეგ). IsDbTools ტიპის პროექტის სერვერზე ეს ველი არ ჩანს
        if (server is not null && project is not null && !project.IsDbTools())
        {
            itemSubMenuSet.AddMenuItem(
                new CheckAppSettingsFileCliMenuCommand(_logger, ParametersManager, _projectName, itemName));
        }

        //დასაშვები ინსტრუმენტების არჩევა
        itemSubMenuSet.AddMenuItem(new SelectServerAllowToolsCliMenuCommand(ParametersManager, _projectName, itemName));
        //პროექტისა და სერვერისათვის შესაძლო ამოცანების ჩამონათვალი (გაშვების შესაძლებლობა)
        if (server == null || project == null)
        {
            return;
        }

        foreach (EProjectServerTools tool in Enum.GetValues<EProjectServerTools>()
                     .Intersect(server.AllowToolsList ?? []).Where(project.IsToolVisible))
        {
            itemSubMenuSet.AddMenuItem(new ProjectServerToolTaskCliMenuCommand(tool, _projectName, server,
                ParametersManager, _serviceProvider));
        }
    }
}
