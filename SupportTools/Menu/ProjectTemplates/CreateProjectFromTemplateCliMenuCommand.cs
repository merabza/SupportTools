using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.LibDataInput;
using ParametersManagement.LibParameters;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.Menu.ProjectTemplates;

//შაბლონის მიხედვით ახალი პროექტის შექმნა: {ProjectName} იცვლება ახალი პროექტის სახელით, ყოველი სხვა {სახელი}
//კონსტრუქციისთვის მნიშვნელობა ცალკე კითხვით შეიყვანება. თვითონ შაბლონი არ იცვლება
public sealed class CreateProjectFromTemplateCliMenuCommand : CliMenuCommand
{
    private readonly Func<string, bool, bool> _inputBool;
    private readonly Func<string, string?, string?> _inputText;
    private readonly IParametersManager _parametersManager;
    private readonly string _templateName;

    public CreateProjectFromTemplateCliMenuCommand(IParametersManager parametersManager, string templateName) : this(
        parametersManager, templateName, (fieldName, defaultValue) => Inputer.InputText(fieldName, defaultValue),
        (fieldName, defaultValue) => Inputer.InputBool(fieldName, defaultValue, false))
    {
    }

    //კონსოლიდან შეყვანა პარამეტრებადაა გამოტანილი, რომ ტესტებმა პასუხები თვითონ მიაწოდონ
    // ReSharper disable once ConvertToPrimaryConstructor
    internal CreateProjectFromTemplateCliMenuCommand(IParametersManager parametersManager, string templateName,
        Func<string, string?, string?> inputText, Func<string, bool, bool> inputBool) : base(
        "Create Project From Template", EMenuAction.Reload, EMenuAction.Reload, templateName)
    {
        _parametersManager = parametersManager;
        _templateName = templateName;
        _inputText = inputText;
        _inputBool = inputBool;
    }

    protected override async ValueTask<bool> RunBody(CancellationToken cancellationToken = default)
    {
        var parameters = (SupportToolsParameters)_parametersManager.Parameters;

        ProjectModel? template = parameters.ProjectModelTemplates.GetValueOrDefault(_templateName);
        if (template is null)
        {
            StShared.WriteErrorLine($"Project template {_templateName} does not found", true);
            return false;
        }

        if (!_inputBool($"Are you sure you want to create a new project from template {_templateName}?", false))
        {
            return false;
        }

        string projectName = InputNewProjectName(parameters.Projects);

        Dictionary<string, string> values = new(StringComparer.Ordinal)
        {
            [ProjectTemplatePlaceholders.ProjectNamePlaceholder] = projectName
        };

        foreach (string name in ProjectTemplatePlaceholders.FindNames(template).Where(name =>
                     name != ProjectTemplatePlaceholders.ProjectNamePlaceholder))
        {
            values[name] = _inputText($"Value for {{{name}}}", null) ?? string.Empty;
        }

        ProjectTemplateApplyResult result = ProjectTemplatePlaceholders.Apply(template, values);
        if (result.Project is null)
        {
            StShared.WriteErrorLine($"Project {projectName} is not created: {result.Error}", true);
            return false;
        }

        parameters.Projects.Add(projectName, result.Project);
        return await _parametersManager.Save(parameters, $"Project {projectName} created from template {_templateName}",
            null, cancellationToken);
    }

    //სახელი არ შეიძლება იყოს ცარიელი ან უკვე გამოყენებული. შედარება რეგისტრის გარეშეა, რადგან რეესტრი სახელებს
    //რეგისტრის გარეშე ადარებს
    private string InputNewProjectName(Dictionary<string, ProjectModel> projects)
    {
        while (true)
        {
            string projectName = (_inputText("New Project Name", null) ?? string.Empty).Trim();

            if (projectName.Length == 0)
            {
                WriteInputError("Project name is empty");
            }
            else if (projects.Keys.Contains(projectName, StringComparer.OrdinalIgnoreCase))
            {
                WriteInputError($"Project with name {projectName} already exists");
            }
            else
            {
                return projectName;
            }
        }
    }

    //შეყვანის შეცდომა: სახელი თავიდან იკითხება, ამიტომ პაუზა არ სჭირდება
    private static void WriteInputError(string message)
    {
        StShared.WriteErrorLine(message, true, null, false);
    }
}
