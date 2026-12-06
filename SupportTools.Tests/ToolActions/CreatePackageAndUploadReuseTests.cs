using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using LibAppInstallWork.BuiltPackages;
using LibAppInstallWork.ToolActions;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibFileParameters.Models;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;
using Xunit;

namespace SupportTools.Tests.ToolActions;

//Program Updater: a package of a server with the same runtime and SPA env mode that is newer than the last commit of
//the project's gits is used instead of a new build. The gits are real throwaway repositories, the exchange storage is
//a local folder and the package holds a real assembly (xunit's) under the main project's DLL name
[Collection(ConsoleCaptureCollection.Name)]
public sealed class CreatePackageAndUploadReuseTests : IDisposable
{
    private const string DateMask = "yyyyMMddHHmmssfff";
    private const string Runtime = "linux-x64";
    private const string ProjectName = "MyApp";
    private const string OwnServerEnvironment = "Srv-Prod";
    private const string OtherServerEnvironment = "Other-Test";
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);

    private readonly string _exchangeFolder;
    private readonly string _gitFolder;
    private readonly RecordingLogger _logger = new();
    private readonly TextWriter _originalConsoleOutput;
    private readonly string _projectFileName;
    private readonly List<string> _publishCalls = [];
    private readonly string _tempFolder = Directory.CreateTempSubdirectory("SupportToolsTests_").FullName;
    private readonly string _workFolder;

    public CreatePackageAndUploadReuseTests()
    {
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);

        _gitFolder = GitTestRepositories.InitRepository(Path.Combine(_tempFolder, "Repo"));
        string projectFolder = Path.Combine(_gitFolder, ProjectName);
        Directory.CreateDirectory(projectFolder);
        _projectFileName = Path.Combine(projectFolder, $"{ProjectName}.csproj");
        File.WriteAllText(_projectFileName,
            "<Project><PropertyGroup><Version>2.3.4</Version></PropertyGroup></Project>");
        GitTestRepositories.RunGit("-C", _gitFolder, "add", "--all");
        GitTestRepositories.RunGit("-C", _gitFolder, "commit", "-m", "Initial");
        _workFolder = Path.Combine(_tempFolder, "Work");
        _exchangeFolder = Path.Combine(_tempFolder, "Exchange");
        Directory.CreateDirectory(_exchangeFolder);
    }

    private static string AssemblyFile => typeof(FactAttribute).Assembly.Location;

    private static string ExpectedVersion => AssemblyName.GetAssemblyName(AssemblyFile).Version!.ToString();

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        GitTestRepositories.DeleteFolder(_tempFolder);
    }

    [Fact]
    public async Task Run_WhenTheOwnPackageIsNewerThanTheLastCommit_SkipsTheBuild()
    {
        // Arrange
        string package = AddPackage(OwnServerEnvironment, DateTime.Now.AddHours(1));
        CreatePackageAndUpload sut = Create(Reuse());

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Empty(_publishCalls);
        Assert.Equal(ExpectedVersion, sut.AssemblyVersion);
        Assert.Equal([package], Directory.GetFiles(_exchangeFolder).Select(Path.GetFileName));
        Assert.Empty(Directory.GetFileSystemEntries(_workFolder));
        Assert.Contains(_logger.Messages,
            x => x.Message.StartsWith($"Package {package} (version {ExpectedVersion})", StringComparison.Ordinal) &&
                 x.Message.EndsWith("build skipped", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Run_WhenAnotherServersPackageIsTheNewest_UploadsItUnderThisServersNameWithItsDate()
    {
        // Arrange
        DateTime packageTime = DateTime.Now.AddHours(1);
        string oldOwnPackage = AddPackage(OwnServerEnvironment, DateTime.Now.AddDays(-3));
        string otherPackage = AddPackage(OtherServerEnvironment, packageTime);
        CreatePackageAndUpload sut = Create(Reuse(OwnServerEnvironment, OtherServerEnvironment));

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Empty(_publishCalls);
        Assert.Equal(ExpectedVersion, sut.AssemblyVersion);
        string copy = PackageName(OwnServerEnvironment, packageTime);
        string?[] files = [.. Directory.GetFiles(_exchangeFolder).Select(Path.GetFileName)];
        Assert.Contains(copy, files);
        Assert.Contains(otherPackage, files);
        //the old package of this server is pruned by the exchange smart schema
        Assert.DoesNotContain(oldOwnPackage, files);
        Assert.Contains((LogLevel.Information, $"Uploading {otherPackage} as {copy}..."), _logger.Messages);
        Assert.Equal(await File.ReadAllBytesAsync(Path.Combine(_exchangeFolder, otherPackage)),
            await File.ReadAllBytesAsync(Path.Combine(_exchangeFolder, copy)));
        Assert.Empty(Directory.GetFileSystemEntries(_workFolder));
    }

    [Fact]
    public async Task Run_WhenTheNewestPackageBelongsToAServerThatIsNotACandidate_Builds()
    {
        // Arrange
        AddPackage(OtherServerEnvironment, DateTime.Now.AddHours(1));

        // Act
        bool result = await Create(Reuse()).Run();

        // Assert
        Assert.True(result);
        Assert.Single(_publishCalls);
        Assert.Contains(
            (LogLevel.Information,
                "Building the package: no package of a server with the same runtime and SPA env mode"),
            _logger.Messages);
    }

    [Fact]
    public async Task Run_WhenTheCodeWasCommittedAfterThePackage_Builds()
    {
        // Arrange
        string package = AddPackage(OwnServerEnvironment, DateTime.Now.AddHours(-1));
        CreatePackageAndUpload sut = Create(Reuse());

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Single(_publishCalls);
        Assert.NotEqual(ExpectedVersion, sut.AssemblyVersion);
        Assert.Contains(_logger.Messages,
            x => x.Message.StartsWith("Building the package: the code was committed at", StringComparison.Ordinal) &&
                 x.Message.EndsWith($"after the package {package}", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Run_WhenAGitHasUncommittedChanges_Builds()
    {
        // Arrange
        AddPackage(OwnServerEnvironment, DateTime.Now.AddHours(1));
        await File.WriteAllTextAsync(Path.Combine(_gitFolder, "new.txt"), "x");

        // Act
        bool result = await Create(Reuse()).Run();

        // Assert
        Assert.True(result);
        Assert.Single(_publishCalls);
        Assert.Contains((LogLevel.Information, $"Building the package: {_gitFolder} has uncommitted changes"),
            _logger.Messages);
    }

    [Fact]
    public async Task Run_WhenAGitFolderIsMissing_Builds()
    {
        // Arrange
        AddPackage(OwnServerEnvironment, DateTime.Now.AddHours(1));
        string missingFolder = Path.Combine(_tempFolder, "Missing");

        // Act
        bool result = await Create(new BuiltPackageReuseParameters([OwnServerEnvironment], [_gitFolder, missingFolder],
            null, null)).Run();

        // Assert
        Assert.True(result);
        Assert.Single(_publishCalls);
        Assert.Contains((LogLevel.Information, $"Building the package: folder {missingFolder} does not exist"),
            _logger.Messages);
    }

    [Fact]
    public async Task Run_WhenTheGitFoldersAreNotKnown_Builds()
    {
        // Arrange
        AddPackage(OwnServerEnvironment, DateTime.Now.AddHours(1));

        // Act
        bool result =
            await Create(new BuiltPackageReuseParameters([OwnServerEnvironment], [], "the project has no gits", null))
                .Run();

        // Assert
        Assert.True(result);
        Assert.Single(_publishCalls);
        Assert.Contains((LogLevel.Information, "Building the package: the project has no gits"), _logger.Messages);
    }

    [Fact]
    public async Task Run_WhenThePackageHasNoMainDll_Builds()
    {
        // Arrange
        string package = AddPackage(OwnServerEnvironment, DateTime.Now.AddHours(1), "Other.dll");

        // Act
        bool result = await Create(Reuse()).Run();

        // Assert
        Assert.True(result);
        Assert.Single(_publishCalls);
        Assert.Contains((LogLevel.Warning, $"Building the package: cannot read the assembly version from {package}"),
            _logger.Messages);
        Assert.Empty(Directory.GetFileSystemEntries(_workFolder));
    }

    [Fact]
    public async Task Run_WhenTheProjectNamesItsAssembly_ReadsThatDll()
    {
        // Arrange
        await File.WriteAllTextAsync(_projectFileName,
            "<Project><PropertyGroup><AssemblyName>Named</AssemblyName></PropertyGroup></Project>");
        GitTestRepositories.RunGit("-C", _gitFolder, "commit", "-am", "Named");
        AddPackage(OwnServerEnvironment, DateTime.Now.AddHours(1), "Named.dll");
        CreatePackageAndUpload sut = Create(Reuse());

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Empty(_publishCalls);
        Assert.Equal(ExpectedVersion, sut.AssemblyVersion);
    }

    [Fact]
    public async Task Run_WithoutReuseParameters_AlwaysBuilds()
    {
        // Arrange
        AddPackage(OwnServerEnvironment, DateTime.Now.AddHours(1));

        // Act
        bool result = await Create(null).Run();

        // Assert
        Assert.True(result);
        Assert.Single(_publishCalls);
    }

    [Fact]
    public void SourceCodeLastChange_WhenTheGitsAreClean_ReturnsTheNewestCommitTime()
    {
        // Arrange
        string secondGit = GitTestRepositories.InitRepository(Path.Combine(_tempFolder, "Second"));
        File.WriteAllText(Path.Combine(secondGit, "a.txt"), "a");
        GitTestRepositories.RunGit("-C", secondGit, "add", "--all");
        CommitWithCommitterDate(secondGit, "2001-01-01T00:00:00Z");
        long newest = long.Parse(GitTestRepositories.RunGit("-C", _gitFolder, "log", "-1", "--format=%ct").Trim(),
            CultureInfo.InvariantCulture);

        // Act
        SourceCodeLastChange result = SourceCodeLastChange.Read([secondGit, _gitFolder], null);

        // Assert
        Assert.Null(result.Reason);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(newest).LocalDateTime, result.LastCommitTime);
    }

    [Fact]
    public void SourceCodeLastChange_WhenAFolderIsNotAGit_ReturnsAReason()
    {
        // Arrange
        string folder = Path.Combine(_tempFolder, "NotAGit");
        Directory.CreateDirectory(folder);

        // Act
        SourceCodeLastChange result = SourceCodeLastChange.Read([folder], null);

        // Assert
        Assert.Null(result.LastCommitTime);
        Assert.Equal($"cannot read the git status of {folder}", result.Reason);
    }

    [Fact]
    public void SourceCodeLastChange_WhenThereAreNoFolders_ReturnsAReason()
    {
        // Act
        SourceCodeLastChange result = SourceCodeLastChange.Read([], null);

        // Assert
        Assert.Equal("the project has no git folders", result.Reason);
    }

    [Fact]
    public async Task Run_WhenALaterCandidateHasNoPackage_KeepsTheEarlierCandidatesPackage()
    {
        // Arrange
        string package = AddPackage(OwnServerEnvironment, DateTime.Now.AddHours(1));
        CreatePackageAndUpload sut = Create(Reuse(OwnServerEnvironment, OtherServerEnvironment));

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Empty(_publishCalls);
        Assert.Equal([package], Directory.GetFiles(_exchangeFolder).Select(Path.GetFileName));
    }

    [Fact]
    public async Task Run_WhenTwoCandidatesHaveAPackageOfTheSameDate_TakesTheFirstOne()
    {
        // Arrange
        DateTime packageTime = DateTime.Now.AddHours(1);
        AddPackage(OwnServerEnvironment, packageTime);
        AddPackage(OtherServerEnvironment, packageTime);

        // Act
        bool result = await Create(Reuse(OwnServerEnvironment, OtherServerEnvironment)).Run();

        // Assert
        Assert.True(result);
        Assert.DoesNotContain(_logger.Messages, x => x.Message.StartsWith("Uploading", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Run_WhenThePackageIsAsOldAsTheLastCommit_Builds()
    {
        // Arrange
        long commitSeconds = long.Parse(
            GitTestRepositories.RunGit("-C", _gitFolder, "log", "-1", "--format=%ct").Trim(),
            CultureInfo.InvariantCulture);
        AddPackage(OwnServerEnvironment, DateTimeOffset.FromUnixTimeSeconds(commitSeconds).LocalDateTime);

        // Act
        bool result = await Create(Reuse()).Run();

        // Assert
        Assert.True(result);
        Assert.Single(_publishCalls);
    }

    [Fact]
    public async Task Run_WhenTheWorkFolderHoldsAnOldCopyUnderThisServersName_ReplacesIt()
    {
        // Arrange
        DateTime packageTime = DateTime.Now.AddHours(1);
        AddPackage(OtherServerEnvironment, packageTime);
        Directory.CreateDirectory(_workFolder);
        await File.WriteAllTextAsync(Path.Combine(_workFolder, PackageName(OwnServerEnvironment, packageTime)), "old");

        // Act
        bool result = await Create(Reuse(OwnServerEnvironment, OtherServerEnvironment)).Run();

        // Assert
        Assert.True(result);
        Assert.Empty(_publishCalls);
        Assert.Empty(Directory.GetFileSystemEntries(_workFolder));
    }

    [Fact]
    public async Task Run_WhenTheCopyCannotBeUploaded_Builds()
    {
        // Arrange
        DateTime packageTime = DateTime.Now.AddHours(1);
        AddPackage(OtherServerEnvironment, packageTime);
        string copy = PackageName(OwnServerEnvironment, packageTime);
        Directory.CreateDirectory(Path.Combine(_exchangeFolder, copy));

        // Act
        await Create(Reuse(OwnServerEnvironment, OtherServerEnvironment)).Run();

        // Assert
        Assert.Single(_publishCalls);
        Assert.Contains((LogLevel.Warning, $"Building the package: cannot upload {copy}"), _logger.Messages);
    }

    [Fact]
    public async Task Run_WhenThePackageCannotBeDownloaded_Builds()
    {
        // Arrange
        string package = AddPackage(OwnServerEnvironment, DateTime.Now.AddHours(1));
        await using (new FileStream(Path.Combine(_exchangeFolder, package), FileMode.Open, FileAccess.Read,
                         FileShare.None))
        {
            // Act
            await Create(Reuse()).Run();
        }

        // Assert
        Assert.Single(_publishCalls);
        Assert.Contains((LogLevel.Warning, $"Building the package: cannot download {package}"), _logger.Messages);
    }

    [Fact]
    public async Task Run_WhenTheExchangeStorageCannotBeOpened_Builds()
    {
        // Arrange
        string blockingFile = Path.Combine(_tempFolder, "AFile");
        await File.WriteAllTextAsync(blockingFile, "x");

        // Act
        await Create(Reuse(), Path.Combine(blockingFile, "Exchange")).Run();

        // Assert
        Assert.Single(_publishCalls);
        Assert.Contains(
            (LogLevel.Warning, "Building the package: cannot create the file manager of the exchange storage"),
            _logger.Messages);
    }

    [Fact]
    public async Task Run_WhenThePackagesDllIsNotAnAssembly_Builds()
    {
        // Arrange
        string fileName = PackageName(OwnServerEnvironment, DateTime.Now.AddHours(1));
        await using (ZipArchive archive =
                     await ZipFile.OpenAsync(Path.Combine(_exchangeFolder, fileName), ZipArchiveMode.Create))
        {
            await using StreamWriter writer = new(await archive.CreateEntry($"{ProjectName}.dll").OpenAsync());
            await writer.WriteAsync("not an assembly");
        }

        // Act
        await Create(Reuse()).Run();

        // Assert
        Assert.Single(_publishCalls);
        Assert.Contains((LogLevel.Warning, $"Building the package: cannot read the assembly version from {fileName}"),
            _logger.Messages);
    }

    [Fact]
    public async Task Run_WhenTheProjectsAssemblyNameIsBlank_ReadsTheDllOfTheProjectFile()
    {
        // Arrange
        await File.WriteAllTextAsync(_projectFileName,
            "<Project><PropertyGroup><AssemblyName> </AssemblyName></PropertyGroup></Project>");
        GitTestRepositories.RunGit("-C", _gitFolder, "commit", "-am", "Blank");
        AddPackage(OwnServerEnvironment, DateTime.Now.AddHours(1));
        CreatePackageAndUpload sut = Create(Reuse());

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Equal(ExpectedVersion, sut.AssemblyVersion);
    }

    [Fact]
    public void SourceCodeLastChange_WhenANewerCommitComesFirst_KeepsIt()
    {
        // Arrange
        string older = GitTestRepositories.InitRepository(Path.Combine(_tempFolder, "Older"));
        File.WriteAllText(Path.Combine(older, "a.txt"), "a");
        GitTestRepositories.RunGit("-C", older, "add", "--all");
        CommitWithCommitterDate(older, "2001-01-01T00:00:00Z");
        long newest = long.Parse(GitTestRepositories.RunGit("-C", _gitFolder, "log", "-1", "--format=%ct").Trim(),
            CultureInfo.InvariantCulture);

        // Act
        SourceCodeLastChange result = SourceCodeLastChange.Read([_gitFolder, older], null);

        // Assert
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(newest).LocalDateTime, result.LastCommitTime);
    }

    [Fact]
    public void SourceCodeLastChange_WhenAGitHasNoCommit_ReturnsAReason()
    {
        // Arrange
        string empty = GitTestRepositories.InitRepository(Path.Combine(_tempFolder, "Empty"));

        // Act
        SourceCodeLastChange result = SourceCodeLastChange.Read([empty], null);

        // Assert
        Assert.Equal($"cannot read the last commit of {empty}", result.Reason);
    }

    [Fact]
    public void SourceCodeLastChange_WhenGitCannotBeStarted_ReturnsAReason()
    {
        // Act
        SourceCodeLastChange result =
            SourceCodeLastChange.Read([_gitFolder], Path.Combine(_tempFolder, "missing-git.exe"));

        // Assert
        Assert.Equal($"cannot read the git status of {_gitFolder}", result.Reason);
    }

    //git commit with a fixed committer date (%ct), which --date does not change
    private static void CommitWithCommitterDate(string repository, string date)
    {
        var startInfo = new ProcessStartInfo("git") { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (string argument in new[] { "-C", repository, "commit", "-m", "Old", "--date", date })
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.Environment["GIT_COMMITTER_DATE"] = date;
        using Process git = Process.Start(startInfo)!;
        git.StandardOutput.ReadToEnd();
        git.StandardError.ReadToEnd();
        git.WaitForExit();
        Assert.Equal(0, git.ExitCode);
    }

    private static BuiltPackageReuseParameters Reuse(params string[] serverEnvironments)
    {
        return new BuiltPackageReuseParameters(
            serverEnvironments.Length == 0 ? [OwnServerEnvironment] : serverEnvironments, [], null, null);
    }

    private CreatePackageAndUpload Create(BuiltPackageReuseParameters? reuse, string? exchangeFolder = null)
    {
        //the git folders of the test repository, unless the test gives its own
        if (reuse is { GitFolders.Count: 0, GitFoldersError: null })
        {
            reuse = new BuiltPackageReuseParameters(reuse.ServerEnvironmentPrefixes, [_gitFolder], null, null);
        }

        return new CreatePackageAndUpload(_logger, ProjectName, _projectFileName,
            new ServerInfoModel { ServerName = "Srv", EnvironmentName = "Prod" }, _workFolder, DateMask, Runtime, [],
            "up", new FileStorageData { FileStoragePath = exchangeFolder ?? _exchangeFolder }, new SmartSchema(),
            new SmartSchema
            {
                LastPreserveCount = 1,
                Details = [new SmartSchemaDetail { PeriodType = EPeriodType.Day, PreserveCount = 1 }]
            }, _ => false, Publish, reuse);
    }

    private static string PackageName(string serverEnvironment, DateTime time)
    {
        return
            $"{serverEnvironment}-{ProjectName}-{Runtime}-{time.ToString(DateMask, CultureInfo.InvariantCulture)}.zip";
    }

    private string AddPackage(string serverEnvironment, DateTime time, string dllName = $"{ProjectName}.dll")
    {
        string fileName = PackageName(serverEnvironment, time);
        using ZipArchive archive = ZipFile.Open(Path.Combine(_exchangeFolder, fileName), ZipArchiveMode.Create);
        archive.CreateEntryFromFile(AssemblyFile, dllName);
        archive.CreateEntry("appsettings.json");
        return fileName;
    }

    private bool Publish(string runtime, string outputFolderPath, string projectFileName, string assemblyVersion,
        string? spaMode)
    {
        _publishCalls.Add(outputFolderPath);
        File.WriteAllText(Path.Combine(outputFolderPath, $"{ProjectName}.dll"), "new");
        return true;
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
}
