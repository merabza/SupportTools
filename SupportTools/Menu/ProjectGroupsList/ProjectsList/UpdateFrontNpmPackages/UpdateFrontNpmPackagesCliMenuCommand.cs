using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.LibDataInput;
using LibGitData.Models;
using LibGitWork.Helpers;
using LibNpmWork.FrontPackages;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.Menu.ProjectGroupsList.ProjectsList.UpdateFrontNpmPackages;

//„Update Front Npm Packages“ (SupportTools#26): Spa Project Name-იანი პროექტის React ფრონტის npm პაკეტების განახლება
//FrontNpmPackagesUpdater-ით. ფრონტის ფოლდერი GitProjects-იდან დგინდება (ProjectFolderName +
//SpaProjectFolderRelativePath), დროებითი ფოლდერია TempFolder\FrontNpmPackagesUpdate\{პროექტი}
public sealed class UpdateFrontNpmPackagesCliMenuCommand : CliMenuCommand
{
    public const string MenuCommandName = "Update Front Npm Packages";
    public const string WorkFolderName = "FrontNpmPackagesUpdate";

    private readonly IFrontPackagesCommands _commands;
    private readonly Func<string, bool, bool> _inputBool;
    private readonly ILogger _logger;
    private readonly IParametersManager _parametersManager;
    private readonly string _projectName;

    public UpdateFrontNpmPackagesCliMenuCommand(ILogger logger, IHttpClientFactory httpClientFactory,
        IParametersManager parametersManager, string projectName) : this(logger, parametersManager, projectName,
        new FrontPackagesCommands(() => httpClientFactory.CreateClient()), InputBool)
    {
    }

    //გარე ბრძანებები (npm, git, NuGet) და კონსოლიდან შეყვანა პარამეტრებადაა გამოტანილი, რომ ტესტებმა ისინი თვითონ
    //მიაწოდონ
    // ReSharper disable once ConvertToPrimaryConstructor
    internal UpdateFrontNpmPackagesCliMenuCommand(ILogger logger, IParametersManager parametersManager,
        string projectName, IFrontPackagesCommands commands, Func<string, bool, bool> inputBool) : base(MenuCommandName,
        EMenuAction.Reload)
    {
        _logger = logger;
        _parametersManager = parametersManager;
        _projectName = projectName;
        _commands = commands;
        _inputBool = inputBool;
    }

    protected override ValueTask<bool> RunBody(CancellationToken cancellationToken = default)
    {
        var parameters = (SupportToolsParameters)_parametersManager.Parameters;
        ProjectModel? project = parameters.GetProject(_projectName);
        if (project is null)
        {
            WriteError($"Project {_projectName} does not exist");
            return ValueTask.FromResult(false);
        }

        if (string.IsNullOrWhiteSpace(project.SpaProjectName))
        {
            WriteError($"Spa Project Name is not specified for project {_projectName}");
            return ValueTask.FromResult(false);
        }

        if (string.IsNullOrWhiteSpace(parameters.TempFolder))
        {
            WriteError("TempFolder is not specified in parameters");
            return ValueTask.FromResult(false);
        }

        string? frontFolder = GetFrontFolder(parameters, project);
        if (frontFolder is null)
        {
            return ValueTask.FromResult(false);
        }

        Console.WriteLine($"{MenuCommandName} {_projectName}: {frontFolder}");
        var updater = new FrontNpmPackagesUpdater(_logger, _commands, _inputBool);
        return ValueTask.FromResult(updater.Run(frontFolder, project.SpaProjectName,
            Path.Combine(parameters.TempFolder, WorkFolderName, _projectName)));
    }

    //გადატანის კითხვა კონსოლიდან (საჯარო კონსტრუქტორის შეყვანა)
    internal static bool InputBool(string question, bool defaultValue)
    {
        return Inputer.InputBool(question, defaultValue, false);
    }

    //ფრონტის ფოლდერი GitProjects-ის SpaProjectName-ის ჩანაწერით; ჩანაწერის გარეშე (Update Git Projects არ გაშვებულა)
    //ან ფოლდერის გარეშე - შეცდომა და null
    private string? GetFrontFolder(SupportToolsParameters parameters, ProjectModel project)
    {
        if (string.IsNullOrWhiteSpace(project.ProjectFolderName))
        {
            WriteError($"ProjectFolderName is not specified for project {_projectName}");
            return null;
        }

        var gitProjects = GitProjects.Create(null, parameters.GitProjects);
        if (project.IsSpaProjectMissing(gitProjects))
        {
            WriteError(SpaProjectFolderHelper.GetMissingSpaProjectMessage(_projectName, project.SpaProjectName));
            return null;
        }

        //GitProjects.Create ProjectRelativePath-ის გარეშე ჩანაწერს არ იღებს, ამიტომ ნაპოვნი ჩანაწერის გზა null არ არის
        string frontFolder =
            Path.Combine(project.ProjectFolderName, project.SpaProjectFolderRelativePath(gitProjects)!);
        if (Directory.Exists(frontFolder))
        {
            return frontFolder;
        }

        WriteError($"Front folder {frontFolder} of project {_projectName} does not exist");
        return null;
    }

    //შეცდომა ერთი ადგილიდან იწერება. პაუზა აქ არ სჭირდება: მენიუ ბრძანების შემდეგ თვითონ აჩერებს
    private void WriteError(string message)
    {
        StShared.WriteErrorLine(message, true, _logger, false);
    }
}
