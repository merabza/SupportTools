using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using LibNpmWork.FrontPackages;
using SystemTools.SharedKernel;
using Xunit;

namespace SupportTools.Tests.FrontNpmPackages;

//the argument lists, a real git status, NuGet over a fake handler and two real npm runs (Node.js must be installed, as
//for every front of the projects): npm writes to the console, so the class is in the console capture collection
[Collection(ConsoleCaptureCollection.Name)]
public sealed class FrontPackagesCommandsTests : IDisposable
{
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly TextWriter _originalConsoleOutput;
    private readonly string _tempFolder = Path.Combine(Path.GetTempPath(), $"FrontPackagesCommandsTests_{Guid.NewGuid():N}");

    public FrontPackagesCommandsTests()
    {
        Directory.CreateDirectory(_tempFolder);
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        GitTestRepositories.DeleteFolder(_tempFolder);
    }

    [Theory]
    [InlineData(true, "npm.cmd")]
    [InlineData(false, "npm")]
    public void GetNpmFileName_WhenCalled_ReturnsTheCmdFileOnWindows(bool isWindows, string expected)
    {
        // Act
        string result = FrontPackagesCommands.GetNpmFileName(isWindows);

        // Assert
        Assert.Equal(expected, result);
    }

    //a bare npm.cmd would look for its npm-cli.js in the working folder, so its full path is taken from PATH
    [Fact]
    public void FindInPath_WhenFileIsInAFolderOfThePath_ReturnsItsFullPath()
    {
        // Arrange
        string first = Path.Combine(_tempFolder, "First");
        string second = Path.Combine(_tempFolder, "Second Folder");
        Directory.CreateDirectory(first);
        Directory.CreateDirectory(second);
        File.WriteAllText(Path.Combine(second, "npm.cmd"), "@echo off");
        string pathVariable = string.Join(Path.PathSeparator, first, $"\"{second}\"", " ");

        // Act
        string result = FrontPackagesCommands.FindInPath("npm.cmd", pathVariable);

        // Assert
        Assert.Equal(Path.Combine(second, "npm.cmd"), result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void FindInPath_WhenThereIsNoPath_ReturnsTheName(string? pathVariable)
    {
        // Act
        string result = FrontPackagesCommands.FindInPath("npm.cmd", pathVariable);

        // Assert
        Assert.Equal("npm.cmd", result);
    }

    //the folders of PATH are taken without the spaces around them
    [Fact]
    public void FindInPath_WhenFolderHasSpacesAround_FindsTheFile()
    {
        // Arrange
        string folder = Path.Combine(_tempFolder, "Node");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "npm.cmd"), "@echo off");

        // Act
        string result = FrontPackagesCommands.FindInPath("npm.cmd", $"  {folder}  {Path.PathSeparator}");

        // Assert
        Assert.Equal(Path.Combine(folder, "npm.cmd"), result);
    }

    [Fact]
    public void FindInPath_WhenNoFolderHasTheFile_ReturnsTheName()
    {
        // Act
        string result = FrontPackagesCommands.FindInPath("npm.cmd", _tempFolder);

        // Assert
        Assert.Equal("npm.cmd", result);
    }

    [Theory]
    [InlineData(true,
        "create --yes vite@latest appfront -- --template react-ts --eslint --no-interactive --no-immediate")]
    [InlineData(false, "create --yes vite@latest appfront -- --template react-ts --no-interactive --no-immediate")]
    public void CreateViteArguments_WhenCalled_CreatesTheReactTsTemplateWithoutQuestions(bool useEslint,
        string expected)
    {
        // Act
        string[] result = FrontPackagesCommands.CreateViteArguments("appfront", useEslint);

        // Assert
        Assert.Equal(expected, string.Join(' ', result));
    }

    [Theory]
    [InlineData(false, "install --no-audit --no-fund react @reduxjs/toolkit")]
    [InlineData(true, "install --save-dev --no-audit --no-fund react @reduxjs/toolkit")]
    public void CreateInstallPackagesArguments_WhenCalled_InstallsThePackagesWithoutVersions(bool saveDev,
        string expected)
    {
        // Act
        string[] result = FrontPackagesCommands.CreateInstallPackagesArguments(["react", "@reduxjs/toolkit"], saveDev);

        // Assert
        Assert.Equal(expected, string.Join(' ', result));
    }

    [Fact]
    public void CreateGitStatusArguments_WhenCalled_AsksForTheGivenFilesOnly()
    {
        // Act
        string[] result =
            FrontPackagesCommands.CreateGitStatusArguments(@"C:\My Front", ["package.json", "package-lock.json"]);

        // Assert
        Assert.Equal(["-C", @"C:\My Front", "status", "--porcelain", "--", "package.json", "package-lock.json"],
            result);
    }

    //the arguments stay separate (a folder with a space is one argument), nothing is read from the console and npm does
    //not offer its own update
    [Fact]
    public void CreateStartInfo_WhenCalled_RedirectsEverythingAndKeepsTheArgumentsApart()
    {
        // Act
        ProcessStartInfo result =
            FrontPackagesCommands.CreateStartInfo("npm.cmd", @"C:\My Front", ["run", "build"]);

        // Assert
        Assert.Equal("npm.cmd", result.FileName);
        Assert.Equal(@"C:\My Front", result.WorkingDirectory);
        Assert.Equal(["run", "build"], result.ArgumentList);
        Assert.False(result.UseShellExecute);
        Assert.True(result.RedirectStandardInput);
        Assert.True(result.RedirectStandardOutput);
        Assert.True(result.RedirectStandardError);
        Assert.True(result.CreateNoWindow);
        Assert.Equal("false", result.Environment["npm_config_update_notifier"]);
    }

    //npm and node write UTF-8 to a pipe
    [Fact]
    public void CreateStartInfo_WhenCalled_ReadsTheOutputAsUtf8()
    {
        // Act
        ProcessStartInfo result = FrontPackagesCommands.CreateStartInfo("npm.cmd", null, ["run", "build"]);

        // Assert
        Assert.Equal(Encoding.UTF8, result.StandardOutputEncoding);
        Assert.Equal(Encoding.UTF8, result.StandardErrorEncoding);
    }

    [Fact]
    public void CreateStartInfo_WhenFolderIsNull_KeepsTheCurrentFolder()
    {
        // Act
        ProcessStartInfo result = FrontPackagesCommands.CreateStartInfo("git", null, ["status"]);

        // Assert
        Assert.Equal(string.Empty, result.WorkingDirectory);
    }

    [Fact]
    public void GetGitStatus_WhenFilesAreCommitted_ReturnsEmptyText()
    {
        // Arrange
        string front = CreateFrontRepository();

        // Act
        Result<string> result = CreateSut().GetGitStatus(front, ["package.json", "package-lock.json"]);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(string.Empty, result.Value);
    }

    //a changed or a new package file is reported (porcelain paths are relative to the repository root); other changes
    //of the folder are not
    [Fact]
    public void GetGitStatus_WhenPackageFilesChanged_ReportsThemOnly()
    {
        // Arrange
        string front = CreateFrontRepository();
        File.WriteAllText(Path.Combine(front, "package.json"), "{ \"name\": \"changed\" }");
        File.WriteAllText(Path.Combine(front, "package-lock.json"), "{}");
        File.WriteAllText(Path.Combine(front, "other.txt"), "x");

        // Act
        Result<string> result = CreateSut().GetGitStatus(front, ["package.json", "package-lock.json"]);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(" M appfront/package.json\n?? appfront/package-lock.json\n", result.Value.ReplaceLineEndings("\n"));
    }

    [Fact]
    public void GetGitStatus_WhenFolderIsNotInAGitWorkingTree_Fails()
    {
        // Act
        Result<string> result = CreateSut().GetGitStatus(_tempFolder, ["package.json"]);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("FrontCommandFailed", result.Error.Code);
        Assert.StartsWith("git -C ", result.Error.Description, StringComparison.Ordinal);
        Assert.Contains("not a git repository", result.Error.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void GetJavaScriptSdkVersionsJson_WhenNuGetAnswers_ReturnsTheList()
    {
        // Arrange
        using var handler = new FakeHttpMessageHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"versions":["1.0.1"]}""") });

        // Act
        Result<string> result = CreateSut(handler).GetJavaScriptSdkVersionsJson();

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal("""{"versions":["1.0.1"]}""", result.Value);
        Assert.Equal(
            [new Uri("https://api.nuget.org/v3-flatcontainer/microsoft.visualstudio.javascript.sdk/index.json")],
            handler.RequestUris);
    }

    [Fact]
    public void GetJavaScriptSdkVersionsJson_WhenNuGetAnswersWithError_FailsWithTheStatus()
    {
        // Arrange
        using var handler = new FakeHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        // Act
        Result<string> result = CreateSut(handler).GetJavaScriptSdkVersionsJson();

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("JavaScriptSdkVersionsNotRead", result.Error.Code);
        Assert.EndsWith("answered NotFound", result.Error.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void GetJavaScriptSdkVersionsJson_WhenNuGetIsNotReachable_Fails()
    {
        // Arrange
        using var handler = new FakeHttpMessageHandler(_ => throw new HttpRequestException("No such host is known"));

        // Act
        Result<string> result = CreateSut(handler).GetJavaScriptSdkVersionsJson();

        // Assert
        Assert.True(result.IsFailure);
        Assert.EndsWith(": No such host is known", result.Error.Description, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(typeof(TaskCanceledException))]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(NotSupportedException))]
    public void GetJavaScriptSdkVersionsJson_WhenTheRequestThrows_Fails(Type exceptionType)
    {
        // Arrange
        using var handler =
            new FakeHttpMessageHandler(_ => throw (Exception)Activator.CreateInstance(exceptionType, "boom")!);

        // Act
        Result<string> result = CreateSut(handler).GetJavaScriptSdkVersionsJson();

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("JavaScriptSdkVersionsNotRead", result.Error.Code);
    }

    //a real npm
    [Fact]
    public void GetNpmVersion_WhenNpmIsInstalled_ReturnsItsVersionWithoutTheNewLine()
    {
        // Act
        Result<string> result = CreateSut().GetNpmVersion();

        // Assert
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Description : null);
        Assert.Matches(@"^\d+\.\d+\.\d+$", result.Value);
    }

    //the npm of the other operating system (npm.cmd on Linux, the sh script npm on Windows) cannot be started
    [Fact]
    public void GetNpmVersion_WhenNpmCannotBeStarted_Fails()
    {
        // Act
        Result<string> result = CreateSut(null, !OperatingSystem.IsWindows()).GetNpmVersion();

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("FrontCommandNotStarted", result.Error.Code);
        Assert.Contains(" --version cannot be started: ", result.Error.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void Install_WhenNpmCannotBeStarted_Fails()
    {
        // Act
        Result result = CreateSut(null, !OperatingSystem.IsWindows()).Install(_tempFolder);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("FrontCommandNotStarted", result.Error.Code);
        Assert.StartsWith("npm install --no-audit --no-fund cannot be started: ", result.Error.Description,
            StringComparison.Ordinal);
    }

    //the arguments and the folder of create-vite reach npm: a missing folder fails before npm runs
    [Fact]
    public void CreateViteProject_WhenParentFolderDoesNotExist_FailsWithTheCommand()
    {
        // Act
        Result result = CreateSut().CreateViteProject(Path.Combine(_tempFolder, "Missing"), "appfront", true);

        // Assert
        Assert.True(result.IsFailure);
        Assert.StartsWith(
            "npm create --yes vite@latest appfront -- --template react-ts --eslint --no-interactive --no-immediate cannot be started: ",
            result.Error.Description, StringComparison.Ordinal);
    }

    //a real npm: a package from a local folder installs without the network, into devDependencies with saveDev
    [Fact]
    public void InstallPackages_WhenSaveDev_InstallsThePackageIntoDevDependencies()
    {
        // Arrange
        string front = Path.Combine(_tempFolder, "front");
        string library = Path.Combine(_tempFolder, "lib");
        Directory.CreateDirectory(front);
        Directory.CreateDirectory(library);
        File.WriteAllText(Path.Combine(front, "package.json"),
            """{ "name": "front", "version": "1.0.0", "private": true }""");
        File.WriteAllText(Path.Combine(library, "package.json"), """{ "name": "local-lib", "version": "1.0.0" }""");

        // Act
        Result result = CreateSut().InstallPackages(front, ["../lib"], true);

        // Assert
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Description : null);
        Assert.Equal([new FrontPackageDependency("devDependencies", "local-lib", "file:../lib")],
            FrontPackageJsonFile.ReadDependencies(File.ReadAllText(Path.Combine(front, "package.json"))));
    }

    //a real npm: npm ci installs exactly the lock file
    [Fact]
    public void CleanInstall_WhenLockFileExists_Succeeds()
    {
        // Arrange
        File.WriteAllText(Path.Combine(_tempFolder, "package.json"),
            """{ "name": "empty-front", "version": "1.0.0", "private": true }""");
        FrontPackagesCommands sut = CreateSut();
        Assert.True(sut.Install(_tempFolder).IsSuccess);

        // Act
        Result result = sut.CleanInstall(_tempFolder);

        // Assert
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Description : null);
    }

    [Fact]
    public void CleanInstall_WhenLockFileIsMissing_FailsWithTheCommand()
    {
        // Arrange
        File.WriteAllText(Path.Combine(_tempFolder, "package.json"),
            """{ "name": "empty-front", "version": "1.0.0", "private": true }""");

        // Act
        Result result = CreateSut().CleanInstall(_tempFolder);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("npm ci --no-audit --no-fund failed (ExitCode=1)", result.Error.Description);
    }

    //a real npm: stdout and stderr of the script reach the console as UTF-8 text
    [Fact]
    public void RunScript_WhenScriptSucceeds_ShowsBothOutputs()
    {
        // Arrange
        File.WriteAllText(Path.Combine(_tempFolder, "print.js"),
            "console.log('ქართული ტექსტი');\nconsole.error('error output');\n");
        File.WriteAllText(Path.Combine(_tempFolder, "package.json"),
            """{ "name": "printing-front", "private": true, "scripts": { "print": "node print.js" } }""");

        // Act
        Result result = CreateSut().RunScript(_tempFolder, "print");

        // Assert
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Description : null);
        string output = _consoleOutput.ToString();
        Assert.Contains("ქართული ტექსტი", output, StringComparison.Ordinal);
        Assert.Contains("error output", output, StringComparison.Ordinal);
    }

    //a real npm: a package.json without packages installs without the network and gets a lock file
    [Fact]
    public void Install_WhenPackageJsonHasNoPackages_CreatesTheLockFile()
    {
        // Arrange
        File.WriteAllText(Path.Combine(_tempFolder, "package.json"),
            """{ "name": "empty-front", "version": "1.0.0", "private": true }""");

        // Act
        Result result = CreateSut().Install(_tempFolder);

        // Assert
        Assert.True(result.IsSuccess, result.IsFailure ? result.Error.Description : null);
        Assert.True(File.Exists(Path.Combine(_tempFolder, "package-lock.json")));
    }

    //a real npm: the output of the script reaches the console and the exit code the result
    [Fact]
    public void RunScript_WhenScriptFails_ShowsItsOutputAndReturnsTheExitCode()
    {
        // Arrange
        File.WriteAllText(Path.Combine(_tempFolder, "package.json"), """
                                                                      {
                                                                        "name": "failing-front",
                                                                        "private": true,
                                                                        "scripts": { "fail": "node -e \"console.log('script output');process.exit(3)\"" }
                                                                      }
                                                                      """);

        // Act
        Result result = CreateSut().RunScript(_tempFolder, "fail");

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal("FrontCommandFailed", result.Error.Code);
        Assert.Equal("npm run fail failed (ExitCode=3)", result.Error.Description);
        Assert.Contains("script output", _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    private static FrontPackagesCommands CreateSut(HttpMessageHandler? handler = null, bool? isWindows = null)
    {
        return new FrontPackagesCommands(() => handler is null ? new HttpClient() : new HttpClient(handler, false),
            isWindows ?? OperatingSystem.IsWindows());
    }

    //a git working tree whose front (a subfolder, as AppFront\appfront) has committed package files
    private string CreateFrontRepository()
    {
        string repository = GitTestRepositories.InitRepository(Path.Combine(_tempFolder, "AppFront"));
        string front = Path.Combine(repository, "appfront");
        Directory.CreateDirectory(front);
        File.WriteAllText(Path.Combine(front, "package.json"), "{ \"name\": \"appfront\" }");
        GitTestRepositories.RunGit("-C", repository, "add", "--all");
        GitTestRepositories.RunGit("-C", repository, "commit", "-m", "Initial");
        return front;
    }
}
