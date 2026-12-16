using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using LibGitData.Models;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibParameters;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.UpdateFrontNpmPackages;
using SupportTools.Tests.FrontNpmPackages;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Menu.ProjectGroupsList.ProjectsList.UpdateFrontNpmPackages;

//"Update Front Npm Packages" over FakeFrontPackagesCommands. Project App (folder {temp}\Projects\App) has the front
//appfront in GitProjects at AppFront\appfront; TempFolder is {temp}\Temp
[Collection(ConsoleCaptureCollection.Name)]
public sealed class UpdateFrontNpmPackagesCliMenuCommandTests : IDisposable
{
    private const string ProjectName = "App";

    private readonly FakeFrontPackagesCommands _commands = new();
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly string _frontFolder;
    private readonly TextWriter _originalConsoleOutput;
    private readonly SupportToolsParameters _parameters = new();
    private readonly Mock<IParametersManager> _parametersManager = new();
    private readonly ProjectModel _project;

    private readonly string _tempFolder =
        Path.Combine(Path.GetTempPath(), $"UpdateFrontCommandTests_{Guid.NewGuid():N}");

    public UpdateFrontNpmPackagesCliMenuCommandTests()
    {
        string projectFolder = Path.Combine(_tempFolder, "Projects", ProjectName);
        _frontFolder = Path.Combine(projectFolder, "AppFront", "appfront");
        Directory.CreateDirectory(_frontFolder);
        File.WriteAllText(Path.Combine(_frontFolder, "package.json"), """
                                                                      {
                                                                        "scripts": { "build": "vite build" },
                                                                        "dependencies": { "react": "^19.1.0" }
                                                                      }
                                                                      """);
        _project = new ProjectModel { ProjectFolderName = projectFolder, SpaProjectName = "appfront" };
        _parameters.Projects[ProjectName] = _project;
        _parameters.TempFolder = Path.Combine(_tempFolder, "Temp");
        _parameters.GitProjects["appfront"] = new GitProjectDataModel
        {
            GitName = "AppFront", ProjectRelativePath = @"AppFront\appfront", ProjectFileName = "appfront.esproj"
        };
        _parametersManager.SetupGet(x => x.Parameters).Returns(_parameters);
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        GitTestRepositories.DeleteFolder(_tempFolder);
    }

    [Fact]
    public void Constructor_WhenCreated_NamesTheCommandAndReloadsTheMenu()
    {
        // Act
        UpdateFrontNpmPackagesCliMenuCommand sut = CreateSut(false);

        // Assert
        Assert.Equal("Update Front Npm Packages", sut.Name);
        Assert.Equal(EMenuAction.Reload, sut.MenuActionOnBodySuccess);
    }

    //the front folder comes from GitProjects, the work folder is TempFolder\FrontNpmPackagesUpdate\{project}
    [Fact]
    public async Task Run_WhenProjectHasAFront_UpdatesItInTheTempFolderOfTheProject()
    {
        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut(false));

        // Assert
        Assert.True(result);
        string workRoot = Path.Combine(_tempFolder, "Temp", "FrontNpmPackagesUpdate", ProjectName);
        Assert.Contains($"git status package.json package-lock.json @ {_frontFolder}", _commands.Calls);
        Assert.Contains($"create vite appfront @ {Path.Combine(workRoot, "Template")}", _commands.Calls);
        Assert.Contains($"npm install @ {Path.Combine(workRoot, "Work", "appfront")}", _commands.Calls);
        Assert.StartsWith($"Update Front Npm Packages App: {_frontFolder}", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_WhenProjectDoesNotExist_ReportsIt()
    {
        // Arrange
        _parameters.Projects.Clear();

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut(true));

        // Assert
        Assert.False(result);
        Assert.Empty(_commands.Calls);
        Assert.Contains("Project App does not exist", _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task Run_WhenProjectHasNoSpaProjectName_ReportsIt(string? spaProjectName)
    {
        // Arrange
        _project.SpaProjectName = spaProjectName;

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut(true));

        // Assert
        Assert.False(result);
        Assert.Empty(_commands.Calls);
        Assert.Contains("Spa Project Name is not specified for project App", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_WhenTempFolderIsNotSpecified_ReportsIt()
    {
        // Arrange
        _parameters.TempFolder = null;

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut(true));

        // Assert
        Assert.False(result);
        Assert.Empty(_commands.Calls);
        Assert.Contains("TempFolder is not specified in parameters", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    //Update Git Projects was not run, so the folder of the front is not known
    [Fact]
    public async Task Run_WhenGitProjectsHasNoFrontRecord_ReportsHowToGetIt()
    {
        // Arrange
        _parameters.GitProjects.Clear();

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut(true));

        // Assert
        Assert.False(result);
        Assert.Empty(_commands.Calls);
        Assert.Contains("GitProjects has no appfront (SpaProjectName of project App)", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_WhenProjectFolderIsNotSpecified_ReportsIt()
    {
        // Arrange
        _parameters.Projects[ProjectName] = new ProjectModel { SpaProjectName = "appfront" };

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut(true));

        // Assert
        Assert.False(result);
        Assert.Contains("ProjectFolderName is not specified for project App", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_WhenFrontFolderDoesNotExist_ReportsIt()
    {
        // Arrange
        Directory.Delete(_frontFolder, true);

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut(true));

        // Assert
        Assert.False(result);
        Assert.Empty(_commands.Calls);
        Assert.Contains($"Front folder {_frontFolder} of project App does not exist", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    //the public constructor asks on the console, Enter meaning the given default. The test host has no console input,
    //so reading the answer fails right after the question is printed
    [Theory]
    [InlineData(true, "Apply? (y/n)[y]: ")]
    [InlineData(false, "Apply? (y/n)[n]: ")]
    public void InputBool_WhenCalledOnTheConsole_PrintsTheQuestionWithItsDefault(bool defaultValue, string expected)
    {
        // Act
        Assert.Throws<InvalidOperationException>(() =>
            UpdateFrontNpmPackagesCliMenuCommand.InputBool("Apply?", defaultValue));

        // Assert
        Assert.Contains(expected, _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    private UpdateFrontNpmPackagesCliMenuCommand CreateSut(bool answer)
    {
        return new UpdateFrontNpmPackagesCliMenuCommand(new Mock<ILogger>().Object, _parametersManager.Object,
            ProjectName, _commands, (_, _) => answer);
    }
}
