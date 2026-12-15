using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using LibAppInstallWork.ToolCommands.HtmlDownloader;
using LibAppInstallWork.ToolCommands.HtmlUpdater;
using Microsoft.Extensions.Logging;
using Moq;
using Newtonsoft.Json;
using ParametersManagement.LibParameters;
using SupportToolsData;
using SupportToolsData.Models;
using ToolsManagement.Installer.Html;
using WebAgentContracts.WebAgentProjectsApiContracts.V1.Responses;
using Xunit;

namespace SupportTools.Tests.ToolCommands;

//Download Html end to end over UpdaterTestEnvironment: the fake WebAgent "uploads" the server's archive into the local
//exchange folder and returns its name; the local public_html is backed up there and then mirrors the archive
[Collection(ConsoleCaptureCollection.Name)]
public sealed class HtmlDownloaderToolCommandTests : IDisposable
{
    private const string DownloadHtmlPath = "POST /projects/downloadhtml";
    private const string DeployFolder = "/home/corpora/public_html";

    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly UpdaterTestEnvironment _environment = new();
    private readonly ILogger _logger = new Mock<ILogger>().Object;
    private readonly TextWriter _originalConsoleOutput;
    private readonly string _publicHtmlFolder;

    private readonly string _serverPrefix = HtmlDownloader.GetDownloadArchivePrefix(UpdaterTestEnvironment.ServerName,
        UpdaterTestEnvironment.EnvironmentName, UpdaterTestEnvironment.ProjectName);

    public HtmlDownloaderToolCommandTests()
    {
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
        ProjectModel project = _environment.Parameters.Projects[UpdaterTestEnvironment.ProjectName];
        _environment.Parameters.Projects[UpdaterTestEnvironment.ProjectName] = new ProjectModel
        {
            ProjectType = EProjectType.IsHtml,
            ProjectFolderName = project.ProjectFolderName,
            GitProjectNames = project.GitProjectNames,
            ServerInfos = project.ServerInfos
        };
        _environment.ServerInfo.HtmlDeployFolder = DeployFolder;
        _publicHtmlFolder =
            Path.Combine(_environment.ProjectFolder, "Repo", HtmlUpdaterParameters.PublicHtmlFolderName);
        Directory.CreateDirectory(Path.Combine(_publicHtmlFolder, "images"));
        File.WriteAllText(Path.Combine(_publicHtmlFolder, "index.html"), "local");
        File.WriteAllText(Path.Combine(_publicHtmlFolder, "images", "logo.png"), "png");
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        _environment.Dispose();
    }

    [Fact]
    public async Task Run_WhenTheServerArchives_BacksUpTheLocalFilesAndMirrorsTheServerFiles()
    {
        // Arrange
        string serverArchiveName = RespondWithServerArchive(("index.html", "server"), ("about.html", "about"));
        HtmlDownloaderToolCommand sut = await CreateSut();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Equal(["about.html", "index.html"],
            Directory.GetFileSystemEntries(_publicHtmlFolder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal("server", await File.ReadAllTextAsync(Path.Combine(_publicHtmlFolder, "index.html")));
        Assert.True(File.Exists(Path.Combine(_environment.ExchangeFolder, serverArchiveName)));
        string backup = Assert.Single(Directory.GetFiles(_environment.ExchangeFolder,
            $"{HtmlDownloader.GetLocalBackupPrefix(Environment.MachineName, UpdaterTestEnvironment.ProjectName)}*.zip"));
        await using (ZipArchive zip = await ZipFile.OpenReadAsync(backup))
        {
            Assert.Equal(["images/logo.png", "index.html"],
                zip.Entries.Select(x => x.FullName.Replace('\\', '/')).Order(StringComparer.Ordinal));
        }

        Assert.Empty(Directory.GetFileSystemEntries(_environment.Parameters.PublisherWorkFolder!));
    }

    //the local stats and awstats are neither deleted nor overwritten, the server's copies (an older WebAgent still
    //archives them) are not taken, and the local backup leaves them out
    [Fact]
    public async Task Run_LeavesTheLocalServerGeneratedFoldersUntouched()
    {
        // Arrange
        Directory.CreateDirectory(Path.Combine(_publicHtmlFolder, "stats"));
        await File.WriteAllTextAsync(Path.Combine(_publicHtmlFolder, "stats", ".htaccess"), "local auth");
        await File.WriteAllTextAsync(Path.Combine(_publicHtmlFolder, "stats", "webalizer.hist"), "local");
        Directory.CreateDirectory(Path.Combine(_publicHtmlFolder, "awstats"));
        await File.WriteAllTextAsync(Path.Combine(_publicHtmlFolder, "awstats", "index.html"), "local awstats");
        RespondWithServerArchive(("index.html", "server"), ("stats/webalizer.hist", "server"),
            ("stats/usage.html", "server"));
        HtmlDownloaderToolCommand sut = await CreateSut();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Equal(["awstats", "index.html", "stats"],
            Directory.GetFileSystemEntries(_publicHtmlFolder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal("server", await File.ReadAllTextAsync(Path.Combine(_publicHtmlFolder, "index.html")));
        Assert.Equal([".htaccess", "webalizer.hist"],
            Directory.GetFileSystemEntries(Path.Combine(_publicHtmlFolder, "stats")).Select(Path.GetFileName)
                .Order(StringComparer.Ordinal));
        Assert.Equal("local auth", await File.ReadAllTextAsync(Path.Combine(_publicHtmlFolder, "stats", ".htaccess")));
        Assert.Equal("local", await File.ReadAllTextAsync(Path.Combine(_publicHtmlFolder, "stats", "webalizer.hist")));
        Assert.Equal("local awstats",
            await File.ReadAllTextAsync(Path.Combine(_publicHtmlFolder, "awstats", "index.html")));
        string backup = Assert.Single(Directory.GetFiles(_environment.ExchangeFolder,
            $"{HtmlDownloader.GetLocalBackupPrefix(Environment.MachineName, UpdaterTestEnvironment.ProjectName)}*.zip"));
        await using ZipArchive zip = await ZipFile.OpenReadAsync(backup);
        Assert.Equal(["images/logo.png", "index.html"],
            zip.Entries.Select(x => x.FullName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Run_WhenTheLocalFolderIsEmpty_MakesNoBackup()
    {
        // Arrange
        Directory.Delete(_publicHtmlFolder, true);
        Directory.CreateDirectory(_publicHtmlFolder);
        RespondWithServerArchive(("index.html", "server"));
        HtmlDownloaderToolCommand sut = await CreateSut();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Equal("server", await File.ReadAllTextAsync(Path.Combine(_publicHtmlFolder, "index.html")));
        Assert.Equal([_serverPrefix],
            Directory.GetFiles(_environment.ExchangeFolder).Select(x => Path.GetFileName(x)[.._serverPrefix.Length]));
    }

    //Download Html creates public_html in the only git of the project
    [Fact]
    public async Task Run_WhenPublicHtmlIsMissing_CreatesItAndMakesNoBackup()
    {
        // Arrange
        Directory.Delete(_publicHtmlFolder, true);
        RespondWithServerArchive(("index.html", "server"));
        HtmlDownloaderToolCommand sut = await CreateSut();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Equal("server", await File.ReadAllTextAsync(Path.Combine(_publicHtmlFolder, "index.html")));
        Assert.Equal([_serverPrefix],
            Directory.GetFiles(_environment.ExchangeFolder).Select(x => Path.GetFileName(x)[.._serverPrefix.Length]));
    }

    [Fact]
    public async Task Run_WhenTheWebAgentFails_KeepsTheLocalFiles()
    {
        // Arrange
        _environment.WebAgent.Respond(DownloadHtmlPath, () => (HttpStatusCode.InternalServerError, string.Empty));
        HtmlDownloaderToolCommand sut = await CreateSut();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
        AssertLocalFilesAreKept();
        Assert.Empty(Directory.GetFiles(_environment.ExchangeFolder));
    }

    //a damaged archive fails before the backup, so neither public_html nor the exchange storage changes
    [Fact]
    public async Task Run_WhenTheArchiveIsDamaged_KeepsTheLocalFilesAndMakesNoBackup()
    {
        // Arrange
        string name = $"{_serverPrefix}20261204000000000.zip";
        _environment.WebAgent.Respond(DownloadHtmlPath, () =>
        {
            File.WriteAllText(Path.Combine(_environment.ExchangeFolder, name), "not a zip");
            return (HttpStatusCode.OK, Serialize(name));
        });
        HtmlDownloaderToolCommand sut = await CreateSut();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
        AssertLocalFilesAreKept();
        Assert.Equal([name], Directory.GetFiles(_environment.ExchangeFolder).Select(Path.GetFileName));
        Assert.Empty(Directory.GetFileSystemEntries(_environment.Parameters.PublisherWorkFolder!));
    }

    //the archive name comes from the server and must not lead out of the work folder
    [Theory]
    [InlineData("../outside.zip")]
    [InlineData("sub/archive.zip")]
    [InlineData("")]
    public async Task Run_WhenTheServerReturnsAWrongName_Fails(string name)
    {
        // Arrange
        _environment.WebAgent.Respond(DownloadHtmlPath, () => (HttpStatusCode.OK, Serialize(name)));
        HtmlDownloaderToolCommand sut = await CreateSut();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
        AssertLocalFilesAreKept();
    }

    private void AssertLocalFilesAreKept()
    {
        Assert.Equal("local", File.ReadAllText(Path.Combine(_publicHtmlFolder, "index.html")));
        Assert.True(File.Exists(Path.Combine(_publicHtmlFolder, "images", "logo.png")));
    }

    private string RespondWithServerArchive(params (string Name, string Content)[] files)
    {
        string name = $"{_serverPrefix}20261204000000000.zip";
        _environment.WebAgent.Respond(DownloadHtmlPath, () =>
        {
            string content = Directory.CreateDirectory(Path.Combine(_environment.ProjectFolder, "ServerHtml")).FullName;
            foreach ((string fileName, string fileContent) in files)
            {
                string path = Path.Combine(content, fileName);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, fileContent);
            }

            ZipFile.CreateFromDirectory(content, Path.Combine(_environment.ExchangeFolder, name));
            return (HttpStatusCode.OK, Serialize(name));
        });
        return name;
    }

    private string Serialize(string name)
    {
        return JsonConvert.SerializeObject(new HtmlArchiveFileParameters(name, _serverPrefix,
            UpdaterTestEnvironment.DateMask, ".zip"));
    }

    private async Task<HtmlDownloaderToolCommand> CreateSut()
    {
        var parameters = await HtmlUpdaterParameters.Create(_environment.Parameters, UpdaterTestEnvironment.ProjectName,
            _environment.ServerInfo, true);
        Assert.NotNull(parameters);
        return new HtmlDownloaderToolCommand("Test", _logger, _environment.CreateHttpClientFactory(), parameters,
            new Mock<IParametersManager>().Object);
    }
}
