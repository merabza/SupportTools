using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.LibDataInput;
using Moq;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportToolsData;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.CliMenuCommands;

[Collection(ConsoleCaptureCollection.Name)]
public sealed class DeleteGitProjectCliMenuCommandTests : IDisposable
{
    private const string RecordName = "AppFake";

    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly TextWriter _originalConsoleOutput;
    private readonly SupportToolsParameters _parameters = new();
    private readonly Mock<IParametersManager> _parametersManager = new();

    public DeleteGitProjectCliMenuCommandTests()
    {
        _parameters.Projects[RecordName] = new ProjectModel { GitProjectNames = ["AppFake", "SystemTools"] };
        _parameters.ProjectModelTemplates[RecordName] =
            new ProjectModel { GitProjectNames = ["AppFake", "SystemTools"] };
        _parametersManager.SetupGet(x => x.Parameters).Returns(_parameters);
        _parametersManager.Setup(x => x.Save(It.IsAny<IParameters>(), It.IsAny<string>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Inputer.AnswerYesToAll = false;
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
    }

    [Fact]
    public void Constructors_NameTheCommandAndGoUpAfterTheDelete()
    {
        // Act
        var forProject = new DeleteGitProjectCliMenuCommand(_parametersManager.Object, RecordName, "AppFake");
        var forTemplate = new DeleteGitProjectCliMenuCommand(_parametersManager.Object, RecordName, "AppFake",
            EProjectRecordKind.Template);

        // Assert
        Assert.Equal("Delete Git Project", forProject.Name);
        Assert.Equal(EMenuAction.LevelUp, forProject.MenuActionOnBodySuccess);
        Assert.Equal(EMenuAction.Reload, forProject.MenuActionOnBodyFail);
        Assert.Equal("AppFake", forProject.ParentMenuName);
        Assert.Equal("Delete Git Project", forTemplate.Name);
    }

    [Theory]
    [InlineData(EProjectRecordKind.Project)]
    [InlineData(EProjectRecordKind.Template)]
    public async Task RunBody_WhenConfirmed_RemovesTheGitFromTheRecordOfItsKindOnlyAndSaves(EProjectRecordKind kind)
    {
        // Arrange
        var sut = new DeleteGitProjectCliMenuCommand(_parametersManager.Object, RecordName, "AppFake", kind);
        Inputer.AnswerYesToAll = true;
        using var cancellation = new CancellationTokenSource();

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(sut, cancellation.Token);

        // Assert
        Assert.True(result);
        Assert.Equal(EMenuAction.LevelUp, sut.MenuAction);
        Assert.Equal(["SystemTools"], _parameters.GetProjectRecord(RecordName, kind)!.GitProjectNames);
        EProjectRecordKind other = kind == EProjectRecordKind.Project
            ? EProjectRecordKind.Template
            : EProjectRecordKind.Project;
        Assert.Equal(["AppFake", "SystemTools"], _parameters.GetProjectRecord(RecordName, other)!.GitProjectNames);
        Assert.Contains("This will Delete Git Project with Name AppFake, from this project. are you sure? (y/n)[n]: Y",
            _consoleOutput.ToString(), StringComparison.Ordinal);
        _parametersManager.Verify(
            x => x.Save(_parameters, "Git Project with Name AppFake in project AppFake is deleted.", null,
                cancellation.Token), Times.Once);
    }

    [Fact]
    public async Task RunBody_WhenNotConfirmed_AsksAndDeletesNothing()
    {
        // Arrange
        string? question = null;
        var sut = new DeleteGitProjectCliMenuCommand(_parametersManager.Object, RecordName, "AppFake",
            EProjectRecordKind.Template, q =>
            {
                question = q;
                return false;
            });

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(sut);

        // Assert
        Assert.False(result);
        Assert.Equal("This will Delete Git Project with Name AppFake, from this project. are you sure?", question);
        Assert.Equal(["AppFake", "SystemTools"], _parameters.ProjectModelTemplates[RecordName].GitProjectNames);
        Assert.NotEqual(EMenuAction.LevelUp, sut.MenuAction);
        VerifyNotSaved();
    }

    //the test host has no console keys: the question is written and then the input fails, so nothing is deleted
    [Fact]
    public async Task RunBody_WhenNotAnswered_DeletesNothing()
    {
        // Arrange
        var sut = new DeleteGitProjectCliMenuCommand(_parametersManager.Object, RecordName, "AppFake",
            EProjectRecordKind.Template);

        // Act
        await Assert.ThrowsAnyAsync<InvalidOperationException>(() => CliMenuTestAccess.InvokeRunBody(sut));

        // Assert
        Assert.Equal(["AppFake", "SystemTools"], _parameters.ProjectModelTemplates[RecordName].GitProjectNames);
        VerifyNotSaved();
    }

    [Theory]
    [InlineData("Missing", RecordName)]
    [InlineData("AppFake", "MissingRecord")]
    public async Task RunBody_WhenGitOrRecordIsMissing_ReturnsFalseWithoutAsking(string gitName, string recordName)
    {
        // Arrange
        var sut = new DeleteGitProjectCliMenuCommand(_parametersManager.Object, recordName, gitName,
            EProjectRecordKind.Template);

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(sut);

        // Assert
        Assert.False(result);
        string console = _consoleOutput.ToString();
        Assert.Contains($"Git Project with name {gitName} does not exists in project {recordName}", console,
            StringComparison.Ordinal);
        Assert.DoesNotContain("are you sure", console, StringComparison.Ordinal);
        VerifyNotSaved();
    }

    private void VerifyNotSaved()
    {
        _parametersManager.Verify(
            x => x.Save(It.IsAny<IParameters>(), It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<CancellationToken>()), Times.Never);
    }
}
