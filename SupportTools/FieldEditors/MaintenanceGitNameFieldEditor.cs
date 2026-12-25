using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters.CliMenuCommands;
using AppCliTools.CliParameters.FieldEditors;
using AppCliTools.LibDataInput;
using AppCliTools.LibMenuInput;
using SupportToolsData.Models;

namespace SupportTools.FieldEditors;

//დროებითი („მიმდინარეობს სამუშაოები“) გვერდის git: ირჩევა პროექტის git-ებიდან, რომ git-ების სინქრონიზაცია მასაც
//შეეხოს. სიაში (None)-იც არის
public sealed class MaintenanceGitNameFieldEditor : FieldEditor<string>
{
    private readonly Func<string, CliMenuSet, string?, int> _inputIdFromMenuList;

    public MaintenanceGitNameFieldEditor(string propertyName) : this(propertyName, MenuInputer.InputIdFromMenuList)
    {
    }

    //კონსოლიდან არჩევა პარამეტრადაა გამოტანილი, რომ ტესტებმა პასუხები თვითონ მიაწოდონ
    // ReSharper disable once ConvertToPrimaryConstructor
    internal MaintenanceGitNameFieldEditor(string propertyName,
        Func<string, CliMenuSet, string?, int> inputIdFromMenuList) : base(propertyName)
    {
        _inputIdFromMenuList = inputIdFromMenuList;
    }

    public override ValueTask UpdateField(string? recordKey, object recordForUpdate,
        CancellationToken cancellationToken = default)
    {
        List<string> gitNames =
            [.. GetValue<List<string>?>(recordForUpdate, nameof(ProjectModel.GitProjectNames)) ?? []];
        gitNames.Sort(StringComparer.OrdinalIgnoreCase);

        var gitsMenuSet = new CliMenuSet();
        gitsMenuSet.AddMenuItem("-", new CliMenuCommand("(None)"));
        int id = 0;
        foreach (string gitName in gitNames)
        {
            gitsMenuSet.AddMenuItem(new MenuCommandWithStatusCliMenuCommand(gitName), id++);
        }

        //(None)-ს id არ აქვს, ამიტომ მისი არჩევა -1-ს აბრუნებს
        int index = _inputIdFromMenuList(FieldName, gitsMenuSet, GetValue(recordForUpdate));
        if (index < -1 || index >= gitNames.Count)
        {
            throw new DataInputException("Selected invalid ID. ");
        }

        SetValue(recordForUpdate, index == -1 ? null : gitNames[index]);
        return ValueTask.CompletedTask;
    }
}
