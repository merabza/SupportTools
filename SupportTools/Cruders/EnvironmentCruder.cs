using System;
using System.Collections.Generic;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters.Cruders;
using AppCliTools.CliTools.CliMenuCommands;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportTools.Models;
using SupportToolsData.Models;

namespace SupportTools.Cruders;

public sealed class EnvironmentCruder : SimpleNamesWithDescriptionsCruder
{
    private readonly Dictionary<string, string> _currentValuesDict;

    //გარემოს გამოყენების ადგილები გარემოს სახელით (EnvironmentUsages). null — რაოდენობა სტატუსში არ ჩანს და ადგილების
    //სია მენიუში არ არის (გარემოს არჩევა)
    private readonly Func<string, IReadOnlyList<EnvironmentUsage>>? _getUsages;
    private readonly IParametersManager _parametersManager;

    //public კონსტრუქტორი საჭიროა. გამოიყენება რეფლექსიით SimpleNamesWithDescriptionsFieldEditor-ში
    // ReSharper disable once ConvertToPrimaryConstructor
    // ReSharper disable once MemberCanBePrivate.Global
    public EnvironmentCruder(IParametersManager parametersManager, Dictionary<string, string> currentValuesDict,
        Func<string, IReadOnlyList<EnvironmentUsage>>? getUsages = null) : base(parametersManager, "Environment",
        "Environments")
    {
        _parametersManager = parametersManager;
        _currentValuesDict = currentValuesDict;
        _getUsages = getUsages;
    }

    public static EnvironmentCruder Create(IParametersManager parametersManager)
    {
        return new EnvironmentCruder(parametersManager,
            ((SupportToolsParameters)parametersManager.Parameters).Environments);
    }

    protected override Dictionary<string, string> GetDictionary()
    {
        return _currentValuesDict;
    }

    //გარემოს აღწერა გარემოს არჩევისასაც ჩანს, გამოყენების რაოდენობა კი მხოლოდ გარემოების სიაში
    public override string? GetStatusFor(string name)
    {
        string? status = base.GetStatusFor(name);
        if (_getUsages is null)
        {
            return status;
        }

        string usageCount = $"Usage count: {_getUsages(name).Count}";
        return status is null ? usageCount : $"{status}, {usageCount}";
    }

    public override void FillDetailsSubMenu(CliMenuSet itemSubMenuSet, string itemName)
    {
        base.FillDetailsSubMenu(itemSubMenuSet, itemName);

        if (_getUsages is null)
        {
            return;
        }

        //გარემოს გამოყენების ადგილები ველების შემდეგ: არჩევისას პროგრამა ადგილის მენიუში გადადის
        foreach (EnvironmentUsage usage in _getUsages(itemName))
        {
            itemSubMenuSet.AddMenuItem(new InfoCliMenuCommand(usage.Name, usage.MenuLink));
        }
    }

    protected override void FillListMenuAdditional(CliMenuSet cruderSubMenuSet)
    {
        var generateCommand = new GenerateStandardEnvironmentsCliMenuCommand(_parametersManager);
        cruderSubMenuSet.AddMenuItem(generateCommand);
    }
}
