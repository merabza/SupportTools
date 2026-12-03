using System;
using System.Collections.Generic;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters.Cruders;
using AppCliTools.CliParametersEdit;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportToolsData.Models;

namespace SupportTools.Cruders;

public sealed class RunTimeCruder : SimpleNamesWithDescriptionsCruder
{
    private readonly Dictionary<string, string> _currentValuesDict;

    //RunTime-ის გამოყენების ადგილები სახელით (RunTimeUsages). null — რაოდენობა სტატუსში არ ჩანს და ადგილების სია მენიუში
    //არ არის (RunTime-ის არჩევა)
    private readonly Func<string, IReadOnlyList<ItemUsage>>? _getUsages;
    private readonly IParametersManager _parametersManager;

    //public კონსტრუქტორი საჭიროა. გამოიყენება რეფლექსიით SimpleNamesWithDescriptionsFieldEditor-ში
    // ReSharper disable once ConvertToPrimaryConstructor
    // ReSharper disable once MemberCanBePrivate.Global
    public RunTimeCruder(IParametersManager parametersManager, Dictionary<string, string> currentValuesDict,
        Func<string, IReadOnlyList<ItemUsage>>? getUsages = null) : base(parametersManager, "RunTime", "RunTimes")
    {
        _getUsages = getUsages;
        _parametersManager = parametersManager;
        _currentValuesDict = currentValuesDict;
    }

    public static RunTimeCruder Create(IParametersManager parametersManager)
    {
        return new RunTimeCruder(parametersManager, ((SupportToolsParameters)parametersManager.Parameters).RunTimes);
    }

    protected override Dictionary<string, string> GetDictionary()
    {
        return _currentValuesDict;
    }

    //RunTime-ის აღწერა RunTime-ის არჩევისასაც ჩანს, გამოყენების რაოდენობა კი მხოლოდ Support Tools Parameters Editor-ის სიაში
    public override string? GetStatusFor(string name)
    {
        string? status = base.GetStatusFor(name);
        return _getUsages is null ? status : ItemUsages.AddUsageCount(status, _getUsages(name));
    }

    public override void FillDetailsSubMenu(CliMenuSet itemSubMenuSet, string itemName)
    {
        base.FillDetailsSubMenu(itemSubMenuSet, itemName);

        if (_getUsages is not null)
        {
            ItemUsages.AddMenuItems(itemSubMenuSet, _getUsages(itemName));
        }
    }

    protected override void FillListMenuAdditional(CliMenuSet cruderSubMenuSet)
    {
        var generateCommand = new GenerateStandardRunTimesCliMenuCommand(_parametersManager);
        cruderSubMenuSet.AddMenuItem(generateCommand);
    }
}
