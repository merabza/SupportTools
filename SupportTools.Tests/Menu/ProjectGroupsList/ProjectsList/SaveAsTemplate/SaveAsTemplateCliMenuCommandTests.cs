using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.LibDataInput;
using Moq;
using Newtonsoft.Json;
using ParametersManagement.LibParameters;
using SupportTools.Menu;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.ExportProject;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.SaveAsTemplate;
using SupportTools.Tests.Registry.Mappers;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Menu.ProjectGroupsList.ProjectsList.SaveAsTemplate;

[Collection(ConsoleCaptureCollection.Name)]
public sealed class SaveAsTemplateCliMenuCommandTests : IDisposable
{
    private const string ProjectName = ProjectTestData.Name;

    private readonly Queue<bool> _boolAnswers = new();
    private readonly List<string> _boolPrompts = [];
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly TextWriter _originalConsoleOutput;
    private readonly SupportToolsParameters _parameters = new();
    private readonly Mock<IParametersManager> _parametersManager = new();
    private readonly Queue<string?> _textAnswers = new();
    private readonly List<(string FieldName, string? DefaultValue)> _textPrompts = [];

    public SaveAsTemplateCliMenuCommandTests()
    {
        _parameters.Projects[ProjectName] = ProjectTestData.NewProject();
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
        var sut = new SaveAsTemplateCliMenuCommand(_parametersManager.Object, ProjectName);

        // Assert
        Assert.Equal("Save as Template", sut.Name);
        Assert.Equal(EMenuAction.Reload, sut.MenuActionOnBodySuccess);
        Assert.Equal(EMenuAction.Reload, sut.MenuActionOnBodyFail);
        Assert.Equal(ProjectName, sut.ParentMenuName);
    }

    [Fact]
    public void FactoryStrategy_CreatesTheCommandOfTheCurrentProject()
    {
        // Arrange
        var strategy = new SaveAsTemplateCliMenuCommandFactoryStrategy(
            new SupportToolsMenuParameters { ProjectName = ProjectName }, _parametersManager.Object);

        // Act
        CliMenuCommand command = strategy.CreateMenuCommand();

        // Assert
        Assert.IsType<SaveAsTemplateCliMenuCommand>(command);
        Assert.Equal(ProjectName, command.ParentMenuName);
    }

    //the public constructor asks on the console: the confirmation defaults to No, and the name defaults to the
    //project name (the test host has no console keys, so the name prompt throws after it is written)
    [Fact]
    public async Task PublicConstructor_WhenRun_AsksOnTheConsoleWithTheDefaults()
    {
        // Arrange
        var sut = new SaveAsTemplateCliMenuCommand(_parametersManager.Object, ProjectName);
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
        Assert.Contains($"Are you sure you want to create a new template from project {ProjectName}? (y/n)[n]", console,
            StringComparison.Ordinal);
        Assert.Contains($"Enter New Template Name [{ProjectName}]: ", console, StringComparison.Ordinal);
        Assert.Empty(_parameters.ProjectModelTemplates);
    }

    [Fact]
    public void ProjectSubMenu_ListsSaveAsTemplateRightAfterExportProject()
    {
        // Act
        List<string> names = MenuData.ProjectSubMenuCommandFactoryStrategyNames;

        // Assert
        Assert.Equal(names.IndexOf(nameof(ExportProjectCliMenuCommandFactoryStrategy)) + 1,
            names.IndexOf(nameof(SaveAsTemplateCliMenuCommandFactoryStrategy)));
    }

    [Fact]
    public async Task RunBody_WhenConfirmed_CopiesWholeProjectIntoNewTemplateAndSavesRoot()
    {
        // Arrange
        _boolAnswers.Enqueue(true);
        _textAnswers.Enqueue(" MyTemplate ");

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.True(result);
        Assert.Equal([$"Are you sure you want to create a new template from project {ProjectName}?"], _boolPrompts);
        Assert.Equal([("New Template Name", (string?)ProjectName)], _textPrompts);
        ProjectModel template = Assert.Contains("MyTemplate", _parameters.ProjectModelTemplates);
        ProjectModel project = _parameters.Projects[ProjectName];
        Assert.NotSame(project, template);
        Assert.Equal(JsonConvert.SerializeObject(project), JsonConvert.SerializeObject(template));
        Assert.Equal(2, template.ServerInfos.Count);
        _parametersManager.Verify(
            x => x.Save(_parameters, $"Project template MyTemplate created from project {ProjectName}", null,
                It.IsAny<CancellationToken>()), Times.Once);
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
        Assert.Empty(_parameters.ProjectModelTemplates);
        VerifyNotSaved();
    }

    [Fact]
    public async Task RunBody_WhenNameIsEmptyOrTaken_AsksAgain()
    {
        // Arrange
        _parameters.ProjectModelTemplates["Existing"] = new ProjectModel();
        _boolAnswers.Enqueue(true);
        _textAnswers.Enqueue("   ");
        _textAnswers.Enqueue(null);
        _textAnswers.Enqueue("EXISTING");
        _textAnswers.Enqueue("NewOne");

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.True(result);
        Assert.Equal(4, _textPrompts.Count);
        Assert.Equal(["Existing", "NewOne"], _parameters.ProjectModelTemplates.Keys);
        string console = _consoleOutput.ToString();
        Assert.Contains("Template name is empty", console, StringComparison.Ordinal);
        Assert.Contains("Template with name EXISTING already exists", console, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunBody_WhenProjectIsMissing_ReturnsFalseWithoutQuestions()
    {
        // Arrange
        var sut = new SaveAsTemplateCliMenuCommand(_parametersManager.Object, "Missing", InputText, InputBool);

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(sut);

        // Assert
        Assert.False(result);
        Assert.Empty(_boolPrompts);
        Assert.Contains("Project Missing does not found", _consoleOutput.ToString(), StringComparison.Ordinal);
        VerifyNotSaved();
    }

    private SaveAsTemplateCliMenuCommand CreateSut()
    {
        return new SaveAsTemplateCliMenuCommand(_parametersManager.Object, ProjectName, InputText, InputBool);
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
