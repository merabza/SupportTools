using System;
using System.Collections.Generic;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters.Cruders;
using AppCliTools.CliParametersEdit;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportToolsData.Models;

namespace SupportTools.Cruders;

public sealed class ReactAppTypeCruder : SimpleNamesWithDescriptionsCruder
{
    private readonly Dictionary<string, string> _currentValuesDict;

    //შაბლონის გამოყენების ადგილები სახელით (ReactAppTemplateUsages). null — რაოდენობა სტატუსში არ ჩანს და ადგილების სია მენიუში
    //არ არის (შაბლონის არჩევა)
    private readonly Func<string, IReadOnlyList<ItemUsage>>? _getUsages;
    private readonly ILogger _logger;
    private readonly IParametersManager _parametersManager;

    //public კონსტრუქტორი საჭიროა. გამოიყენება რეფლექსიით SimpleNamesWithDescriptionsFieldEditor-ში
    // ReSharper disable once ConvertToPrimaryConstructor
    // ReSharper disable once MemberCanBePrivate.Global
    public ReactAppTypeCruder(ILogger logger, IParametersManager parametersManager,
        Dictionary<string, string> currentValuesDict, Func<string, IReadOnlyList<ItemUsage>>? getUsages = null) : base(
        parametersManager, "React App Type", "React App Types")
    {
        _getUsages = getUsages;
        _logger = logger;
        _parametersManager = parametersManager;
        _currentValuesDict = currentValuesDict;
    }

    public static ReactAppTypeCruder Create(ILogger logger, IParametersManager parametersManager)
    {
        return new ReactAppTypeCruder(logger, parametersManager,
            ((SupportToolsParameters)parametersManager.Parameters).ReactAppTemplates);
    }

    protected override Dictionary<string, string> GetDictionary()
    {
        return _currentValuesDict;
    }

    //შაბლონის აღწერა შაბლონის არჩევისასაც ჩანს, გამოყენების რაოდენობა კი მხოლოდ Support Tools Parameters Editor-ის სიაში
    public override string? GetStatusFor(string name)
    {
        string? status = base.GetStatusFor(name);
        return _getUsages is null ? status : ItemUsages.AddUsageCount(status, _getUsages(name));
    }

    protected override void FillListMenuAdditional(CliMenuSet cruderSubMenuSet)
    {
        var reCreateAllReactAppsByTemplatesCliMenuCommand =
            new ReCreateAllReactAppsByTemplatesCliMenuCommand(_logger, _parametersManager);
        cruderSubMenuSet.AddMenuItem(reCreateAllReactAppsByTemplatesCliMenuCommand);
    }

    public override void FillDetailsSubMenu(CliMenuSet itemSubMenuSet, string itemName)
    {
        base.FillDetailsSubMenu(itemSubMenuSet, itemName);

        Dictionary<string, string> reactAppTemplateNames = GetDictionary();
        if (!reactAppTemplateNames.TryGetValue(itemName, out string? name))
        {
            return;
        }

        var reCreateReactCommand =
            new ReCreateReactAppByTemplateNameCliMenuCommand(_logger, _parametersManager, itemName, name);
        itemSubMenuSet.AddMenuItem(reCreateReactCommand);

        //გამოყენების ადგილები ბრძანების შემდეგ
        if (_getUsages is not null)
        {
            ItemUsages.AddMenuItems(itemSubMenuSet, _getUsages(itemName));
        }
    }
}
