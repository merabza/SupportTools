using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using LibGitData.Models;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.CliMenuCommands;

[Collection(ConsoleCaptureCollection.Name)]
public sealed class CreateGitIgnoreCliMenuCommandTests : IDisposable
{
    private const string ProjectName = "TestProject";
    private const string GitProjectName = "MyGit";
    private const string PatternName = "CSharp";

    //mixed line endings, non-ASCII text and no trailing newline: the created file must be a byte-exact copy
    private static readonly byte[] TemplateContent = [.. "bin/\r\nobj/\n# ქართული\n*.user"u8];
    private static readonly byte[] OldContent = [.. "old\n"u8];

    private readonly Queue<bool> _boolAnswers = new();
    private readonly List<(string FieldName, bool DefaultValue)> _boolPrompts = [];
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly string _gitFolder;
    private readonly string _gitIgnoreFileName;
    private readonly TextWriter _originalConsoleOutput;
    private readonly SupportToolsParameters _parameters;
    private readonly Mock<IParametersManager> _parametersManager = new();
    private readonly string _rootFolder;
    private readonly string _templateFileName;

    public CreateGitIgnoreCliMenuCommandTests()
    {
        _rootFolder = Directory.CreateTempSubdirectory("SupportToolsTests_").FullName;
        string gitsFolder = Path.Combine(_rootFolder, "gits");
        string templatesFolder = Path.Combine(_rootFolder, "templates");
        _gitFolder = Path.Combine(gitsFolder, GitProjectName);
        _gitIgnoreFileName = Path.Combine(_gitFolder, ".gitignore");
        _templateFileName = Path.Combine(templatesFolder, $"{PatternName}.gitignore");
        Directory.CreateDirectory(_gitFolder);
        Directory.CreateDirectory(templatesFolder);
        File.WriteAllBytes(_templateFileName, TemplateContent);

        _parameters = new SupportToolsParameters
        {
            FolderForGitignoreFiles = templatesFolder,
            GitIgnorePatterns = { PatternName },
            Projects =
            {
                [ProjectName] = new ProjectModel
                {
                    ProjectFolderName = gitsFolder, GitProjectNames = { GitProjectName }
                }
            },
            Gits =
            {
                [GitProjectName] = new GitDataModel
                {
                    GitProjectAddress = "MyGitRemoteAddress",
                    GitProjectFolderName = GitProjectName,
                    GitIgnorePatternName = PatternName
                }
            }
        };
        _parametersManager.SetupGet(x => x.Parameters).Returns(_parameters);

        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        Directory.Delete(_rootFolder, true);
    }

    [Fact]
    public void Constructor_WhenCreated_SetsMenuNameAndReloadsMenuAfterRun()
    {
        // Act
        var sut = new CreateGitIgnoreCliMenuCommand(new Mock<ILogger>().Object, _parametersManager.Object, ProjectName,
            GitProjectName);

        // Assert
        Assert.Equal("Create .gitignore", sut.Name);
        Assert.Equal(EMenuAction.Reload, sut.MenuActionOnBodySuccess);
    }

    [Fact]
    public async Task RunBody_WhenFileIsMissing_CreatesItFromTemplateWithoutAsking()
    {
        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.True(result);
        Assert.Equal(TemplateContent, await File.ReadAllBytesAsync(_gitIgnoreFileName));
        Assert.Empty(_boolPrompts);
        _parametersManager.VerifyGet(x => x.Parameters);
        _parametersManager.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RunBody_WhenFileCreated_ReportsFileAndTemplate()
    {
        // Act
        await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.Contains($"{_gitIgnoreFileName} created from template {PatternName}", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task PublicConstructor_WhenFileExists_AsksOverwriteOnConsoleWithNoAsDefault()
    {
        // Arrange
        await File.WriteAllBytesAsync(_gitIgnoreFileName, OldContent);
        var sut = new CreateGitIgnoreCliMenuCommand(new Mock<ILogger>().Object, _parametersManager.Object, ProjectName,
            GitProjectName);

        // Act
        //the test host has no console to read a key from, so the question is written and then ReadKey throws
        //(RunBody is synchronous, so the reflection call wraps the exception)
        var exception = await Assert.ThrowsAsync<TargetInvocationException>(() => CliMenuTestAccess.InvokeRunBody(sut));
        Assert.IsType<InvalidOperationException>(exception.InnerException);

        // Assert
        Assert.Contains($"File {_gitIgnoreFileName} exists, overwrite? (y/n)[n]", _consoleOutput.ToString(),
            StringComparison.Ordinal);
        Assert.Equal(OldContent, await File.ReadAllBytesAsync(_gitIgnoreFileName));
    }

    [Fact]
    public async Task RunBody_WhenFileExistsAndOverwriteConfirmed_OverwritesIt()
    {
        // Arrange
        await File.WriteAllBytesAsync(_gitIgnoreFileName, OldContent);
        _boolAnswers.Enqueue(true);

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.True(result);
        Assert.Equal(TemplateContent, await File.ReadAllBytesAsync(_gitIgnoreFileName));
        (string fieldName, bool defaultValue) = Assert.Single(_boolPrompts);
        Assert.Equal($"File {_gitIgnoreFileName} exists, overwrite?", fieldName);
        Assert.False(defaultValue);
    }

    [Fact]
    public async Task RunBody_WhenFileExistsAndOverwriteRefused_KeepsIt()
    {
        // Arrange
        await File.WriteAllBytesAsync(_gitIgnoreFileName, OldContent);
        _boolAnswers.Enqueue(false);

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.False(result);
        Assert.Equal(OldContent, await File.ReadAllBytesAsync(_gitIgnoreFileName));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task RunBody_WhenFolderForGitignoreFilesIsNotSpecified_ReturnsFalse(string? folder)
    {
        // Arrange
        _parameters.FolderForGitignoreFiles = folder;

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.False(result);
        Assert.False(File.Exists(_gitIgnoreFileName));
        Assert.Contains("FolderForGitignoreFiles is not specified", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunBody_WhenGitHasNoGitIgnorePatternName_ReturnsFalse()
    {
        // Arrange
        _parameters.Gits[GitProjectName].GitIgnorePatternName = null;

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.False(result);
        Assert.False(File.Exists(_gitIgnoreFileName));
        Assert.Contains($"GitIgnorePatternName is empty for Git Repo with key {GitProjectName}",
            _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunBody_WhenTemplateFileIsMissing_ReturnsFalse()
    {
        // Arrange
        File.Delete(_templateFileName);

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.False(result);
        Assert.False(File.Exists(_gitIgnoreFileName));
        Assert.Contains($".gitignore template file {_templateFileName} does not exist", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunBody_WhenGitFolderIsMissing_ReturnsFalseAndCreatesNothing()
    {
        // Arrange
        Directory.Delete(_gitFolder, true);

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.False(result);
        Assert.False(Directory.Exists(_gitFolder));
        Assert.Contains($"Git folder {_gitFolder} does not exist", _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    private CreateGitIgnoreCliMenuCommand CreateSut()
    {
        return new CreateGitIgnoreCliMenuCommand(new Mock<ILogger>().Object, _parametersManager.Object, ProjectName,
            GitProjectName, (fieldName, defaultValue) =>
            {
                _boolPrompts.Add((fieldName, defaultValue));
                return _boolAnswers.Dequeue();
            });
    }
}
