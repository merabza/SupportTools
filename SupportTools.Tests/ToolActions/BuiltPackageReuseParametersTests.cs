using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LibAppInstallWork.BuiltPackages;
using LibGitData.Models;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.ToolActions;

//GetGitsFolder writes an error line, so the console is captured
[Collection(ConsoleCaptureCollection.Name)]
public sealed class BuiltPackageReuseParametersTests : IDisposable
{
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly TextWriter _originalConsoleOutput;

    public BuiltPackageReuseParametersTests()
    {
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
    }

    private const string ProjectName = "App";
    private const string ProjectFolder = @"D:\Work\App";

    [Fact]
    public void Create_WhenCalled_TakesTheServersWithTheSameRuntimeAndSpaEnvMode()
    {
        // Arrange
        SupportToolsParameters parameters = CreateParameters(
            ("own", new ServerInfoModel { ServerName = "Srv", EnvironmentName = "Prod", SpaEnvMode = " " }),
            ("sameNoMode", new ServerInfoModel { ServerName = "Linux2", EnvironmentName = "Test" }),
            ("otherMode", new ServerInfoModel { ServerName = "Linux2", EnvironmentName = "Dev", SpaEnvMode = "dev" }),
            ("otherRuntime", new ServerInfoModel { ServerName = "Win", EnvironmentName = "Prod" }),
            ("unknownServer", new ServerInfoModel { ServerName = "Gone", EnvironmentName = "Prod" }),
            ("noEnvironment", new ServerInfoModel { ServerName = "Linux2" }));
        ProjectModel project = parameters.Projects[ProjectName];

        // Act
        var result = BuiltPackageReuseParameters.Create(parameters, ProjectName, project, project.ServerInfos["own"],
            "linux-x64", LibGitData.Models.GitProjects.Create(null, parameters.GitProjects));

        // Assert
        Assert.Equal(["Srv-Prod", "Linux2-Test"], result.ServerEnvironmentPrefixes);
    }

    [Fact]
    public void Create_WhenCalled_ListsTheFolderOfEveryGitOfTheProject()
    {
        // Arrange
        SupportToolsParameters parameters = CreateParameters();
        ProjectModel project = parameters.Projects[ProjectName];

        // Act
        var result = BuiltPackageReuseParameters.Create(parameters, ProjectName, project, new ServerInfoModel(),
            "linux-x64", LibGitData.Models.GitProjects.Create(null, parameters.GitProjects));

        // Assert
        Assert.Null(result.GitFoldersError);
        Assert.Equal([Path.Combine(ProjectFolder, "App"), Path.Combine(ProjectFolder, "Lib")], result.GitFolders);
        Assert.Equal(@"C:\git\git.exe", result.GitExecutablePath);
    }

    [Fact]
    public void Create_WhenTheSpaRecordIsMissing_GivesAnError()
    {
        // Arrange
        SupportToolsParameters parameters = CreateParameters();
        ProjectModel project = parameters.Projects[ProjectName];
        project.SpaProjectName = "AppFront";
        project.GitProjectNames.Add("Front");

        // Act
        var result = BuiltPackageReuseParameters.Create(parameters, ProjectName, project, new ServerInfoModel(),
            "linux-x64", LibGitData.Models.GitProjects.Create(null, parameters.GitProjects));

        // Assert
        Assert.Equal("GitProjects has no AppFront, the folder of git Front is not known", result.GitFoldersError);
        Assert.Empty(result.GitFolders);
    }

    [Fact]
    public void Create_WhenTheSpaRecordExists_PutsTheFrontGitInsideTheSpaFolder()
    {
        // Arrange
        SupportToolsParameters parameters = CreateParameters();
        parameters.GitProjects["AppFront"] = new GitProjectDataModel
        {
            GitName = "App", ProjectRelativePath = @"App\AppFront", ProjectFileName = "AppFront.esproj"
        };
        ProjectModel project = parameters.Projects[ProjectName];
        project.SpaProjectName = "AppFront";
        project.GitProjectNames.Add("Front");

        // Act
        var result = BuiltPackageReuseParameters.Create(parameters, ProjectName, project, new ServerInfoModel(),
            "linux-x64", LibGitData.Models.GitProjects.Create(null, parameters.GitProjects));

        // Assert
        Assert.Null(result.GitFoldersError);
        Assert.Equal(Path.Combine(ProjectFolder, @"App\AppFront", "src"), result.GitFolders[2]);
    }

    [Fact]
    public void Create_WhenAGitIsNotInTheGitsList_GivesAnError()
    {
        // Arrange
        SupportToolsParameters parameters = CreateParameters();
        ProjectModel project = parameters.Projects[ProjectName];
        project.GitProjectNames.Add("Unknown");

        // Act
        var result = BuiltPackageReuseParameters.Create(parameters, ProjectName, project, new ServerInfoModel(),
            "linux-x64", LibGitData.Models.GitProjects.Create(null, parameters.GitProjects));

        // Assert
        Assert.Equal("git Unknown has no folder name", result.GitFoldersError);
    }

    [Fact]
    public void Create_WhenTheProjectHasNoFolder_GivesAnError()
    {
        // Arrange
        SupportToolsParameters parameters = CreateParameters();
        var project = new ProjectModel { GitProjectNames = ["App"] };
        parameters.Projects[ProjectName] = project;

        // Act
        BuiltPackageReuseParameters result = BuiltPackageReuseParameters.Create(parameters, ProjectName, project,
            new ServerInfoModel(), "linux-x64", LibGitData.Models.GitProjects.Create(null, parameters.GitProjects));

        // Assert
        Assert.Equal("the gits folder of the project is not known", result.GitFoldersError);
    }

    [Fact]
    public void Create_WhenTheProjectHasNoGits_GivesAnError()
    {
        // Arrange
        SupportToolsParameters parameters = CreateParameters();
        var project = new ProjectModel { ProjectFolderName = ProjectFolder };
        parameters.Projects[ProjectName] = project;

        // Act
        BuiltPackageReuseParameters result = BuiltPackageReuseParameters.Create(parameters, ProjectName, project,
            new ServerInfoModel(), "linux-x64", LibGitData.Models.GitProjects.Create(null, parameters.GitProjects));

        // Assert
        Assert.Equal("the project has no gits", result.GitFoldersError);
    }

    private static SupportToolsParameters CreateParameters(
        params (string Key, ServerInfoModel ServerInfo)[] serverInfos)
    {
        var project = new ProjectModel { ProjectFolderName = ProjectFolder, GitProjectNames = ["App", "Lib", "App"] };
        foreach ((string key, ServerInfoModel serverInfo) in serverInfos)
        {
            project.ServerInfos[key] = serverInfo;
        }

        return new SupportToolsParameters
        {
            GitExecutablePath = @"C:\git\git.exe",
            Projects = new Dictionary<string, ProjectModel> { [ProjectName] = project },
            Servers = new Dictionary<string, ServerDataModel>
            {
                ["Srv"] = new() { Runtime = "linux-x64" },
                ["Linux2"] = new() { Runtime = "LINUX-X64" },
                ["Win"] = new() { Runtime = "win-x64" }
            },
            Gits = new Dictionary<string, GitDataModel>
            {
                ["App"] = new() { GitProjectFolderName = "App" },
                ["Lib"] = new() { GitProjectFolderName = "Lib" },
                ["Front"] = new()
                {
                    GitProjectFolderName = $@"{GitDataModel.SpaProjectFolderRelativePathName}\src"
                }
            }
        };
    }
}
