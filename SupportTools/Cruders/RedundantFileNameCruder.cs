using System.Collections.Generic;
using AppCliTools.CliParameters.Cruders;
using ParametersManagement.LibParameters;
using SupportToolsData;
using SupportToolsData.Models;

namespace SupportTools.Cruders;

public sealed class RedundantFileNameCruder : SimpleNamesListCruder
{
    private readonly IParametersManager _parametersManager;
    private readonly string _projectName;
    private readonly EProjectRecordKind _recordKind;

    //recordKind: პროექტის ან პროექტის შაბლონის სია
    // ReSharper disable once ConvertToPrimaryConstructor
    public RedundantFileNameCruder(IParametersManager parametersManager, string projectName,
        EProjectRecordKind recordKind = EProjectRecordKind.Project) : base(parametersManager, "Redundant File Name",
        "Redundant File Names", false, false)
    {
        _parametersManager = parametersManager;
        _projectName = projectName;
        _recordKind = recordKind;
    }

    protected override List<string> GetList()
    {
        var parameters = (SupportToolsParameters)_parametersManager.Parameters;
        ProjectModel? project = parameters.GetProjectRecord(_projectName, _recordKind);
        return project?.RedundantFileNames ?? [];
    }
}
