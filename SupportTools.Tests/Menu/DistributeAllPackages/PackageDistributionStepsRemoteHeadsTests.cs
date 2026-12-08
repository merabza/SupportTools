using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using LibGitData.Models;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibApiClientParameters;
using ParametersManagement.LibParameters;
using SupportTools.Menu;
using SupportTools.Menu.DistributeAllPackages;
using SupportToolsData;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Menu.DistributeAllPackages;

//the real steps with the real git over a throwaway bare remote of package project Lib (no network, no
//SupportToolsServer): Lib's own folder {temp}\Packages\Lib\Lib and its copy next to consumer App
//({temp}\Projects\App\Lib). App's main repository has no project or props file, so the distribution changes nothing
//there and asks the package server nothing
[Collection(ConsoleCaptureCollection.Name)]
public sealed class PackageDistributionStepsRemoteHeadsTests : IDisposable
{
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly string _copyFolder;
    private readonly TextWriter _originalConsoleOutput;
    private readonly SupportToolsParameters _parameters = new();
    private readonly string _remote;
    private readonly PackageDistributionSteps _sut;
    private readonly string _tempFolder = Directory.CreateTempSubdirectory("SupportToolsTests_").FullName;

    public PackageDistributionStepsRemoteHeadsTests()
    {
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);

        _remote = GitTestRepositories.CreateRemote(_tempFolder, "Lib",
            new Dictionary<string, string>
            {
                [".gitignore"] = "bin/", [@"Lib.A\Lib.A.csproj"] = """<Project Sdk="Microsoft.NET.Sdk" />"""
            });
        string packageFolder = Path.Combine(_tempFolder, "Packages", "Lib");
        Clone(Path.Combine(packageFolder, "Lib"));
        string appFolder = Path.Combine(_tempFolder, "Projects", "App");
        Directory.CreateDirectory(Path.Combine(appFolder, "App"));
        _copyFolder = Path.Combine(appFolder, "Lib");
        Clone(_copyFolder);

        _parameters.LocalPackageManagerWebApiClientName = "LocalPackages";
        _parameters.ApiClients["LocalPackages"] = new ApiClientSettings { Server = "http://127.0.0.1:0/" };
        _parameters.Gits["Lib"] = new GitDataModel
        {
            GitProjectAddress = _remote, GitProjectFolderName = "Lib", GitIgnorePatternName = "CSharp"
        };
        _parameters.Gits["App"] = new GitDataModel
        {
            GitProjectAddress = "git@github.com:x/App.git",
            GitProjectFolderName = "App",
            GitIgnorePatternName = "CSharp"
        };
        _parameters.Projects["Lib"] = new ProjectModel
        {
            ProjectType = EProjectType.IsPackage,
            UseLocalPackages = true,
            ProjectFolderName = packageFolder,
            GitProjectNames = ["Lib"]
        };
        _parameters.Projects["App"] = new ProjectModel
        {
            UseLocalPackages = true, ProjectFolderName = appFolder, GitProjectNames = ["App", "Lib"]
        };
        var parametersManager = new Mock<IParametersManager>();
        parametersManager.SetupGet(x => x.Parameters).Returns(_parameters);
        _sut = new PackageDistributionSteps(new Mock<ILogger>().Object, "SupportTools",
            new Mock<IHttpClientFactory>().Object, parametersManager.Object, new SupportToolsMenuParameters());
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        GitTestRepositories.DeleteFolder(_tempFolder);
    }

    //the sync of Lib ends at the commit both folders have; another computer pushes afterwards. That commit is not
    //in this run's packages of Lib, and the copy is compared with the head of the run's sync: it is not fetched
    [Fact]
    public async Task DistributePackagesToProject_AfterTheSyncOfThePackage_ComparesTheCopyWithTheHeadOfThatSync()
    {
        // Arrange
        string syncedCommit = Head(_copyFolder);
        Assert.True(await _sut.SyncProjectGits("Lib", "Message", CancellationToken.None));
        PushFromAnotherComputer();

        // Act
        bool result = await _sut.DistributePackagesToProject("App", ["Lib"], CancellationToken.None);

        // Assert
        Assert.True(result);
        Assert.Equal(syncedCommit, Head(_copyFolder));
        Assert.Contains(
            "Checked 1 package repository copies of App: 1 without a request to the git server, 0 fetched, 0 pulled, 0 with local changes, 0 failed",
            _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    //the sync of Lib pushes a commit of its own folder: the copy, which does not have it yet, takes it
    [Fact]
    public async Task DistributePackagesToProject_AfterTheSyncOfThePackagePushed_PullsTheCopy()
    {
        // Arrange
        string packageMainFolder = Path.Combine(_tempFolder, "Packages", "Lib", "Lib");
        await File.WriteAllTextAsync(Path.Combine(packageMainFolder, "New.txt"), "new");
        Assert.True(await _sut.SyncProjectGits("Lib", "Message", CancellationToken.None));
        string pushedCommit = Head(packageMainFolder);

        // Act
        bool result = await _sut.DistributePackagesToProject("App", ["Lib"], CancellationToken.None);

        // Assert
        Assert.True(result);
        Assert.Equal(pushedCommit, Head(_copyFolder));
        Assert.Equal(pushedCommit, GitTestRepositories.RunGit("-C", _remote, "rev-parse", "main"));
        Assert.Contains(
            "Checked 1 package repository copies of App: 0 without a request to the git server, 1 fetched, 1 pulled, 0 with local changes, 0 failed",
            _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    //the sync of a package project clones its gits also when the project is not on this computer yet, like V2
    [Fact]
    public async Task SyncProjectGits_WhenThePackageProjectIsNotHereYet_ClonesIt()
    {
        // Arrange
        string packageFolder = Path.Combine(_tempFolder, "Packages", "Lib");
        GitTestRepositories.DeleteFolder(packageFolder);

        // Act
        bool result = await _sut.SyncProjectGits("Lib", "Message", CancellationToken.None);

        // Assert
        Assert.True(result);
        Assert.Equal(GitTestRepositories.RunGit("-C", _remote, "rev-parse", "main"),
            Head(Path.Combine(packageFolder, "Lib")));
    }

    private void Clone(string folder)
    {
        GitTestRepositories.RunGit("clone", _remote, folder);
        GitTestRepositories.ConfigureRepository(folder);
    }

    private void PushFromAnotherComputer()
    {
        string other = Path.Combine(_tempFolder, "OtherComputer", "Lib");
        Clone(other);
        GitTestRepositories.CommitChange(other, "Other.txt", "other");
        GitTestRepositories.RunGit("-C", other, "push");
    }

    private static string Head(string repository)
    {
        return GitTestRepositories.RunGit("-C", repository, "rev-parse", "HEAD");
    }
}
