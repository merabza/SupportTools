using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters;
using AppCliTools.CliParameters.CliMenuCommands;
using AppCliTools.CliParameters.FieldEditors;
using AppCliTools.CliParametersDataEdit.FieldEditors;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SupportTools.FieldEditors;
using SupportToolsData;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.Cruders;

public sealed class ProjectCruder : ParCruder<ProjectModel>
{
    private const string CsProjExtension = ".csproj";
    private const string EsProjExtension = ".esproj";

    //მონაცემთა ბაზასთან დაკავშირებული ველები. UsesDatabase-გამორთულ პროექტში იმალება
    private static readonly string[] DatabaseFieldNames =
    [
        nameof(ProjectModel.DevDatabaseParameters), nameof(ProjectModel.DevDatabaseDirectConnectionName),
        nameof(ProjectModel.ProdCopyDatabaseParameters), nameof(ProjectModel.ProdCopyDatabaseDirectConnectionName),
        nameof(ProjectModel.DbContextName), nameof(ProjectModel.DataSeederRulesByTableStartupProjectFilePath),
        nameof(ProjectModel.OldDataConvertorForDataSeeder), nameof(ProjectModel.MigrationStartupProjectFilePath),
        nameof(ProjectModel.MigrationProjectFilePath), nameof(ProjectModel.PairedDbObjectsResultFileName)
    ];

    //აპლიკაციის (ვერსიის, გამოქვეყნების, API-ს, ფრონტის) ველები. IsDbTools ტიპის პროექტში იმალება; UsesDatabase-იც,
    //რადგან ასეთი პროექტი ბაზას ყოველთვის იყენებს
    private static readonly string[] ApplicationFieldNames =
    [
        nameof(ProjectModel.MajorVersion), nameof(ProjectModel.MinorVersion),
        nameof(ProjectModel.UseAlternativeWebAgent), nameof(ProjectModel.ProgramArchiveDateMask),
        nameof(ProjectModel.ProgramArchiveExtension), nameof(ProjectModel.ParametersFileDateMask),
        nameof(ProjectModel.ParametersFileExtension), nameof(ProjectModel.ProjectSecurityFolderPath),
        nameof(ProjectModel.MainProjectName), nameof(ProjectModel.ApiContractsProjectName),
        nameof(ProjectModel.SpaProjectName), nameof(ProjectModel.AppSetEnKeysJsonFileName),
        nameof(ProjectModel.KeyGuidPart), nameof(ProjectModel.UsesDatabase), nameof(ProjectModel.Endpoints),
        nameof(ProjectModel.RouteClasses), nameof(ProjectModel.FrontNpmPackageNames)
    ];

    public ProjectCruder(IApplication application, ILogger logger, IHttpClientFactory httpClientFactory,
        IParametersManager parametersManager, Dictionary<string, ProjectModel> currentValuesDictionary) : base(
        parametersManager, currentValuesDictionary, "Project", "Projects")
    {
        AddFieldEditors(FieldEditors, application, logger, httpClientFactory, parametersManager);
    }

    //პროექტის ველების რედაქტორები. იგივე სია აქვს პროექტის შაბლონს (ProjectTemplateCruder)
    internal static void AddFieldEditors(List<FieldEditor> fieldEditors, IApplication application, ILogger logger,
        IHttpClientFactory httpClientFactory, IParametersManager parametersManager)
    {
        string[] gitProjectNamesParameterNames = [nameof(ProjectModel.GitProjectNames)];
        fieldEditors.Add(new EnumFieldEditor<EProjectType>(nameof(ProjectModel.ProjectType), EProjectType.Standard));
        fieldEditors.Add(new TextFieldEditor(nameof(ProjectModel.ProjectGroupName)));
        fieldEditors.Add(new TextFieldEditor(nameof(ProjectModel.ProjectDescription)));
        fieldEditors.Add(new IntFieldEditor(nameof(ProjectModel.MajorVersion), 1));
        fieldEditors.Add(new IntFieldEditor(nameof(ProjectModel.MinorVersion)));
        fieldEditors.Add(new BoolFieldEditor(nameof(ProjectModel.UseAlternativeWebAgent)));
        fieldEditors.Add(new UseLocalPackagesFieldEditor(nameof(ProjectModel.UseLocalPackages)));
        fieldEditors.Add(new TextFieldEditor(nameof(ProjectModel.ProgramArchiveDateMask)));
        fieldEditors.Add(new TextFieldEditor(nameof(ProjectModel.ProgramArchiveExtension)));
        fieldEditors.Add(new TextFieldEditor(nameof(ProjectModel.ParametersFileDateMask)));
        fieldEditors.Add(new TextFieldEditor(nameof(ProjectModel.ParametersFileExtension)));
        fieldEditors.Add(new FolderPathFieldEditor(nameof(ProjectModel.ProjectFolderName)));
        fieldEditors.Add(new FilePathFieldEditor(nameof(ProjectModel.SolutionFileName)));
        fieldEditors.Add(new EditorConfigPatternNameFieldEditor(logger, httpClientFactory,
            nameof(ProjectModel.EditorConfigPatternName), parametersManager));
        fieldEditors.Add(new FolderPathFieldEditor(nameof(ProjectModel.ProjectSecurityFolderPath)));
        fieldEditors.Add(new GitProjectNameFieldEditor(nameof(ProjectModel.MainProjectName),
            gitProjectNamesParameterNames, CsProjExtension, parametersManager, true));
        fieldEditors.Add(new GitProjectNameFieldEditor(nameof(ProjectModel.ApiContractsProjectName),
            gitProjectNamesParameterNames, CsProjExtension, parametersManager));
        fieldEditors.Add(new GitProjectNameFieldEditor(nameof(ProjectModel.SpaProjectName),
            gitProjectNamesParameterNames, EsProjExtension, parametersManager));
        fieldEditors.Add(new MaintenanceGitNameFieldEditor(nameof(ProjectModel.MaintenanceGitName)));
        fieldEditors.Add(new FilePathFieldEditor(nameof(ProjectModel.AppSetEnKeysJsonFileName)));
        fieldEditors.Add(new TextFieldEditor(nameof(ProjectModel.KeyGuidPart)));
        fieldEditors.Add(new BoolFieldEditor(nameof(ProjectModel.UsesDatabase), true));
        fieldEditors.Add(new DatabaseParametersFieldEditor(application, logger, httpClientFactory,
            nameof(ProjectModel.DevDatabaseParameters), parametersManager));
        fieldEditors.Add(new DatabaseServerConnectionNameFieldEditor(application, logger, httpClientFactory,
            nameof(ProjectModel.DevDatabaseDirectConnectionName), parametersManager, true));
        fieldEditors.Add(new DatabaseParametersFieldEditor(application, logger, httpClientFactory,
            nameof(ProjectModel.ProdCopyDatabaseParameters), parametersManager));
        fieldEditors.Add(new DatabaseServerConnectionNameFieldEditor(application, logger, httpClientFactory,
            nameof(ProjectModel.ProdCopyDatabaseDirectConnectionName), parametersManager, true));
        fieldEditors.Add(new TextFieldEditor(nameof(ProjectModel.DbContextName)));
        //fieldEditors.Add(new FilePathFieldEditor(nameof(ProjectModel.SolutionFileNameWithMigrationProject)));
        fieldEditors.Add(new FilePathFieldEditor(nameof(ProjectModel.DataSeederRulesByTableStartupProjectFilePath)));
        fieldEditors.Add(new FilePathFieldEditor(nameof(ProjectModel.OldDataConvertorForDataSeeder)));
        fieldEditors.Add(new FilePathFieldEditor(nameof(ProjectModel.MigrationStartupProjectFilePath)));
        fieldEditors.Add(new FilePathFieldEditor(nameof(ProjectModel.MigrationProjectFilePath)));
        fieldEditors.Add(new FilePathFieldEditor(nameof(ProjectModel.PairedDbObjectsResultFileName)));

        //fieldEditors.Add(new EndpointsFieldEditor(nameof(ProjectModel.Endpoints), parametersManager));
        fieldEditors.Add(new DictionaryFieldEditor<EndpointCruder, EndpointModel>(nameof(ProjectModel.Endpoints),
            x => new EndpointCruder(parametersManager, x)));

        //fieldEditors.Add(new RouteClassesFieldEditor(nameof(ProjectModel.RouteClasses), parametersManager));
        fieldEditors.Add(new DictionaryFieldEditor<RouteClassCruder, RouteClassModel>(nameof(ProjectModel.RouteClasses),
            x => new RouteClassCruder(parametersManager, x)));

        fieldEditors.Add(new SimpleNamesListFieldEditor<ProjectNpmPackagesLisCruder>(
            nameof(ProjectModel.FrontNpmPackageNames), x => new ProjectNpmPackagesLisCruder(parametersManager, x)));
    }

    public static ProjectCruder Create(IApplication application, ILogger logger, IHttpClientFactory httpClientFactory,
        IParametersManager parametersManager)
    {
        var parameters = (SupportToolsParameters)parametersManager.Parameters;
        return new ProjectCruder(application, logger, httpClientFactory, parametersManager, parameters.Projects);
    }

    protected override void CheckFieldsEnables(ItemData itemData, string? lastEditedFieldName = null)
    {
        EnableFields((ProjectModel)itemData, EnableFieldByName);
    }

    //IsDbTools და UsesDatabase-ის მიხედვით ველების დამალვა. იგივე წესი აქვს პროექტის შაბლონს
    internal static void EnableFields(ProjectModel project, Action<string, bool> enableFieldByName)
    {
        bool isDbTools = project.IsDbTools();
        bool showsDatabase = project.ShowsDatabase();

        foreach (string fieldName in ApplicationFieldNames)
        {
            enableFieldByName(fieldName, !isDbTools);
        }

        enableFieldByName(nameof(ProjectModel.MaintenanceGitName), project.CanHaveSite());

        foreach (string fieldName in DatabaseFieldNames)
        {
            enableFieldByName(fieldName, showsDatabase);
        }
    }

    public override void FillDetailsSubMenu(CliMenuSet itemSubMenuSet, string itemName)
    {
        base.FillDetailsSubMenu(itemSubMenuSet, itemName);

        var parameters = (SupportToolsParameters)ParametersManager.Parameters;
        Dictionary<string, ProjectModel> projects = parameters.Projects;
        ProjectModel project = projects[itemName];

        var detailsCruder = new RedundantFileNameCruder(ParametersManager, itemName);
        var newItemCommand = new NewItemCliMenuCommand(detailsCruder, itemName, $"Create New {detailsCruder.CrudName}");
        itemSubMenuSet.AddMenuItem(newItemCommand);

        foreach (ItemSubMenuCliMenuCommand detailListCommand in project.RedundantFileNames.Select(mask =>
                     new ItemSubMenuCliMenuCommand(detailsCruder, mask, itemName, true)))
        {
            itemSubMenuSet.AddMenuItem(detailListCommand);
        }
    }

    public override List<CliMenuCommand> GetDetailsSubMenu(string itemName)
    {
        List<CliMenuCommand> result = base.GetDetailsSubMenu(itemName);

        var parameters = (SupportToolsParameters)ParametersManager.Parameters;
        Dictionary<string, ProjectModel> projects = parameters.Projects;
        ProjectModel project = projects[itemName];

        var detailsCruder = new RedundantFileNameCruder(ParametersManager, itemName);
        var newItemCommand = new NewItemCliMenuCommand(detailsCruder, itemName, $"Create New {detailsCruder.CrudName}");
        result.Add(newItemCommand);

        result.AddRange(project.RedundantFileNames.Select(mask =>
            new ItemSubMenuCliMenuCommand(detailsCruder, mask, itemName, true)));

        return result;
    }
}
