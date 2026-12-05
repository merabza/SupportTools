using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LibGitWork;
using LibGitWork.Models;
using LibGitWork.ToolActions;
using LibGitWork.ToolCommandParameters;
using Xunit;

namespace SupportTools.Tests.ToolActions;

//the first phase of the V2 sync of one folder, with the real git over a throwaway bare remote. It writes to the console
[Collection(ConsoleCaptureCollection.Name)]
public sealed class GitSyncToolActionTests : IDisposable
{
    private const string GitFolderName = "RepoA";

    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly string _gitsFolder;
    private readonly TextWriter _originalConsoleOutput;
    private readonly string _remote;
    private readonly string _tempFolder = Directory.CreateTempSubdirectory("SupportToolsTests_").FullName;

    public GitSyncToolActionTests()
    {
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
        _remote = GitTestRepositories.CreateRemote(_tempFolder, GitFolderName,
            new Dictionary<string, string> { ["Readme.txt"] = "RepoA", [".gitignore"] = "bin/" });
        _gitsFolder = Path.Combine(_tempFolder, "Project");
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        GitTestRepositories.DeleteFolder(_tempFolder);
    }

    //the pull of the previous sync stopped on a conflict (2026-12-05, AppCliTools): add . and commit would push the
    //conflict markers, so the first phase stops, names the file and stages nothing
    [Fact]
    public void RunActionPhase1_WhenAMergeStoppedOnAConflict_StopsWithoutStaging()
    {
        // Arrange
        string folder = Clone(Path.Combine(_gitsFolder, GitFolderName));
        GitTestRepositories.StopPullOnConflict(folder, Clone(Path.Combine(_tempFolder, "Other")), "Readme.txt",
            false);
        File.WriteAllText(Path.Combine(folder, "New.txt"), "new");
        GitSyncToolAction sut = CreateSut();

        // Act
        bool result = sut.RunActionPhase1();

        // Assert
        Assert.False(result);
        Assert.Equal(EFirstPhaseResult.FinishedWithErrors, sut.Phase1Result);
        Assert.Contains(
            $"{folder} has an unfinished merge (conflicts in Readme.txt): resolve the merge by hand (fix the files, git add, git commit, or git merge --abort) and sync again",
            _consoleOutput.ToString(), StringComparison.Ordinal);
        Assert.Equal("UU Readme.txt\n?? New.txt",
            GitTestRepositories.RunGit("-C", folder, "status", "--porcelain").ReplaceLineEndings("\n"));
    }

    [Fact]
    public void RunActionPhase1_WhenThereIsANewFile_StagesItForTheCommit()
    {
        // Arrange
        string folder = Clone(Path.Combine(_gitsFolder, GitFolderName));
        File.WriteAllText(Path.Combine(folder, "New.txt"), "new");
        GitSyncToolAction sut = CreateSut();

        // Act
        bool result = sut.RunActionPhase1();

        // Assert
        Assert.True(result);
        Assert.Equal(EFirstPhaseResult.NeedCommit, sut.Phase1Result);
        Assert.Equal("A  New.txt", GitTestRepositories.RunGit("-C", folder, "status", "--porcelain"));
    }

    private GitSyncToolAction CreateSut()
    {
        var gitData = new GitData
        {
            GitProjectName = GitFolderName,
            GitProjectAddress = _remote,
            GitProjectFolderName = GitFolderName,
            GitIgnorePatternName = "CSharp"
        };
        return new GitSyncToolAction(null, new GitSyncParameters(gitData, _gitsFolder));
    }

    private string Clone(string folder)
    {
        GitTestRepositories.RunGit("clone", _remote, folder);
        GitTestRepositories.ConfigureRepository(folder);
        return folder;
    }
}
