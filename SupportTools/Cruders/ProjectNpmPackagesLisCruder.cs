using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliParameters.Cruders;
using ParametersManagement.LibParameters;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.Cruders;

// ReSharper disable once ClassNeverInstantiated.Global
public sealed class ProjectNpmPackagesLisCruder : SimpleNamesListCruder
{
    private readonly List<string> _currentValuesList;
    private readonly Func<string, CancellationToken, ValueTask<string?>> _inputNpmPackageName;
    private readonly IParametersManager _parametersManager;

    //public კონსტრუქტორი საჭიროა. გამოიყენება რეფლექსიით SimpleNamesListFieldEditor-ში
    // ReSharper disable once MemberCanBePrivate.Global
    public ProjectNpmPackagesLisCruder(IParametersManager parametersManager, List<string> currentValuesList) : this(
        parametersManager, currentValuesList,
        (fieldName, cancellationToken) => NpmPackagesCruder.Create(parametersManager)
            .GetNameWithPossibleNewName(fieldName, null, null, false, cancellationToken))
    {
    }

    //პაკეტის სახელის შეყვანა კონსოლის მენიუდან პარამეტრადაა გამოტანილი, რომ ტესტებმა პასუხი თვითონ მიაწოდონ
    // ReSharper disable once ConvertToPrimaryConstructor
    internal ProjectNpmPackagesLisCruder(IParametersManager parametersManager, List<string> currentValuesList,
        Func<string, CancellationToken, ValueTask<string?>> inputNpmPackageName) : base(parametersManager,
        "Npm Package", "Npm Packages")
    {
        _parametersManager = parametersManager;
        _currentValuesList = currentValuesList;
        _inputNpmPackageName = inputNpmPackageName;
    }

    //public static ProjectNpmPackagesLisCruder Create(ProjectModel project, IParametersManager parametersManager)
    //{
    //    return new ProjectNpmPackagesLisCruder(parametersManager, project.FrontNpmPackageNames);
    //}

    protected override List<string> GetList()
    {
        return _currentValuesList;
    }

    protected override async ValueTask<string?> InputNewRecordName(CancellationToken cancellationToken = default)
    {
        string? newNpmPackageName = await _inputNpmPackageName("Npm Package Name", cancellationToken);

        if (!string.IsNullOrWhiteSpace(newNpmPackageName))
        {
            return newNpmPackageName;
        }

        StShared.WriteErrorLine("Name is empty", true);
        return null;
    }

    public override string? GetStatusFor(string name)
    {
        Dictionary<string, string> npmPackages = ((SupportToolsParameters)_parametersManager.Parameters).NpmPackages;
        return npmPackages.GetValueOrDefault(name);
    }
}
