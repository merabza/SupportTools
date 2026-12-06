using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.LibDataInput;
using ParametersManagement.LibParameters;
using SupportTools.Menu.ProjectTemplates;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.Menu.ProjectGroupsList.ProjectsList.SaveAsTemplate;

//მიმდინარე პროექტიდან ახალი პროექტის შაბლონის შექმნა: შაბლონში კოპირდება პროექტის ყველა პარამეტრი, სერვერებისა და
//დასაშვები ინსტრუმენტების ჩათვლით. თვითონ პროექტი არ იცვლება
public sealed class SaveAsTemplateCliMenuCommand : CliMenuCommand
{
    private readonly Func<string, bool, bool> _inputBool;
    private readonly Func<string, string?, string?> _inputText;
    private readonly IParametersManager _parametersManager;
    private readonly string _projectName;

    public SaveAsTemplateCliMenuCommand(IParametersManager parametersManager, string projectName) : this(
        parametersManager, projectName, (fieldName, defaultValue) => Inputer.InputText(fieldName, defaultValue),
        (fieldName, defaultValue) => Inputer.InputBool(fieldName, defaultValue, false))
    {
    }

    //კონსოლიდან შეყვანა პარამეტრებადაა გამოტანილი, რომ ტესტებმა პასუხები თვითონ მიაწოდონ
    // ReSharper disable once ConvertToPrimaryConstructor
    internal SaveAsTemplateCliMenuCommand(IParametersManager parametersManager, string projectName,
        Func<string, string?, string?> inputText, Func<string, bool, bool> inputBool) : base("Save as Template",
        EMenuAction.Reload, EMenuAction.Reload, projectName)
    {
        _parametersManager = parametersManager;
        _projectName = projectName;
        _inputText = inputText;
        _inputBool = inputBool;
    }

    protected override async ValueTask<bool> RunBody(CancellationToken cancellationToken = default)
    {
        var parameters = (SupportToolsParameters)_parametersManager.Parameters;

        ProjectModel? project = parameters.GetProject(_projectName);
        if (project is null)
        {
            StShared.WriteErrorLine($"Project {_projectName} does not found", true);
            return false;
        }

        if (!_inputBool($"Are you sure you want to create a new template from project {_projectName}?", false))
        {
            return false;
        }

        string templateName = InputNewTemplateName(parameters.ProjectModelTemplates);

        parameters.ProjectModelTemplates.Add(templateName, ProjectTemplatePlaceholders.Copy(project));
        return await _parametersManager.Save(parameters,
            $"Project template {templateName} created from project {_projectName}", null, cancellationToken);
    }

    //სახელი არ შეიძლება იყოს ცარიელი ან უკვე გამოყენებული. შედარება რეგისტრის გარეშეა, რადგან რეესტრი სახელებს
    //რეგისტრის გარეშე ადარებს
    private string InputNewTemplateName(Dictionary<string, ProjectModel> templates)
    {
        while (true)
        {
            string templateName = (_inputText("New Template Name", _projectName) ?? string.Empty).Trim();

            if (templateName.Length == 0)
            {
                WriteInputError("Template name is empty");
            }
            else if (templates.Keys.Contains(templateName, StringComparer.OrdinalIgnoreCase))
            {
                WriteInputError($"Template with name {templateName} already exists");
            }
            else
            {
                return templateName;
            }
        }
    }

    //შეყვანის შეცდომა: სახელი თავიდან იკითხება, ამიტომ პაუზა არ სჭირდება
    private static void WriteInputError(string message)
    {
        StShared.WriteErrorLine(message, true, null, false);
    }
}
