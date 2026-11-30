using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using LibAppInstallWork.AppSettingsCheck;
using LibGitData.Models;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.CliMenuCommands;

//სერვერის ჩანაწერის App Settings Json Source File-ის (სერვერზე ასატვირთი პარამეტრების) შედარება სოლუშენის გამშვები
//(მთავარი) პროექტის appsettings.json-თან, რომელსაც ამ პროექტის User Secrets ადევს: რა აკლია ან რა არის ცარიელი
//ატვირთვის ფაილში და რა არის მასში ზედმეტი. ჩანს მხოლოდ გასაღებები, მნიშვნელობები არა
public sealed class CheckAppSettingsFileCliMenuCommand : CliMenuCommand
{
    public const string MenuCommandName = "Check App Settings file";

    private readonly ILogger _logger;
    private readonly IParametersManager _parametersManager;
    private readonly string _projectName;
    private readonly string _serverName;

    // ReSharper disable once ConvertToPrimaryConstructor
    public CheckAppSettingsFileCliMenuCommand(ILogger logger, IParametersManager parametersManager, string projectName,
        string serverName) : base(MenuCommandName, EMenuAction.Reload, EMenuAction.Reload)
    {
        _logger = logger;
        _parametersManager = parametersManager;
        _projectName = projectName;
        _serverName = serverName;
    }

    protected override ValueTask<bool> RunBody(CancellationToken cancellationToken = default)
    {
        var parameters = (SupportToolsParameters)_parametersManager.Parameters;
        ProjectModel? project = parameters.GetProject(_projectName);
        ServerInfoModel? server = parameters.GetServerByProject(_projectName, _serverName);
        if (project is null || server is null)
        {
            return Fail($"Server {_serverName} of project {_projectName} does not exist");
        }

        if (string.IsNullOrWhiteSpace(server.AppSettingsJsonSourceFileName))
        {
            return Fail($"App Settings Json Source File Name is not specified for server {_serverName}");
        }

        string? mainProjectFileName = GetMainProjectFileName(parameters, project, out string? error);
        if (mainProjectFileName is null)
        {
            return Fail(error);
        }

        AppSettingsFileCheck? check =
            AppSettingsFileChecker.Check(mainProjectFileName, server.AppSettingsJsonSourceFileName, out error);
        if (check is null)
        {
            return Fail(error);
        }

        Write(check);
        return ValueTask.FromResult(true);
    }

    //სოლუშენის გამშვები პროექტი MainProjectName-ია, მისი ფაილი GitProjects-იდან დგინდება
    private string? GetMainProjectFileName(SupportToolsParameters parameters, ProjectModel project,
        out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(project.MainProjectName))
        {
            error = $"Main Project Name is not specified for project {_projectName}";
            return null;
        }

        var gitProjects = GitProjects.Create(_logger, parameters.GitProjects);
        if (gitProjects.GetGitProjectIfExistsByKey(project.MainProjectName) is null)
        {
            error =
                $"GitProjects has no {project.MainProjectName} (MainProjectName of project {_projectName}): run \"Update Git Projects\"";
            return null;
        }

        string? mainProjectFileName = project.MainProjectFileName(gitProjects);
        if (mainProjectFileName is null)
        {
            error = $"Project Folder Name is not specified for project {_projectName}";
        }

        return mainProjectFileName;
    }

    private ValueTask<bool> Fail(string? error)
    {
        //პაუზას მენიუს Reload აკეთებს
        StShared.WriteErrorLine(error ?? "App Settings file can not be checked", true, _logger, false);
        return ValueTask.FromResult(false);
    }

    private static void Write(AppSettingsFileCheck check)
    {
        string reference = check.UserSecretsAdded ? "appsettings.json and user secrets" : "appsettings.json";

        Console.WriteLine($"Upload file (App Settings Json Source File Name): {check.UploadFileName}");
        if (check.UploadUserSecretsFileName is not null)
        {
            Console.WriteLine(
                $"The upload adds the user secrets of the project in its folder: {check.UploadUserSecretsFileName}");
        }

        Console.WriteLine($"Compared with: {check.AppSettingsFileName}");
        if (check.UserSecretsFileName is null)
        {
            Console.WriteLine("User secrets: none, the main project has no UserSecretsId");
        }
        else
        {
            Console.WriteLine(check.UserSecretsAdded
                ? $"User secrets: {check.UserSecretsFileName}"
                : $"User secrets: {check.UserSecretsFileName} does not exist");
        }

        WriteList("Missing or not filled in the upload file", check.Comparison.MissingOrNotFilled, reference);
        WriteList($"Extra in the upload file, not in {reference}", check.Comparison.Extra, reference);
    }

    private static void WriteList(string caption, IReadOnlyList<AppSettingsDifference> differences, string reference)
    {
        Console.WriteLine();
        if (differences.Count == 0)
        {
            StShared.WriteSuccessMessage($"{caption}: none");
            return;
        }

        Console.WriteLine($"{caption} ({differences.Count.ToString(CultureInfo.InvariantCulture)}):");
        foreach (AppSettingsDifference difference in differences)
        {
            ConsoleColor existingColor = Console.ForegroundColor;
            Console.ForegroundColor = GetColor(difference);
            Console.WriteLine($"  {GetText(difference, reference)}");
            Console.ForegroundColor = existingColor;
        }
    }

    internal static string GetText(AppSettingsDifference difference, string reference)
    {
        string key = difference.ParametersCount == 1
            ? difference.Key
            : $"{difference.Key} ({difference.ParametersCount.ToString(CultureInfo.InvariantCulture)} parameters)";
        string state = difference.Kind switch
        {
            EAppSettingsDifferenceKind.Missing => ": missing",
            EAppSettingsDifferenceKind.NotFilled => ": not filled",
            _ => string.Empty
        };
        string emptyInReference = difference.Kind != EAppSettingsDifferenceKind.Extra && difference.EmptyInReference
            ? $" (empty in {reference} too)"
            : string.Empty;
        return $"{key}{state}{emptyInReference}";
    }

    //აკლია ან ცარიელია, თუმცა appsettings.json-ში (User Secrets-ით) მნიშვნელობა აქვს — წითელი. ისიც ცარიელია ან
    //ზედმეტია — ყვითელი
    internal static ConsoleColor GetColor(AppSettingsDifference difference)
    {
        return difference.Kind != EAppSettingsDifferenceKind.Extra && !difference.EmptyInReference
            ? ConsoleColor.Red
            : ConsoleColor.Yellow;
    }
}
