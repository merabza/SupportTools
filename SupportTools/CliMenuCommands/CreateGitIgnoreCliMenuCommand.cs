using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.LibDataInput;
using LibGitWork.ToolCommandParameters;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.CliMenuCommands;

//გიტის ფოლდერში .gitignore ფაილის შექმნა გიტის GitIgnorePatternName შაბლონიდან.
//არსებული ფაილი გადაიწერება მხოლოდ მომხმარებლის თანხმობით
public sealed class CreateGitIgnoreCliMenuCommand : CliMenuCommand
{
    public const string MenuName = "Create .gitignore";

    private readonly string _gitProjectName;
    private readonly Func<string, bool, bool> _inputBool;
    private readonly ILogger _logger;
    private readonly IParametersManager _parametersManager;
    private readonly string _projectName;

    public CreateGitIgnoreCliMenuCommand(ILogger logger, IParametersManager parametersManager, string projectName,
        string gitProjectName) : this(logger, parametersManager, projectName, gitProjectName,
        (fieldName, defaultValue) => Inputer.InputBool(fieldName, defaultValue, false))
    {
    }

    //კონსოლიდან შეყვანა პარამეტრადაა გამოტანილი, რომ ტესტებმა პასუხი თვითონ მიაწოდონ
    // ReSharper disable once ConvertToPrimaryConstructor
    internal CreateGitIgnoreCliMenuCommand(ILogger logger, IParametersManager parametersManager, string projectName,
        string gitProjectName, Func<string, bool, bool> inputBool) : base(MenuName, EMenuAction.Reload)
    {
        _logger = logger;
        _parametersManager = parametersManager;
        _projectName = projectName;
        _gitProjectName = gitProjectName;
        _inputBool = inputBool;
    }

    protected override ValueTask<bool> RunBody(CancellationToken cancellationToken = default)
    {
        var parameters = (SupportToolsParameters)_parametersManager.Parameters;

        string? folderForGitignoreFiles = parameters.FolderForGitignoreFiles;
        if (string.IsNullOrWhiteSpace(folderForGitignoreFiles))
        {
            StShared.WriteErrorLine("FolderForGitignoreFiles is not specified", true, _logger);
            return ValueTask.FromResult(false);
        }

        //გიტის ლოკალური ფოლდერი დგინდება ისევე, როგორც სინქრონიზაციისას (ცარიელი GitIgnorePatternName-იც აქ ჩერდება)
        var gitSyncParameters = GitSyncParameters.Create(_logger, parameters, _projectName, _gitProjectName, true);
        if (gitSyncParameters is null)
        {
            return ValueTask.FromResult(false);
        }

        string gitIgnorePatternName = gitSyncParameters.GitData.GitIgnorePatternName;
        string templateFileName =
            SupportToolsParameters.GetGitIgnoreModelFilePath(folderForGitignoreFiles, gitIgnorePatternName);
        if (!File.Exists(templateFileName))
        {
            StShared.WriteErrorLine($".gitignore template file {templateFileName} does not exist", true, _logger);
            return ValueTask.FromResult(false);
        }

        //დაუკლონავ გიტში ფაილი არ იქმნება: არაცარიელ ფოლდერში კლონი ვეღარ გაკეთდებოდა
        string gitFolder = Path.Combine(gitSyncParameters.GitsFolder, gitSyncParameters.GitData.GitProjectFolderName);
        if (!Directory.Exists(gitFolder))
        {
            StShared.WriteErrorLine($"Git folder {gitFolder} does not exist", true, _logger);
            return ValueTask.FromResult(false);
        }

        string gitIgnoreFileName = Path.Combine(gitFolder, ".gitignore");
        if (File.Exists(gitIgnoreFileName) && !_inputBool($"File {gitIgnoreFileName} exists, overwrite?", false))
        {
            return ValueTask.FromResult(false);
        }

        File.Copy(templateFileName, gitIgnoreFileName, true);
        Console.WriteLine($"{gitIgnoreFileName} created from template {gitIgnorePatternName}");
        return ValueTask.FromResult(true);
    }
}
