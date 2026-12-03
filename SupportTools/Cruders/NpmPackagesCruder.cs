using System;
using System.Collections.Generic;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters.Cruders;
using AppCliTools.CliParametersEdit;
using ParametersManagement.LibParameters;
using SupportToolsData.Models;

namespace SupportTools.Cruders;

// ReSharper disable once ClassNeverInstantiated.Global
public sealed class NpmPackagesCruder : SimpleNamesWithDescriptionsCruder
{
    private readonly Dictionary<string, string> _currentValuesDict;

    //პაკეტის გამოყენების ადგილები სახელით (NpmPackageUsages). null — რაოდენობა სტატუსში არ ჩანს და ადგილების სია მენიუში
    //არ არის (პაკეტის არჩევა)
    private readonly Func<string, IReadOnlyList<ItemUsage>>? _getUsages;

    //public კონსტრუქტორი საჭიროა. გამოიყენება რეფლექსიით SimpleNamesWithDescriptionsFieldEditor-ში
    // ReSharper disable once ConvertToPrimaryConstructor
    // ReSharper disable once MemberCanBePrivate.Global
    public NpmPackagesCruder(IParametersManager parametersManager, Dictionary<string, string> currentValuesDict,
        Func<string, IReadOnlyList<ItemUsage>>? getUsages = null) : base(parametersManager, "Npm Package",
        "Npm Packages")
    {
        _getUsages = getUsages;
        _currentValuesDict = currentValuesDict;
    }

    public static NpmPackagesCruder Create(IParametersManager parametersManager)
    {
        return new NpmPackagesCruder(parametersManager,
            ((SupportToolsParameters)parametersManager.Parameters).NpmPackages);
    }

    protected override Dictionary<string, string> GetDictionary()
    {
        return _currentValuesDict;
    }

    //პაკეტის აღწერა პაკეტის არჩევისასაც ჩანს, გამოყენების რაოდენობა კი მხოლოდ Support Tools Parameters Editor-ის სიაში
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
}
