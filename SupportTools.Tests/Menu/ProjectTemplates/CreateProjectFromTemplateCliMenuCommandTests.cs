using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters.CliMenuCommands;
using AppCliTools.LibDataInput;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibDatabaseParameters;
using ParametersManagement.LibParameters;
using SupportTools.Menu;
using SupportTools.Menu.ImportProject;
using SupportTools.Menu.ProjectTemplates;
using SupportToolsData;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;
using Xunit;

namespace SupportTools.Tests.Menu.ProjectTemplates;

[Collection(ConsoleCaptureCollection.Name)]
public sealed class CreateProjectFromTemplateCliMenuCommandTests : IDisposable
{
    private const string TemplateName = "Service Template";

    private readonly Queue<bool> _boolAnswers = new();
    private readonly List<string> _boolPrompts = [];
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly TextWriter _originalConsoleOutput;
    private readonly SupportToolsParameters _parameters = new();
    private readonly Mock<IParametersManager> _parametersManager = new();
    private readonly Queue<string?> _textAnswers = new();
    private readonly List<(string FieldName, string? DefaultValue)> _textPrompts = [];

    public CreateProjectFromTemplateCliMenuCommandTests()
    {
        _parameters.ProjectModelTemplates[TemplateName] = new ProjectModel
        {
            ProjectType = EProjectType.IsService,
            ProjectGroupName = "{Group}",
            ProjectFolderName = @"D:\1WorkDotnet\{ProjectName}",
            MainProjectName = "{ProjectName}",
            DevDatabaseParameters = new DatabaseParameters { DatabaseName = "{ProjectName}{DbSuffix}" },
            GitProjectNames = ["{ProjectName}", "SystemTools"],
            ServerInfos =
            {
                ["{Server}|Prod"] = new ServerInfoModel { ServerName = "{Server}", EnvironmentName = "Prod" }
            },
            AllowToolsList = [EProjectTools.GenerateApiRoutes]
        };
        _parametersManager.SetupGet(x => x.Parameters).Returns(_parameters);
        _parametersManager.Setup(x => x.Save(It.IsAny<IParameters>(), It.IsAny<string>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
    }

    [Fact]
    public void Constructor_WhenCreated_NamesCommandAndReloadsMenu()
    {
        // Act
        var sut = new CreateProjectFromTemplateCliMenuCommand(_parametersManager.Object, TemplateName);

        // Assert
        Assert.Equal("Create Project From Template", sut.Name);
        Assert.Equal(EMenuAction.Reload, sut.MenuActionOnBodySuccess);
        Assert.Equal(EMenuAction.Reload, sut.MenuActionOnBodyFail);
        Assert.Equal(TemplateName, sut.ParentMenuName);
    }

    [Fact]
    public void FactoryStrategy_CreatesTheListOfProjectTemplates()
    {
        // Arrange
        var strategy = new ProjectTemplatesCliMenuCommandFactoryStrategy(new Mock<IApplication>().Object,
            new Mock<IServiceProvider>().Object,
            new Mock<ILogger<ProjectTemplatesCliMenuCommandFactoryStrategy>>().Object,
            new Mock<IHttpClientFactory>().Object, _parametersManager.Object);

        // Act
        CliMenuCommand command = strategy.CreateMenuCommand();

        // Assert
        Assert.IsType<CruderListCliMenuCommand>(command);
        Assert.Equal("Project Templates", command.Name);
        List<CliMenuItem> items = CliMenuTestAccess.GetMenuItems(command.GetSubMenu()!);
        Assert.Equal(["New Project Template", TemplateName], items.Take(2).Select(x => x.MenuItemName));
    }

    //the public constructor asks on the console: the confirmation defaults to No and the project name has no default
    //(the test host has no console keys, so the name prompt throws after it is written)
    [Fact]
    public async Task PublicConstructor_WhenRun_AsksOnTheConsoleWithTheDefaults()
    {
        // Arrange
        var sut = new CreateProjectFromTemplateCliMenuCommand(_parametersManager.Object, TemplateName);
        Inputer.AnswerYesToAll = true;

        // Act
        try
        {
            await Assert.ThrowsAnyAsync<InvalidOperationException>(() => CliMenuTestAccess.InvokeRunBody(sut));
        }
        finally
        {
            Inputer.AnswerYesToAll = false;
        }

        // Assert
        string console = _consoleOutput.ToString();
        Assert.Contains($"Are you sure you want to create a new project from template {TemplateName}? (y/n)[n]",
            console, StringComparison.Ordinal);
        Assert.Contains("Enter New Project Name : ", console, StringComparison.Ordinal);
        Assert.Empty(_parameters.Projects);
    }

    [Fact]
    public void MainMenu_ListsProjectTemplatesRightAfterImportProject()
    {
        // Act
        List<string> names = MenuData.MainMenuCommandFactoryStrategyNames;

        // Assert
        Assert.Equal(names.IndexOf(nameof(ImportProjectCliMenuCommandFactoryStrategy)) + 1,
            names.IndexOf(nameof(ProjectTemplatesCliMenuCommandFactoryStrategy)));
    }

    //{ProjectName} is the project name; every other name is asked once, in the order of its first appearance
    [Fact]
    public async Task RunBody_WhenConfirmed_CreatesProjectWithReplacedPlaceholdersAndSavesRoot()
    {
        // Arrange
        _boolAnswers.Enqueue(true);
        _textAnswers.Enqueue(" AppNew ");
        _textAnswers.Enqueue("New Group");
        _textAnswers.Enqueue("Dev");
        _textAnswers.Enqueue("riga");

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.True(result);
        Assert.Equal([$"Are you sure you want to create a new project from template {TemplateName}?"], _boolPrompts);
        Assert.Equal([
            ("New Project Name", null), ("Value for {Group}", null), ("Value for {DbSuffix}", null),
            ("Value for {Server}", null)
        ], _textPrompts);
        ProjectModel project = Assert.Contains("AppNew", _parameters.Projects);
        Assert.Equal(EProjectType.IsService, project.ProjectType);
        Assert.Equal("New Group", project.ProjectGroupName);
        Assert.Equal(@"D:\1WorkDotnet\AppNew", project.ProjectFolderName);
        Assert.Equal("AppNew", project.MainProjectName);
        Assert.Equal("AppNewDev", project.DevDatabaseParameters!.DatabaseName);
        Assert.Equal(["AppNew", "SystemTools"], project.GitProjectNames);
        Assert.Equal("riga", Assert.Contains("riga|Prod", project.ServerInfos).ServerName);
        Assert.Equal([EProjectTools.GenerateApiRoutes], project.AllowToolsList);
        Assert.Equal("{ProjectName}", _parameters.ProjectModelTemplates[TemplateName].MainProjectName);
        _parametersManager.Verify(
            x => x.Save(_parameters, $"Project AppNew created from template {TemplateName}", null,
                It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RunBody_WhenValueIsNotEntered_ReplacesWithEmptyText()
    {
        // Arrange
        _boolAnswers.Enqueue(true);
        _textAnswers.Enqueue("AppNew");
        _textAnswers.Enqueue(null);
        _textAnswers.Enqueue(string.Empty);
        _textAnswers.Enqueue("riga");

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.True(result);
        ProjectModel project = _parameters.Projects["AppNew"];
        Assert.Equal(string.Empty, project.ProjectGroupName);
        Assert.Equal("AppNew", project.DevDatabaseParameters!.DatabaseName);
    }

    [Fact]
    public async Task RunBody_WhenNotConfirmed_CreatesNothingAndDoesNotAskName()
    {
        // Arrange
        _boolAnswers.Enqueue(false);

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.False(result);
        Assert.Empty(_textPrompts);
        Assert.Empty(_parameters.Projects);
        VerifyNotSaved();
    }

    [Fact]
    public async Task RunBody_WhenProjectNameIsEmptyOrTaken_AsksAgain()
    {
        // Arrange
        _parameters.Projects["AppOld"] = new ProjectModel();
        _boolAnswers.Enqueue(true);
        _textAnswers.Enqueue(" ");
        _textAnswers.Enqueue(null);
        _textAnswers.Enqueue("appold");
        _textAnswers.Enqueue("AppNew");
        _textAnswers.Enqueue("G");
        _textAnswers.Enqueue("D");
        _textAnswers.Enqueue("S");

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.True(result);
        Assert.Equal(["AppOld", "AppNew"], _parameters.Projects.Keys);
        string console = _consoleOutput.ToString();
        Assert.Contains("Project name is empty", console, StringComparison.Ordinal);
        Assert.Contains("Project with name appold already exists", console, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunBody_WhenReplacementRepeatsKey_ReturnsFalseWithoutProject()
    {
        // Arrange
        _parameters.ProjectModelTemplates[TemplateName].ServerInfos["riga|Prod"] =
            new ServerInfoModel { ServerName = "riga", EnvironmentName = "Prod" };
        _boolAnswers.Enqueue(true);
        _textAnswers.Enqueue("AppNew");
        _textAnswers.Enqueue("G");
        _textAnswers.Enqueue("D");
        _textAnswers.Enqueue("riga");

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.False(result);
        Assert.Empty(_parameters.Projects);
        Assert.Contains("Project AppNew is not created: ServerInfos.riga|Prod is repeated after the replacement",
            _consoleOutput.ToString(), StringComparison.Ordinal);
        VerifyNotSaved();
    }

    [Fact]
    public async Task RunBody_WhenTemplateIsMissing_ReturnsFalseWithoutQuestions()
    {
        // Arrange
        var sut = new CreateProjectFromTemplateCliMenuCommand(_parametersManager.Object, "Missing", InputText,
            InputBool);

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(sut);

        // Assert
        Assert.False(result);
        Assert.Empty(_boolPrompts);
        Assert.Contains("Project template Missing does not found", _consoleOutput.ToString(), StringComparison.Ordinal);
        VerifyNotSaved();
    }

    private CreateProjectFromTemplateCliMenuCommand CreateSut()
    {
        return new CreateProjectFromTemplateCliMenuCommand(_parametersManager.Object, TemplateName, InputText,
            InputBool);
    }

    private string? InputText(string fieldName, string? defaultValue)
    {
        _textPrompts.Add((fieldName, defaultValue));
        return _textAnswers.Dequeue();
    }

    private bool InputBool(string fieldName, bool defaultValue)
    {
        Assert.False(defaultValue);
        _boolPrompts.Add(fieldName);
        return _boolAnswers.Dequeue();
    }

    private void VerifyNotSaved()
    {
        _parametersManager.Verify(
            x => x.Save(It.IsAny<IParameters>(), It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>()), Times.Never);
    }
}
