using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportToolsData;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.CliMenuCommands;

[Collection(ConsoleCaptureCollection.Name)]
public sealed class NewGitCliMenuCommandTests : IDisposable
{
    private const string RecordName = "AppFake";

    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly TextWriter _originalConsoleOutput;
    private readonly SupportToolsParameters _parameters = new();
    private readonly Mock<IParametersManager> _parametersManager = new();

    public NewGitCliMenuCommandTests()
    {
        _parameters.Projects[RecordName] = new ProjectModel { GitProjectNames = ["SystemTools"] };
        _parameters.ProjectModelTemplates[RecordName] = new ProjectModel { GitProjectNames = ["SystemTools"] };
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
    public void PublicConstructors_NameTheCommandAndReloadTheMenu()
    {
        // Act
        var forProject = new NewGitCliMenuCommand(new Mock<ILogger>().Object, new Mock<IHttpClientFactory>().Object,
            _parametersManager.Object, RecordName);
        var forTemplate = new NewGitCliMenuCommand(new Mock<ILogger>().Object, new Mock<IHttpClientFactory>().Object,
            _parametersManager.Object, RecordName, EProjectRecordKind.Template);

        // Assert
        Assert.Equal("Add Git Project", forProject.Name);
        Assert.Equal(EMenuAction.Reload, forProject.MenuActionOnBodySuccess);
        Assert.Equal("Add Git Project", forTemplate.Name);
    }

    [Theory]
    [InlineData(EProjectRecordKind.Project)]
    [InlineData(EProjectRecordKind.Template)]
    public async Task RunBody_WhenNameIsNew_AddsTheGitToTheRecordOfItsKindOnlyAndSaves(EProjectRecordKind kind)
    {
        // Arrange
        CancellationToken askedToken = default;
        using var cancellation = new CancellationTokenSource();
        NewGitCliMenuCommand sut = CreateSut(kind, ct =>
        {
            askedToken = ct;
            return ValueTask.FromResult<string?>("AppFakeGit");
        });

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(sut, cancellation.Token);

        // Assert
        Assert.True(result);
        Assert.Contains("Add new Git started", _consoleOutput.ToString(), StringComparison.Ordinal);
        Assert.Equal(cancellation.Token, askedToken);
        Assert.Equal(["SystemTools", "AppFakeGit"], _parameters.GetProjectRecord(RecordName, kind)!.GitProjectNames);
        EProjectRecordKind other = kind == EProjectRecordKind.Project
            ? EProjectRecordKind.Template
            : EProjectRecordKind.Project;
        Assert.Equal(["SystemTools"], _parameters.GetProjectRecord(RecordName, other)!.GitProjectNames);
        _parametersManager.Verify(x => x.Save(_parameters, "Add Git Project Finished", null, cancellation.Token),
            Times.Once);
    }

    //the public constructor asks for the name in the list of gits on the console, which the test host cannot draw
    [Fact]
    public async Task PublicConstructor_WhenRun_AsksForTheGitNameOnTheConsole()
    {
        // Arrange
        var sut = new NewGitCliMenuCommand(new Mock<ILogger>().Object, new Mock<IHttpClientFactory>().Object,
            _parametersManager.Object, RecordName, EProjectRecordKind.Template);

        // Act
        await Assert.ThrowsAnyAsync<Exception>(() => CliMenuTestAccess.InvokeRunBody(sut));

        // Assert
        Assert.Contains("Git Name", _consoleOutput.ToString(), StringComparison.Ordinal);
        Assert.Equal(["SystemTools"], _parameters.ProjectModelTemplates[RecordName].GitProjectNames);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public async Task RunBody_WhenNameIsEmpty_ReturnsFalseWithoutSaving(string? name)
    {
        // Arrange
        NewGitCliMenuCommand sut = CreateSut(EProjectRecordKind.Template, _ => ValueTask.FromResult(name));

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(sut);

        // Assert
        Assert.False(result);
        Assert.Contains("Name is empty", _consoleOutput.ToString(), StringComparison.Ordinal);
        VerifyNotSaved();
    }

    [Fact]
    public async Task RunBody_WhenRecordIsMissing_ReturnsFalseWithoutSaving()
    {
        // Arrange
        _parameters.ProjectModelTemplates.Clear();
        NewGitCliMenuCommand sut = CreateSut(EProjectRecordKind.Template,
            _ => ValueTask.FromResult<string?>("AppFakeGit"));

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(sut);

        // Assert
        Assert.False(result);
        Assert.Contains($"project with name {RecordName} does not exists", _consoleOutput.ToString(),
            StringComparison.Ordinal);
        VerifyNotSaved();
    }

    [Fact]
    public async Task RunBody_WhenGitIsAlreadyInTheRecord_ReturnsFalseWithoutSaving()
    {
        // Arrange
        NewGitCliMenuCommand sut = CreateSut(EProjectRecordKind.Template,
            _ => ValueTask.FromResult<string?>("SystemTools"));

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(sut);

        // Assert
        Assert.False(result);
        Assert.Equal(["SystemTools"], _parameters.ProjectModelTemplates[RecordName].GitProjectNames);
        Assert.Contains("Git Project with Name SystemTools in project AppFake is already exists",
            _consoleOutput.ToString(), StringComparison.Ordinal);
        VerifyNotSaved();
    }

    private NewGitCliMenuCommand CreateSut(EProjectRecordKind kind,
        Func<CancellationToken, ValueTask<string?>> inputGitName)
    {
        return new NewGitCliMenuCommand(new Mock<ILogger>().Object, _parametersManager.Object, RecordName, kind,
            inputGitName);
    }

    private void VerifyNotSaved()
    {
        _parametersManager.Verify(
            x => x.Save(It.IsAny<IParameters>(), It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>()), Times.Never);
    }
}
