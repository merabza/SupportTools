using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LibGitData.Models;
using LibGitWork.SyncV3;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibApiClientParameters;
using ParametersManagement.LibParameters;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.PackageDistribution;
using SupportToolsData;
using SupportToolsData.Models;
using SystemTools.SharedKernel;
using Xunit;

namespace SupportTools.Tests.Menu.ProjectGroupsList.ProjectsList.PackageDistribution;

//runs the real git over a throwaway bare remote Lib (a local path, no network) of package project Lib. Consumer App
//(folder {temp}\Projects\App) has its main repository App and its copy of Lib. After the copy was cloned, another
//computer pushed project Lib.B to Lib, so the copy is behind, as a copy of a package git is behind after Distribute all
//packages pushed that git earlier in the same run. App has a project file only in the tests whose csproj changes are a
//fake, so no dotnet command runs
[Collection(ConsoleCaptureCollection.Name)]
public sealed class PackageDistributorTests : IDisposable
{
    private const string ApiClientName = "LocalPackages";
    private const string Server = "http://127.0.0.1:0/";

    private const string PackagesProps = """
                                         <Project>
                                           <ItemGroup>
                                             <PackageVersion Include="Lib.A" Version="1.0.0" />
                                             <PackageVersion Include="Lib.B" Version="1.0.1" />
                                           </ItemGroup>
                                         </Project>
                                         """;

    private readonly string _appFolder;
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly string _copyFolder;
    private readonly Mock<IHttpClientFactory> _httpClientFactory = new();
    private readonly string _initialCommit;
    private readonly string _mainRepoFolder;
    private readonly TextWriter _originalConsoleOutput;
    private readonly SupportToolsParameters _parameters = new();
    private readonly Mock<IParametersManager> _parametersManager = new();
    private readonly string _remote;
    private readonly RoutingHttpMessageHandler _server = new();
    private readonly string _tempFolder = Directory.CreateTempSubdirectory("SupportToolsTests_").FullName;

    public PackageDistributorTests()
    {
        _appFolder = Path.Combine(_tempFolder, "Projects", "App");
        _mainRepoFolder = Path.Combine(_appFolder, "App");
        Directory.CreateDirectory(_mainRepoFolder);
        File.WriteAllText(Path.Combine(_mainRepoFolder, "Directory.Packages.props"), PackagesProps);
        //a source file, which is no XML: only the project and props files of the repository may be read as XML
        File.WriteAllText(Path.Combine(_mainRepoFolder, "Program.cs"), "internal static class Program;");

        _parameters.LocalPackageManagerWebApiClientName = ApiClientName;
        _parameters.ApiClients[ApiClientName] = new ApiClientSettings { Server = Server };
        _parameters.Gits["App"] = new GitDataModel
        {
            GitProjectAddress = "git@github.com:x/App.git",
            GitProjectFolderName = "App",
            GitIgnorePatternName = "CSharp"
        };
        _parameters.Projects["App"] = new ProjectModel
        {
            ProjectFolderName = _appFolder, UseLocalPackages = true, GitProjectNames = ["App"]
        };
        _parametersManager.SetupGet(x => x.Parameters).Returns(_parameters);

        _remote = AddPackageGitBehindItsRemote("Lib");
        _copyFolder = Path.Combine(_appFolder, "Lib");
        _initialCommit = Head(_copyFolder);

        _server.Respond("GET /v3/index.json",
            """{"resources":[{"@id":"http://127.0.0.1:0/v3/package/","@type":"PackageBaseAddress/3.0.0"}]}""");
        _server.Respond("GET /v3/package/lib.a/index.json", """{"versions":["1.0.0","1.0.3"]}""");
        _server.Respond("GET /v3/package/lib.b/index.json", """{"versions":["1.0.1","1.0.2"]}""");
        _httpClientFactory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(_server, false));

        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        _server.Dispose();
        GitTestRepositories.DeleteFolder(_tempFolder);
    }

    //the copy is pulled before the package versions are raised: Lib.B, which only the pushed commit has, is a package of
    //Lib only in the pulled copy
    [Fact]
    public async Task DistributePackage_WhenTheCopyOfThePackageGitIsBehind_PullsItBeforeRaisingThePackageVersions()
    {
        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.True(result);
        Assert.Equal(Head(_remote), Head(_copyFolder));
        string packagesProps = ReadPackagesProps();
        Assert.Contains("""<PackageVersion Include="Lib.A" Version="1.0.3" />""", packagesProps,
            StringComparison.Ordinal);
        Assert.Contains("""<PackageVersion Include="Lib.B" Version="1.0.2" />""", packagesProps,
            StringComparison.Ordinal);
        Assert.DoesNotContain("[ERROR]", ConsoleText(), StringComparison.Ordinal);
        Assert.Contains($"Package repository {_copyFolder} was pulled for project App", ConsoleText(),
            StringComparison.Ordinal);
        Assert.Contains(
            "Checked 1 package repository copies of App: 0 without a request to the git server, 1 fetched, 1 pulled, 0 with local changes, 0 failed",
            ConsoleText(), StringComparison.Ordinal);
    }

    //the copy is at the head that the run already knows for Lib (its own sync of Lib ended there), so it is not
    //fetched: the commit of the other computer is not in the copy, and Lib.B is no package of Lib there
    [Fact]
    public async Task DistributePackage_WhenTheCopyIsAtTheKnownHead_LeavesItWithoutARequestToTheGitServer()
    {
        // Arrange
        var remoteHeads = new GitRemoteHeads();
        remoteHeads.Remember("Lib", new GitHead("main", _initialCommit));

        // Act
        bool result = await CreateSut(remoteHeads).DistributePackage("Lib");

        // Assert
        Assert.True(result);
        Assert.Equal(_initialCommit, Head(_copyFolder));
        Assert.Equal(_initialCommit, GitTestRepositories.RunGit("-C", _copyFolder, "rev-parse", "origin/main"));
        string packagesProps = ReadPackagesProps();
        Assert.Contains("""<PackageVersion Include="Lib.A" Version="1.0.3" />""", packagesProps,
            StringComparison.Ordinal);
        Assert.Contains("""<PackageVersion Include="Lib.B" Version="1.0.1" />""", packagesProps,
            StringComparison.Ordinal);
        Assert.Contains(
            "Checked 1 package repository copies of App: 1 without a request to the git server, 0 fetched, 0 pulled, 0 with local changes, 0 failed",
            ConsoleText(), StringComparison.Ordinal);
    }

    //the local changes belong to the user: the copy stays as it is and the distribution goes on with it
    [Fact]
    public async Task DistributePackage_WhenTheCopyHasLocalChanges_DoesNotPullItAndWarns()
    {
        // Arrange
        string localFile = Path.Combine(_copyFolder, "Local.txt");
        await File.WriteAllTextAsync(localFile, "local");

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.True(result);
        Assert.Equal(_initialCommit, Head(_copyFolder));
        Assert.True(File.Exists(localFile));
        Assert.Contains($"Package repository {_copyFolder} has local changes and was not pulled for project App",
            ConsoleText(), StringComparison.Ordinal);
        Assert.Contains("""<PackageVersion Include="Lib.B" Version="1.0.1" />""", ReadPackagesProps(),
            StringComparison.Ordinal);
    }

    //a copy with a commit of its own cannot be fast-forwarded: the consumer is skipped before its versions change
    [Fact]
    public async Task DistributePackage_WhenTheCopyCannotBeFastForwarded_SkipsTheConsumer()
    {
        // Arrange
        await File.WriteAllTextAsync(Path.Combine(_copyFolder, "Local.txt"), "local");
        GitTestRepositories.RunGit("-C", _copyFolder, "add", "--all");
        GitTestRepositories.RunGit("-C", _copyFolder, "commit", "-m", "Local");
        string localCommit = Head(_copyFolder);

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.False(result);
        Assert.Equal(localCommit, Head(_copyFolder));
        Assert.Contains($"Cannot pull package repository {_copyFolder} with --ff-only for project App, skipped",
            ConsoleText(), StringComparison.Ordinal);
        Assert.Empty(_server.Requests);
        Assert.Equal(PackagesProps, ReadPackagesProps());
    }

    //App takes Lib and then Ext, which come one after the other in Distribute all packages. The copies of both are
    //pulled first, so the restore after the swap of Lib already sees the pulled copy of Ext too: a pulled copy next to
    //one that is still old asks for different versions of the same package (NU1605)
    [Fact]
    public async Task DistributePackagesToProject_WhenSeveralCopiesAreBehind_PullsThemAllBeforeTheFirstRestore()
    {
        // Arrange
        string extRemote = AddPackageGitBehindItsRemote("Ext");
        string extCopyFolder = Path.Combine(_appFolder, "Ext");
        await File.WriteAllTextAsync(Path.Combine(_mainRepoFolder, "Directory.Packages.props"), """
            <Project>
              <ItemGroup>
                <PackageVersion Include="Lib.B" Version="1.0.1" />
                <PackageVersion Include="Ext.B" Version="1.0.1" />
              </ItemGroup>
            </Project>
            """);
        string projectFile = Path.Combine(_mainRepoFolder, "App.csproj");
        await File.WriteAllTextAsync(projectFile, """
                                                  <Project Sdk="Microsoft.NET.Sdk">
                                                    <ItemGroup>
                                                      <ProjectReference Include="..\Lib\Lib.A\Lib.A.csproj" />
                                                      <ProjectReference Include="..\Ext\Ext.A\Ext.A.csproj" />
                                                    </ItemGroup>
                                                  </Project>
                                                  """);
        _server.Respond("GET /v3/package/ext.a/index.json", """{"versions":["1.0.0","1.0.5"]}""");
        _server.Respond("GET /v3/package/ext.b/index.json", """{"versions":["1.0.1","1.0.4"]}""");
        var commands = new FakePackageReferenceCommands(() =>
            Head(_copyFolder) == Head(_remote) && Head(extCopyFolder) == Head(extRemote));

        // Act
        bool result = await CreateSut(commands).DistributePackagesToProject("App", ["Lib", "Ext"]);

        // Assert
        Assert.True(result);
        string libReference = Path.Combine(_copyFolder, "Lib.A", "Lib.A.csproj");
        string extReference = Path.Combine(extCopyFolder, "Ext.A", "Ext.A.csproj");
        Assert.Equal([
            $"remove reference {projectFile} {libReference}", $"add package {projectFile} Lib.A 1.0.3",
            $"restore {projectFile}", $"remove reference {projectFile} {extReference}",
            $"add package {projectFile} Ext.A 1.0.5", $"restore {projectFile}"
        ], commands.Calls);
        Assert.Equal([true, true], commands.CopiesWereUpdatedAtRestore);
        string packagesProps = ReadPackagesProps();
        Assert.Contains("""<PackageVersion Include="Lib.B" Version="1.0.2" />""", packagesProps,
            StringComparison.Ordinal);
        Assert.Contains("""<PackageVersion Include="Ext.B" Version="1.0.4" />""", packagesProps,
            StringComparison.Ordinal);
    }

    //every copy is pulled before anything changes, so a copy that cannot be fast-forwarded leaves App as it was, even
    //when the copy of an earlier package was pulled already
    [Fact]
    public async Task DistributePackagesToProject_WhenACopyCannotBeFastForwarded_ChangesNothing()
    {
        // Arrange
        AddPackageGitBehindItsRemote("Ext");
        string extCopyFolder = Path.Combine(_appFolder, "Ext");
        await File.WriteAllTextAsync(Path.Combine(extCopyFolder, "Local.txt"), "local");
        GitTestRepositories.RunGit("-C", extCopyFolder, "add", "--all");
        GitTestRepositories.RunGit("-C", extCopyFolder, "commit", "-m", "Local");
        await File.WriteAllTextAsync(Path.Combine(_mainRepoFolder, "App.csproj"), """
            <Project Sdk="Microsoft.NET.Sdk">
              <ItemGroup>
                <ProjectReference Include="..\Lib\Lib.A\Lib.A.csproj" />
              </ItemGroup>
            </Project>
            """);
        var commands = new FakePackageReferenceCommands(() => true);

        // Act
        bool result = await CreateSut(commands).DistributePackagesToProject("App", ["Lib", "Ext"]);

        // Assert
        Assert.False(result);
        Assert.Contains($"Cannot pull package repository {extCopyFolder} with --ff-only for project App, skipped",
            ConsoleText(), StringComparison.Ordinal);
        Assert.Empty(commands.Calls);
        Assert.Empty(_server.Requests);
        Assert.Equal(PackagesProps, ReadPackagesProps());
    }

    //GitProjects has no record of the project's SpaProjectName (Update Git Projects has not run): only the front git
    //needs its folder, and the distribution touches only the main and the package gits
    [Fact]
    public async Task DistributePackagesToProject_WhenTheSpaProjectRecordIsMissing_DistributesToTheMainRepository()
    {
        // Arrange
        AddFrontGitWithMissingSpaProject();

        // Act
        bool result = await CreateSut().DistributePackagesToProject("App", ["Lib"]);

        // Assert
        Assert.True(result);
        Assert.Equal(Head(_remote), Head(_copyFolder));
        Assert.Contains("""<PackageVersion Include="Lib.B" Version="1.0.2" />""", ReadPackagesProps(),
            StringComparison.Ordinal);
        Assert.DoesNotContain("[ERROR]", ConsoleText(), StringComparison.Ordinal);
    }

    //a git that the distribution needs lies in the SPA project's folder, which cannot be found: the project fails with
    //a message that names the missing record, and nothing changes
    [Fact]
    public async Task DistributePackagesToProject_WhenAUsedGitNeedsTheMissingSpaProject_FailsAndChangesNothing()
    {
        // Arrange
        AddFrontGitWithMissingSpaProject();
        _parameters.Gits["Lib"].GitProjectFolderName = $@"{GitDataModel.SpaProjectFolderRelativePathName}\Lib";

        // Act
        bool result = await CreateSut().DistributePackagesToProject("App", ["Lib"]);

        // Assert
        Assert.False(result);
        Assert.Contains(
            "GitProjects has no AppFront (SpaProjectName of project App): run \"Update Git Projects\" or \"Update Git Projects From SupportToolsServer\"",
            ConsoleText(), StringComparison.Ordinal);
        Assert.Equal(_initialCommit, Head(_copyFolder));
        Assert.Equal(PackagesProps, ReadPackagesProps());
    }

    [Fact]
    public async Task DistributePackagesToProject_WhenTheProjectIsNotRegistered_FailsAndPullsNothing()
    {
        // Act
        bool result = await CreateSut().DistributePackagesToProject("Missing", ["Lib"]);

        // Assert
        Assert.False(result);
        Assert.Contains("Project Missing does not found", ConsoleText(), StringComparison.Ordinal);
        Assert.Equal(_initialCommit, Head(_copyFolder));
    }

    [Fact]
    public async Task DistributePackage_WhenThePackageProjectIsNotRegistered_Fails()
    {
        // Act
        bool result = await CreateSut().DistributePackage("Missing");

        // Assert
        Assert.False(result);
        Assert.Contains("Project Missing does not found", ConsoleText(), StringComparison.Ordinal);
        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task DistributePackage_WhenTheProjectIsNoPackage_Fails()
    {
        // Act
        bool result = await CreateSut().DistributePackage("App");

        // Assert
        Assert.False(result);
        Assert.Contains("Project App is not package type project", ConsoleText(), StringComparison.Ordinal);
        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task DistributePackage_WhenThePackageGitIsNotInGits_FailsBeforeTouchingTheCopy()
    {
        // Arrange
        _parameters.Gits.Remove("Lib");

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.False(result);
        Assert.Contains("Git repository with name Lib does not exists in Gits list", ConsoleText(),
            StringComparison.Ordinal);
        Assert.Equal(_initialCommit, Head(_copyFolder));
    }

    [Fact]
    public async Task DistributePackage_WhenTheLocalPackageManagerIsNotNamed_Fails()
    {
        // Arrange
        _parameters.LocalPackageManagerWebApiClientName = " ";

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.False(result);
        Assert.Contains("LocalPackageManagerWebApiClientName does not specified", ConsoleText(),
            StringComparison.Ordinal);
        Assert.Equal(_initialCommit, Head(_copyFolder));
    }

    [Fact]
    public async Task DistributePackage_WhenTheLocalPackageManagerApiClientIsMissing_Fails()
    {
        // Arrange
        _parameters.LocalPackageManagerWebApiClientName = "MissingClient";

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.False(result);
        Assert.Contains("ApiClient with name MissingClient does not exists", ConsoleText(), StringComparison.Ordinal);
        Assert.Equal(_initialCommit, Head(_copyFolder));
    }

    //only the projects whose gits list names the package take it: neither the package project itself nor a project
    //without the package is processed (both have no folder, so processing them would warn)
    [Fact]
    public async Task DistributePackage_WhenProjectsDoNotUseThePackage_ProcessesOnlyItsConsumers()
    {
        // Arrange
        _parameters.Projects["Other"] = new ProjectModel { UseLocalPackages = true, GitProjectNames = ["Other"] };

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.True(result);
        Assert.Equal(Head(_remote), Head(_copyFolder));
        Assert.DoesNotContain("ProjectFolderName does not specified", ConsoleText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DistributePackage_WhenTheConsumerDoesNotUseLocalPackages_SkipsIt()
    {
        // Arrange
        _parameters.Projects["App"].UseLocalPackages = false;

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.True(result);
        Assert.Contains("UseLocalPackages is off for project App, skipped", ConsoleText(), StringComparison.Ordinal);
        Assert.Equal(_initialCommit, Head(_copyFolder));
        Assert.Equal(PackagesProps, ReadPackagesProps());
    }

    //the log names the package, the number of consumers it reached and every raised version
    [Fact]
    public async Task DistributePackage_WhenALoggerIsGiven_LogsTheRaisedVersionsAndTheConsumerCount()
    {
        // Arrange
        var logger = new RecordingLogger();
        string propsFile = Path.Combine(_mainRepoFolder, "Directory.Packages.props");

        // Act
        bool result = await new PackageDistributor(logger, _httpClientFactory.Object, _parametersManager.Object)
            .DistributePackage("Lib");

        // Assert
        Assert.True(result);
        Assert.Contains((LogLevel.Information, $"Updated package Lib.A version 1.0.0 -> 1.0.3 in {propsFile}"),
            logger.Messages);
        Assert.Contains((LogLevel.Information, $"Updated package Lib.B version 1.0.1 -> 1.0.2 in {propsFile}"),
            logger.Messages);
        Assert.Contains((LogLevel.Information, "Package distribution for Lib finished. Consumer projects processed: 1"),
            logger.Messages);
    }

    //the log names every replaced reference
    [Fact]
    public async Task DistributePackage_WhenAReferenceIsReplacedWithALogger_LogsIt()
    {
        // Arrange
        var logger = new RecordingLogger();
        string projectFile = WriteAppProject(@"..\Lib\Lib.A\Lib.A.csproj");
        var sut = new PackageDistributor(logger, _httpClientFactory.Object, _parametersManager.Object,
            new FakePackageReferenceCommands(() => true));

        // Act
        bool result = await sut.DistributePackage("Lib");

        // Assert
        Assert.True(result);
        Assert.Contains(
            (LogLevel.Information,
                $"Replaced ProjectReference {Path.Combine(_copyFolder, "Lib.A", "Lib.A.csproj")} with package Lib.A 1.0.3 in {projectFile}"),
            logger.Messages);
    }

    [Fact]
    public async Task DistributePackagesToProject_WhenTheProjectHasNoFolder_SkipsIt()
    {
        // Arrange
        _parameters.Projects["App"] = new ProjectModel
        {
            ProjectFolderName = " ", UseLocalPackages = true, GitProjectNames = ["App", "Lib"]
        };

        // Act
        bool result = await CreateSut().DistributePackagesToProject("App", ["Lib"]);

        // Assert
        Assert.True(result);
        Assert.Contains("ProjectFolderName does not specified for project App, skipped", ConsoleText(),
            StringComparison.Ordinal);
        Assert.Equal(_initialCommit, Head(_copyFolder));
    }

    //the main repository is the git named like the project: the project must list it
    [Fact]
    public async Task DistributePackagesToProject_WhenTheProjectDoesNotListItsMainGit_SkipsIt()
    {
        // Arrange
        _parameters.Projects["App"].GitProjectNames.Remove("App");

        // Act
        bool result = await CreateSut().DistributePackagesToProject("App", ["Lib"]);

        // Assert
        Assert.True(result);
        Assert.Contains("Main git repository does not found for project App, skipped", ConsoleText(),
            StringComparison.Ordinal);
        Assert.Equal(_initialCommit, Head(_copyFolder));
        Assert.Equal(PackagesProps, ReadPackagesProps());
    }

    //the main git is listed, but the gits list leaves it out (it has no .gitignore template)
    [Fact]
    public async Task DistributePackagesToProject_WhenTheMainGitIsLeftOutOfTheGitsList_SkipsIt()
    {
        // Arrange
        _parameters.Gits["App"].GitIgnorePatternName = null;

        // Act
        bool result = await CreateSut().DistributePackagesToProject("App", ["Lib"]);

        // Assert
        Assert.True(result);
        Assert.Contains("Main git repository does not found for project App, skipped", ConsoleText(),
            StringComparison.Ordinal);
        Assert.Equal(_initialCommit, Head(_copyFolder));
    }

    [Fact]
    public async Task DistributePackagesToProject_WhenTheMainRepositoryFolderIsMissing_SkipsIt()
    {
        // Arrange
        Directory.Delete(_mainRepoFolder, true);

        // Act
        bool result = await CreateSut().DistributePackagesToProject("App", ["Lib"]);

        // Assert
        Assert.True(result);
        Assert.Contains($"Main repository folder {_mainRepoFolder} does not exists for project App, skipped",
            ConsoleText(), StringComparison.Ordinal);
        Assert.Equal(_initialCommit, Head(_copyFolder));
    }

    //the gits list leaves the package git out (it has no .gitignore template): that package is skipped
    [Fact]
    public async Task DistributePackagesToProject_WhenThePackageGitIsLeftOutOfTheGitsList_SkipsThatPackage()
    {
        // Arrange
        _parameters.Gits["Lib"].GitIgnorePatternName = null;

        // Act
        bool result = await CreateSut().DistributePackagesToProject("App", ["Lib"]);

        // Assert
        Assert.True(result);
        Assert.Contains("Git repository Lib does not found in gits list for project App, skipped", ConsoleText(),
            StringComparison.Ordinal);
        Assert.Contains("GitIgnorePatternName is empty for Git Repo with key Lib", ConsoleText(),
            StringComparison.Ordinal);
        Assert.Equal(_initialCommit, Head(_copyFolder));
        Assert.Equal(PackagesProps, ReadPackagesProps());
    }

    //the package of a project reference is not on the package server: the reference stays and the project fails
    [Fact]
    public async Task DistributePackage_WhenTheReferencedPackageIsNotOnTheServer_KeepsTheReferenceAndFails()
    {
        // Arrange
        WriteAppProject(@"..\Lib\Lib.C\Lib.C.csproj");
        var commands = new FakePackageReferenceCommands(() => true);

        // Act
        bool result = await CreateSut(commands).DistributePackage("Lib");

        // Assert
        Assert.False(result);
        Assert.Empty(commands.Calls);
        Assert.Contains(
            "Package Lib.C does not found on local package manager. Publish it first with Build Package command",
            ConsoleText(), StringComparison.Ordinal);
    }

    //only the references into the copy of the package are replaced
    [Fact]
    public async Task DistributePackage_WhenAReferenceIsOutsideTheCopy_LeavesIt()
    {
        // Arrange
        string projectFile = WriteAppProject(@"..\Other\Other.A\Other.A.csproj", @"..\Lib\Lib.A\Lib.A.csproj");
        var commands = new FakePackageReferenceCommands(() => true);

        // Act
        bool result = await CreateSut(commands).DistributePackage("Lib");

        // Assert
        Assert.True(result);
        string libReference = Path.Combine(_copyFolder, "Lib.A", "Lib.A.csproj");
        Assert.Equal([
            $"remove reference {projectFile} {libReference}", $"add package {projectFile} Lib.A 1.0.3",
            $"restore {projectFile}"
        ], commands.Calls);
    }

    //App references Lib.A and also App.Core, which references Lib.A too. App.Core is swapped first: a restore of App
    //after its own swap, while App.Core still brought in the project Lib.A, would ask for a lower version (NU1605).
    //App.csproj lies in the root of the repository, so it comes first in the order of the file system
    [Fact]
    public async Task DistributePackage_WhenAProjectReferencesAnotherProjectWithTheSamePackage_SwapsTheOtherFirst()
    {
        // Arrange
        string projectFile = WriteAppProject(@"App.Core\App.Core.csproj", @"..\Lib\Lib.A\Lib.A.csproj");
        string coreProjectFile = Path.Combine(_mainRepoFolder, "App.Core", "App.Core.csproj");
        Directory.CreateDirectory(Path.GetDirectoryName(coreProjectFile)!);
        await File.WriteAllTextAsync(coreProjectFile, """
                                                      <Project Sdk="Microsoft.NET.Sdk">
                                                        <ItemGroup>
                                                          <ProjectReference Include="..\..\Lib\Lib.A\Lib.A.csproj" />
                                                        </ItemGroup>
                                                      </Project>
                                                      """);
        var commands = new FakePackageReferenceCommands(() => true);

        // Act
        bool result = await CreateSut(commands).DistributePackage("Lib");

        // Assert
        Assert.True(result);
        string libReference = Path.Combine(_copyFolder, "Lib.A", "Lib.A.csproj");
        Assert.Equal([
            $"remove reference {coreProjectFile} {libReference}", $"add package {coreProjectFile} Lib.A 1.0.3",
            $"restore {coreProjectFile}", $"remove reference {projectFile} {libReference}",
            $"add package {projectFile} Lib.A 1.0.3", $"restore {projectFile}"
        ], commands.Calls);
    }

    //the restore with the package fails: the swap is undone, nothing is logged as replaced and the project fails
    [Fact]
    public async Task DistributePackage_WhenTheReferenceCannotBeReplaced_Fails()
    {
        // Arrange
        string projectFile = WriteAppProject(@"..\Lib\Lib.A\Lib.A.csproj");
        var commands = new FakePackageReferenceCommands(() => true) { RestoreSucceeds = false };
        var logger = new RecordingLogger();
        var sut = new PackageDistributor(logger, _httpClientFactory.Object, _parametersManager.Object, commands);

        // Act
        bool result = await sut.DistributePackage("Lib");

        // Assert
        Assert.False(result);
        Assert.Contains($"add reference {projectFile} {Path.Combine(_copyFolder, "Lib.A", "Lib.A.csproj")}",
            commands.Calls);
        Assert.DoesNotContain(logger.Messages,
            x => x.Message.StartsWith("Replaced ProjectReference", StringComparison.Ordinal));
    }

    //every project file of the main repository is named while it is processed
    [Fact]
    public async Task DistributePackage_WhenTheMainRepositoryHasAProject_NamesItOnTheConsole()
    {
        // Arrange
        string projectFile = WriteAppProject(@"..\Other\Other.A\Other.A.csproj");

        // Act
        bool result = await CreateSut(new FakePackageReferenceCommands(() => true)).DistributePackage("Lib");

        // Assert
        Assert.True(result);
        Assert.Contains($"Processing {projectFile}", ConsoleText(), StringComparison.Ordinal);
    }

    //two packages fail in one project: the project still fails
    [Fact]
    public async Task DistributePackagesToProject_WhenTwoPackagesFail_Fails()
    {
        // Arrange
        AddPackageGitBehindItsRemote("Ext");
        await WritePackagesProps(("Lib.B", "1.0.1"), ("Ext.B", "1.0.1"));
        _server.Respond("GET /v3/package/lib.b/index.json", "{}", HttpStatusCode.InternalServerError);

        // Act
        bool result = await CreateSut().DistributePackagesToProject("App", ["Lib", "Ext"]);

        // Assert
        Assert.False(result);
        Assert.Contains("Cannot get versions for package Lib.B", ConsoleText(), StringComparison.Ordinal);
        Assert.Contains("Package Ext.B does not found on local package manager", ConsoleText(),
            StringComparison.Ordinal);
    }

    //the consumers are processed in name order
    [Fact]
    public async Task DistributePackage_WhenThereAreTwoConsumers_ProcessesThemInNameOrder()
    {
        // Arrange
        AddConsumer("Bpp");

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.True(result);
        string output = ConsoleText();
        int appIndex = output.IndexOf("package repository copies of App:", StringComparison.Ordinal);
        int bppIndex = output.IndexOf("package repository copies of Bpp:", StringComparison.Ordinal);
        Assert.True(appIndex >= 0 && bppIndex > appIndex, output);
    }

    //both consumers fail: the distribution fails
    [Fact]
    public async Task DistributePackage_WhenTwoConsumersFail_Fails()
    {
        // Arrange
        AddConsumer("Bpp");
        _server.Respond("GET /v3/package/lib.b/index.json", "{}", HttpStatusCode.InternalServerError);

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.False(result);
        Assert.Equal(2, ConsoleText().Split("Cannot get versions for package Lib.B").Length - 1);
    }

    //a file of the copy that is no project file names no package of Lib, even under an ignored folder
    [Fact]
    public async Task DistributePackage_WhenTheCopyHasAFileNamedLikeAPackage_DoesNotTakeItForAPackage()
    {
        // Arrange
        Directory.CreateDirectory(Path.Combine(_copyFolder, "bin"));
        await File.WriteAllTextAsync(Path.Combine(_copyFolder, "bin", "Lib.Docs.md"), "docs");
        await WritePackagesProps(("Lib.A", "1.0.0"), ("Lib.Docs", "1.0.0"));

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.True(result);
        string packagesProps = ReadPackagesProps();
        Assert.Contains("""<PackageVersion Include="Lib.A" Version="1.0.3" />""", packagesProps,
            StringComparison.Ordinal);
        Assert.Contains("""<PackageVersion Include="Lib.Docs" Version="1.0.0" />""", packagesProps,
            StringComparison.Ordinal);
    }

    //without the copy of the package git its packages are known by their names: the package project's name and
    //the names under it
    [Fact]
    public async Task DistributePackage_WhenTheCopyIsMissing_RaisesThePackagesByTheirNames()
    {
        // Arrange
        GitTestRepositories.DeleteFolder(_copyFolder);
        await WritePackagesProps(("Lib", "1.0.0"), ("Lib.A", "1.0.0"), ("LibX.C", "1.0.0"), ("Other.D", "1.0.0"));
        _server.Respond("GET /v3/package/lib/index.json", """{"versions":["1.0.0","1.0.4"]}""");

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.True(result);
        string packagesProps = ReadPackagesProps();
        Assert.Contains("""<PackageVersion Include="Lib" Version="1.0.4" />""", packagesProps,
            StringComparison.Ordinal);
        Assert.Contains("""<PackageVersion Include="Lib.A" Version="1.0.3" />""", packagesProps,
            StringComparison.Ordinal);
        Assert.Contains("""<PackageVersion Include="LibX.C" Version="1.0.0" />""", packagesProps,
            StringComparison.Ordinal);
        Assert.Contains("""<PackageVersion Include="Other.D" Version="1.0.0" />""", packagesProps,
            StringComparison.Ordinal);
    }

    //a PackageVersion without a package name is no package of anybody
    [Fact]
    public async Task DistributePackage_WhenAPackageVersionHasNoName_LeavesIt()
    {
        // Arrange
        GitTestRepositories.DeleteFolder(_copyFolder);
        await WritePackagesProps((null, "1.0.0"), (" ", "1.0.0"), ("Lib.A", "1.0.0"));

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.True(result);
        string packagesProps = ReadPackagesProps();
        Assert.Contains("""<PackageVersion Version="1.0.0" />""", packagesProps, StringComparison.Ordinal);
        Assert.Contains("""<PackageVersion Include=" " Version="1.0.0" />""", packagesProps, StringComparison.Ordinal);
        Assert.Contains("""<PackageVersion Include="Lib.A" Version="1.0.3" />""", packagesProps,
            StringComparison.Ordinal);
    }

    //every version is the latest already: the file is not written again (a save would add an XML declaration)
    [Fact]
    public async Task DistributePackage_WhenTheVersionsAreTheLatest_LeavesTheFileAsItIs()
    {
        // Arrange
        string propsContent = await WritePackagesProps(("Lib.A", "1.0.3"), ("Lib.B", "1.0.2"));

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.True(result);
        Assert.Equal(propsContent, ReadPackagesProps());
    }

    //the versions of one package cannot be read: the others are still raised, and the project fails
    [Fact]
    public async Task DistributePackage_WhenTheVersionsOfAPackageCannotBeRead_RaisesTheOthersAndFails()
    {
        // Arrange
        _server.Respond("GET /v3/package/lib.b/index.json", "{}", HttpStatusCode.InternalServerError);

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.False(result);
        Assert.Contains("Cannot get versions for package Lib.B. Status code is InternalServerError", ConsoleText(),
            StringComparison.Ordinal);
        string packagesProps = ReadPackagesProps();
        Assert.Contains("""<PackageVersion Include="Lib.A" Version="1.0.3" />""", packagesProps,
            StringComparison.Ordinal);
        Assert.Contains("""<PackageVersion Include="Lib.B" Version="1.0.1" />""", packagesProps,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task DistributePackage_WhenTheVersionsListOfAPackageIsEmpty_Fails()
    {
        // Arrange
        _server.Respond("GET /v3/package/lib.b/index.json", """{"versions":[]}""");

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.False(result);
        Assert.Contains("Versions list is empty for package Lib.B", ConsoleText(), StringComparison.Ordinal);
        Assert.Contains("""<PackageVersion Include="Lib.B" Version="1.0.1" />""", ReadPackagesProps(),
            StringComparison.Ordinal);
    }

    //the service index and the versions of a package are read once, however many times they are needed
    [Fact]
    public async Task DistributePackage_WhenAPackageIsNeededTwice_AsksTheServerOnce()
    {
        // Arrange
        WriteAppProject(@"..\Lib\Lib.A\Lib.A.csproj");

        // Act
        bool result = await CreateSut(new FakePackageReferenceCommands(() => true)).DistributePackage("Lib");

        // Assert
        Assert.True(result);
        Assert.Single(_server.Requests, x => x == "GET /v3/index.json");
        Assert.Single(_server.Requests, x => x == "GET /v3/package/lib.a/index.json");
    }

    [Fact]
    public async Task DistributePackage_WhenTheServiceIndexCannotBeRead_Fails()
    {
        // Arrange
        _server.Respond("GET /v3/index.json", "{}", HttpStatusCode.InternalServerError);

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.False(result);
        Assert.Contains(
            "Cannot get nuget service index http://127.0.0.1:0/v3/index.json. Status code is InternalServerError",
            ConsoleText(), StringComparison.Ordinal);
        Assert.Equal(PackagesProps, ReadPackagesProps());
    }

    [Fact]
    public async Task DistributePackage_WhenTheServiceIndexHasNoPackageBaseAddress_Fails()
    {
        // Arrange
        _server.Respond("GET /v3/index.json",
            """{"resources":[{"@id":"http://127.0.0.1:0/v3/search","@type":"SearchQueryService"}]}""");

        // Act
        bool result = await CreateSut().DistributePackage("Lib");

        // Assert
        Assert.False(result);
        Assert.Contains(
            "PackageBaseAddress resource does not found in nuget service index http://127.0.0.1:0/v3/index.json",
            ConsoleText(), StringComparison.Ordinal);
        Assert.Equal(PackagesProps, ReadPackagesProps());
    }

    //four-part versions are compared as versions, not as text
    [Fact]
    public void GetLatestVersion_WhenEveryVersionIsNumeric_ReturnsTheHighest()
    {
        // Act
        string result = PackageDistributor.GetLatestVersion(["1.0.9", "1.0.10", "1.0.2"]);

        // Assert
        Assert.Equal("1.0.10", result);
    }

    //a version that is not numeric (a prerelease) cannot be compared: the last one of the server's ascending list wins
    [Fact]
    public void GetLatestVersion_WhenAVersionIsNotNumeric_ReturnsTheLastOne()
    {
        // Act
        string result = PackageDistributor.GetLatestVersion(["1.0.0", "1.0.5", "2.0.0-beta"]);

        // Assert
        Assert.Equal("2.0.0-beta", result);
    }

    private PackageDistributor CreateSut(GitRemoteHeads? remoteHeads = null)
    {
        return new PackageDistributor(new Mock<ILogger>().Object, _httpClientFactory.Object, _parametersManager.Object,
            remoteHeads);
    }

    private PackageDistributor CreateSut(IPackageReferenceCommands commands)
    {
        return new PackageDistributor(new Mock<ILogger>().Object, _httpClientFactory.Object, _parametersManager.Object,
            commands);
    }

    //package project {name}: its git has project {name}.A and is cloned next to App. Another computer then pushed
    //project {name}.B, so the copy is behind its remote. Returns the bare remote
    private string AddPackageGitBehindItsRemote(string name)
    {
        string remote = GitTestRepositories.CreateRemote(_tempFolder, name,
            new Dictionary<string, string>
            {
                [".gitignore"] = "bin/", [$@"{name}.A\{name}.A.csproj"] = """<Project Sdk="Microsoft.NET.Sdk" />"""
            });
        string copyFolder = Path.Combine(_appFolder, name);
        GitTestRepositories.RunGit("clone", remote, copyFolder);
        GitTestRepositories.ConfigureRepository(copyFolder);

        string otherComputerCopy = Path.Combine(_tempFolder, "OtherComputer", name);
        GitTestRepositories.RunGit("clone", remote, otherComputerCopy);
        GitTestRepositories.ConfigureRepository(otherComputerCopy);
        Directory.CreateDirectory(Path.Combine(otherComputerCopy, $"{name}.B"));
        File.WriteAllText(Path.Combine(otherComputerCopy, $"{name}.B", $"{name}.B.csproj"),
            """<Project Sdk="Microsoft.NET.Sdk" />""");
        GitTestRepositories.RunGit("-C", otherComputerCopy, "add", "--all");
        GitTestRepositories.RunGit("-C", otherComputerCopy, "commit", "-m", $"{name}.B");
        GitTestRepositories.RunGit("-C", otherComputerCopy, "push");

        _parameters.Gits[name] = new GitDataModel
        {
            GitProjectAddress = remote, GitProjectFolderName = name, GitIgnorePatternName = "CSharp"
        };
        _parameters.Projects[name] = new ProjectModel
        {
            ProjectType = EProjectType.IsPackage, UseLocalPackages = true, GitProjectNames = [name]
        };
        _parameters.Projects["App"].GitProjectNames.Add(name);
        return remote;
    }

    //consumer {name} like App: its main repository with Lib.B 1.0.1 in Directory.Packages.props and its copy of Lib
    private void AddConsumer(string name)
    {
        string projectFolder = Path.Combine(_tempFolder, "Projects", name);
        string mainRepoFolder = Path.Combine(projectFolder, name);
        Directory.CreateDirectory(mainRepoFolder);
        File.WriteAllText(Path.Combine(mainRepoFolder, "Directory.Packages.props"),
            """<Project><ItemGroup><PackageVersion Include="Lib.B" Version="1.0.1" /></ItemGroup></Project>""");
        string copyFolder = Path.Combine(projectFolder, "Lib");
        GitTestRepositories.RunGit("clone", _remote, copyFolder);
        GitTestRepositories.ConfigureRepository(copyFolder);

        _parameters.Gits[name] = new GitDataModel
        {
            GitProjectAddress = $"git@github.com:x/{name}.git",
            GitProjectFolderName = name,
            GitIgnorePatternName = "CSharp"
        };
        _parameters.Projects[name] = new ProjectModel
        {
            ProjectFolderName = projectFolder, UseLocalPackages = true, GitProjectNames = [name, "Lib"]
        };
    }

    //App gets SpaProjectName AppFront without a GitProjects record and a front git in the SPA project's folder
    private void AddFrontGitWithMissingSpaProject()
    {
        _parameters.Projects["App"].SpaProjectName = "AppFront";
        _parameters.Gits["AppFront"] = new GitDataModel
        {
            GitProjectAddress = "git@github.com:x/AppFront.git",
            GitProjectFolderName = $@"{GitDataModel.SpaProjectFolderRelativePathName}\AppFront",
            GitIgnorePatternName = "Node"
        };
        _parameters.Projects["App"].GitProjectNames.Add("AppFront");
    }

    private static string Head(string repository)
    {
        return GitTestRepositories.RunGit("-C", repository, "rev-parse", "HEAD");
    }

    private string ReadPackagesProps()
    {
        return File.ReadAllText(Path.Combine(_mainRepoFolder, "Directory.Packages.props"));
    }

    //Directory.Packages.props of App with these PackageVersion entries (a null name leaves Include out); returns it
    private async Task<string> WritePackagesProps(params (string? Name, string Version)[] packages)
    {
        IEnumerable<string> entries = packages.Select(x => x.Name is null
            ? $"    <PackageVersion Version=\"{x.Version}\" />"
            : $"    <PackageVersion Include=\"{x.Name}\" Version=\"{x.Version}\" />");
        string content = string.Join(Environment.NewLine,
            ["<Project>", "  <ItemGroup>", .. entries, "  </ItemGroup>", "</Project>"]);
        await File.WriteAllTextAsync(Path.Combine(_mainRepoFolder, "Directory.Packages.props"), content);
        return content;
    }

    //App.csproj in App's main repository with these project references; returns its path
    private string WriteAppProject(params string[] references)
    {
        string projectFile = Path.Combine(_mainRepoFolder, "App.csproj");
        IEnumerable<string> entries = references.Select(x => $"    <ProjectReference Include=\"{x}\" />");
        File.WriteAllText(projectFile,
            string.Join(Environment.NewLine,
                ["<Project Sdk=\"Microsoft.NET.Sdk\">", "  <ItemGroup>", .. entries, "  </ItemGroup>", "</Project>"]));
        return projectFile;
    }

    private string ConsoleText()
    {
        return _consoleOutput.ToString();
    }

    //the local package manager: the registered routes answer with their status and JSON, the rest with 404
    private sealed class RoutingHttpMessageHandler : HttpMessageHandler
    {
        private readonly Dictionary<string, (HttpStatusCode StatusCode, string Body)> _responses = [];

        public List<string> Requests { get; } = [];

        public void Respond(string request, string body, HttpStatusCode statusCode = HttpStatusCode.OK)
        {
            _responses[request] = (statusCode, body);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string key = $"{request.Method} {request.RequestUri!.AbsolutePath}";
            Requests.Add(key);

            if (!_responses.TryGetValue(key, out (HttpStatusCode StatusCode, string Body) response))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { RequestMessage = request });
            }

            return Task.FromResult(new HttpResponseMessage(response.StatusCode)
            {
                RequestMessage = request,
                Content = new StringContent(response.Body, Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<(LogLevel Level, string Message)> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add((logLevel, formatter(state, exception)));
        }
    }

    //records the csproj changes instead of running dotnet; at every restore it notes whether the copies are updated
    private sealed class FakePackageReferenceCommands : IPackageReferenceCommands
    {
        private readonly Func<bool> _copiesAreUpdated;

        // ReSharper disable once ConvertToPrimaryConstructor
        public FakePackageReferenceCommands(Func<bool> copiesAreUpdated)
        {
            _copiesAreUpdated = copiesAreUpdated;
        }

        public List<string> Calls { get; } = [];
        public List<bool> CopiesWereUpdatedAtRestore { get; } = [];

        //false: every restore fails, as with a package version that cannot be restored
        public bool RestoreSucceeds { get; init; } = true;

        public Result RemoveReferenceFromProject(string projectFilePath, string referenceProjectFilePath)
        {
            Calls.Add($"remove reference {projectFilePath} {referenceProjectFilePath}");
            return Result.Success();
        }

        public Result AddPackageToProjectWithoutRestore(string projectFilePath, string packageName,
            string packageVersion)
        {
            Calls.Add($"add package {projectFilePath} {packageName} {packageVersion}");
            return Result.Success();
        }

        public Result RestoreWithoutHttpCache(string projectFilePath)
        {
            Calls.Add($"restore {projectFilePath}");
            CopiesWereUpdatedAtRestore.Add(_copiesAreUpdated());
            return RestoreSucceeds ? Result.Success() : Error.Problem("RestoreFailed", "restore failed");
        }

        public Result RemovePackageFromProject(string projectFilePath, string packageName)
        {
            Calls.Add($"remove package {projectFilePath} {packageName}");
            return Result.Success();
        }

        public Result AddReferenceToProject(string projectFilePath, string referenceProjectFilePath)
        {
            Calls.Add($"add reference {projectFilePath} {referenceProjectFilePath}");
            return Result.Success();
        }
    }
}
