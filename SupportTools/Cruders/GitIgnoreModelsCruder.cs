using System.Collections.Generic;
using System.Net.Http;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters.Cruders;
using AppCliTools.CliParametersEdit;
using LibSupportToolsServerWork.Registry.Adapters;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportTools.CliMenuCommands.GitIgnoreFileTypes;
using SupportTools.Menu.SupportToolsParametersEdit;
using SupportTools.Menu.SyncRegistry;
using SupportToolsData.Models;

namespace SupportTools.Cruders;

public sealed class GitIgnoreModelsCruder : SimpleNamesListCruder
{
    private readonly List<string> _currentValuesList;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger _logger;
    private readonly IParametersManager _parametersManager;

    //public კონსტრუქტორი საჭიროა. გამოიყენება რეფლექსიით SimpleNamesListFieldEditor-ში
    // ReSharper disable once ConvertToPrimaryConstructor
    // ReSharper disable once MemberCanBePrivate.Global
    public GitIgnoreModelsCruder(ILogger logger, IHttpClientFactory httpClientFactory,
        IParametersManager parametersManager, List<string> currentValuesList) : base(parametersManager,
        "GitIgnore Model", "GitIgnore Models")
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _parametersManager = parametersManager;
        _currentValuesList = currentValuesList;
    }

    public static GitIgnoreModelsCruder Create(ILogger logger, IHttpClientFactory httpClientFactory,
        IParametersManager parametersManager)
    {
        return new GitIgnoreModelsCruder(logger, httpClientFactory, parametersManager,
            ((SupportToolsParameters)parametersManager.Parameters).GitIgnorePatterns);
    }

    protected override List<string> GetList()
    {
        return _currentValuesList;
    }

    protected override void FillListMenuAdditional(CliMenuSet cruderSubMenuSet)
    {
        var checkGitIgnoreFilesCliMenuCommand = new CheckGitIgnoreFilesCliMenuCommand(_logger, _parametersManager);
        cruderSubMenuSet.AddMenuItem(checkGitIgnoreFilesCliMenuCommand);

        var updateGitIgnoreFilesCliMenuCommand = new UpdateGitIgnoreFilesCliMenuCommand(_logger, _parametersManager);
        cruderSubMenuSet.AddMenuItem(updateGitIgnoreFilesCliMenuCommand);

        var generateCommand = new GenerateStandardGitignoreFilesCliMenuCommand(_logger, _parametersManager);
        cruderSubMenuSet.AddMenuItem(generateCommand);

        //Sync Registry მხოლოდ .gitignore შაბლონებზე (D4)
        var syncCommand = SyncRegistryCliMenuCommand.ForCollection(_logger, _httpClientFactory, _parametersManager,
            RegistryCollections.GitIgnorePatterns);
        cruderSubMenuSet.AddMenuItem(syncCommand);
    }

    //გამოყენების რაოდენობა იმ git-ების რაოდენობაა, რომლებიც ამ შაბლონს იყენებენ (GitIgnorePatternUsages)
    public override string GetStatusFor(string name)
    {
        return ItemUsages.AddUsageCount(null,
            GitIgnorePatternUsages.Find((SupportToolsParameters)_parametersManager.Parameters, name));
    }

    public override void FillDetailsSubMenu(CliMenuSet itemSubMenuSet, string itemName)
    {
        base.FillDetailsSubMenu(itemSubMenuSet, itemName);

        var getDbServerFoldersCliMenuCommand =
            new ApplyThisFileTypeToAllProjectsThatDoNotHaveATypeSpecifiedCliMenuCommand(_logger, itemName,
                _parametersManager);
        itemSubMenuSet.AddMenuItem(getDbServerFoldersCliMenuCommand);

        //გამოყენების ადგილები ბრძანების შემდეგ: არჩევისას პროგრამა git-ის მენიუში გადადის
        ItemUsages.AddMenuItems(itemSubMenuSet,
            GitIgnorePatternUsages.Find((SupportToolsParameters)_parametersManager.Parameters, itemName));
    }
}
