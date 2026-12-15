using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using LibAppInstallWork.ToolCommands.HtmlUpdater;
using LibGitData.Models;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibParameters;
using SupportToolsData;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.ToolCommands;

//Update Html end to end over UpdaterTestEnvironment: public_html of the project's git is zipped into the local exchange
//folder, then the fake WebAgent is asked to update the html
[Collection(ConsoleCaptureCollection.Name)]
public sealed class HtmlUpdaterToolCommandTests : IDisposable
{
    private const string UpdateHtmlPath = "POST /projects/updatehtml";
    private const string DeployFolder = "/home/corpora/public_html";

    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly UpdaterTestEnvironment _environment = new();
    private readonly ILogger _logger = new Mock<ILogger>().Object;
    private readonly TextWriter _originalConsoleOutput;
    private readonly string _publicHtmlFolder;

    public HtmlUpdaterToolCommandTests()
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
        File.WriteAllText(Path.Combine(_publicHtmlFolder, "index.html"), "<html />");
        File.WriteAllText(Path.Combine(_publicHtmlFolder, "images", "logo.png"), "png");
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        _environment.Dispose();
    }

    [Fact]
    public async Task Run_WhenTheWebAgentUpdates_UploadsTheArchiveAndAsksForTheUpdate()
    {
        // Arrange
        _environment.WebAgent.Respond(UpdateHtmlPath, () => (HttpStatusCode.OK, string.Empty));
        HtmlUpdaterToolCommand sut = await CreateSut();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Contains(_environment.WebAgent.Requests,
            x => x.EndsWith("/projects/updatehtml", StringComparison.Ordinal));
        string archive = Assert.Single(Directory.GetFiles(_environment.ExchangeFolder,
            $"{UpdaterTestEnvironment.ServerName}-{UpdaterTestEnvironment.EnvironmentName}-{UpdaterTestEnvironment.ProjectName}-html-*.zip"));
        await using ZipArchive zip = await ZipFile.OpenReadAsync(archive);
        Assert.Equal(["images/logo.png", "index.html"],
            zip.Entries.Select(x => x.FullName.Replace('\\', '/')).Order(StringComparer.Ordinal));
        Assert.Empty(Directory.GetFiles(_environment.Parameters.PublisherWorkFolder!, "*.zip"));
    }

    //the local copies of the server's stats and awstats are stale: they are left out of the archive and stay here
    [Fact]
    public async Task Run_LeavesServerGeneratedFoldersOutOfTheArchive()
    {
        // Arrange
        Directory.CreateDirectory(Path.Combine(_publicHtmlFolder, "stats"));
        await File.WriteAllTextAsync(Path.Combine(_publicHtmlFolder, "stats", "webalizer.hist"), "stale");
        Directory.CreateDirectory(Path.Combine(_publicHtmlFolder, "awstats"));
        await File.WriteAllTextAsync(Path.Combine(_publicHtmlFolder, "awstats", "index.html"), "stale");
        _environment.WebAgent.Respond(UpdateHtmlPath, () => (HttpStatusCode.OK, string.Empty));
        HtmlUpdaterToolCommand sut = await CreateSut();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        string archive = Assert.Single(Directory.GetFiles(_environment.ExchangeFolder,
            $"{UpdaterTestEnvironment.ServerName}-{UpdaterTestEnvironment.EnvironmentName}-{UpdaterTestEnvironment.ProjectName}-html-*.zip"));
        await using (ZipArchive zip = await ZipFile.OpenReadAsync(archive))
        {
            Assert.Equal(["images/logo.png", "index.html"],
                zip.Entries.Select(x => x.FullName).Order(StringComparer.Ordinal));
        }

        Assert.Equal("stale", await File.ReadAllTextAsync(Path.Combine(_publicHtmlFolder, "stats", "webalizer.hist")));
        Assert.Equal("stale", await File.ReadAllTextAsync(Path.Combine(_publicHtmlFolder, "awstats", "index.html")));
    }

    [Fact]
    public async Task Run_WhenTheWebAgentFails_ReturnsFalse()
    {
        // Arrange
        _environment.WebAgent.Respond(UpdateHtmlPath, () => (HttpStatusCode.InternalServerError, string.Empty));
        HtmlUpdaterToolCommand sut = await CreateSut();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
    }

    [Fact]
    public async Task Create_WhenHtmlDeployFolderIsEmpty_ReturnsNull()
    {
        _environment.ServerInfo.HtmlDeployFolder = " ";

        Assert.Null(await HtmlUpdaterParameters.Create(_environment.Parameters, UpdaterTestEnvironment.ProjectName,
            _environment.ServerInfo));
    }

    [Fact]
    public void FindPublicHtmlFolder_WhenOneGitHasIt_ReturnsIt()
    {
        (string? folder, string? error) =
            HtmlUpdaterParameters.FindPublicHtmlFolder(_environment.Parameters, UpdaterTestEnvironment.ProjectName);

        Assert.Equal((_publicHtmlFolder, null), (folder, error));
    }

    [Fact]
    public void FindPublicHtmlFolder_WhenNoGitHasIt_ReturnsAnError()
    {
        Directory.Delete(_publicHtmlFolder, true);

        (string? folder, string? error) =
            HtmlUpdaterParameters.FindPublicHtmlFolder(_environment.Parameters, UpdaterTestEnvironment.ProjectName);

        Assert.Null(folder);
        Assert.NotNull(error);
        Assert.False(Directory.Exists(_publicHtmlFolder));
    }

    [Fact]
    public void FindPublicHtmlFolder_CreateIfMissing_WhenTheOnlyGitHasNone_CreatesIt()
    {
        Directory.Delete(_publicHtmlFolder, true);

        (string? folder, string? error) = HtmlUpdaterParameters.FindPublicHtmlFolder(_environment.Parameters,
            UpdaterTestEnvironment.ProjectName, true);

        Assert.Equal((_publicHtmlFolder, null), (folder, error));
        Assert.True(Directory.Exists(_publicHtmlFolder));
    }

    [Fact]
    public void FindPublicHtmlFolder_CreateIfMissing_WhenTheGitFolderIsMissing_ReturnsAnError()
    {
        _environment.Parameters.Gits["Repo"].GitProjectFolderName = "Missing";
        string missingGitFolder = Path.Combine(_environment.ProjectFolder, "Missing");

        (string? folder, string? error) = HtmlUpdaterParameters.FindPublicHtmlFolder(_environment.Parameters,
            UpdaterTestEnvironment.ProjectName, true);

        Assert.Null(folder);
        Assert.NotNull(error);
        Assert.False(Directory.Exists(missingGitFolder));
    }

    [Fact]
    public void FindPublicHtmlFolder_CreateIfMissing_WhenTheProjectHasTwoGits_ReturnsAnError()
    {
        // Arrange
        Directory.Delete(_publicHtmlFolder, true);
        _environment.Parameters.Gits["Other"] = new GitDataModel { GitProjectFolderName = "Other" };
        _environment.Parameters.Projects[UpdaterTestEnvironment.ProjectName].GitProjectNames.Add("Other");

        // Act
        (string? folder, string? error) = HtmlUpdaterParameters.FindPublicHtmlFolder(_environment.Parameters,
            UpdaterTestEnvironment.ProjectName, true);

        // Assert
        Assert.Null(folder);
        Assert.NotNull(error);
        Assert.False(Directory.Exists(_publicHtmlFolder));
    }

    [Fact]
    public void FindPublicHtmlFolder_WhenTwoGitsHaveIt_ReturnsAnError()
    {
        // Arrange
        _environment.Parameters.Gits["Other"] = new GitDataModel { GitProjectFolderName = "Other" };
        _environment.Parameters.Projects[UpdaterTestEnvironment.ProjectName].GitProjectNames.Add("Other");
        Directory.CreateDirectory(Path.Combine(_environment.ProjectFolder, "Other",
            HtmlUpdaterParameters.PublicHtmlFolderName));

        // Act
        (string? folder, string? error) =
            HtmlUpdaterParameters.FindPublicHtmlFolder(_environment.Parameters, UpdaterTestEnvironment.ProjectName);

        // Assert
        Assert.Null(folder);
        Assert.NotNull(error);
    }

    private async Task<HtmlUpdaterToolCommand> CreateSut()
    {
        var parameters = await HtmlUpdaterParameters.Create(_environment.Parameters, UpdaterTestEnvironment.ProjectName,
            _environment.ServerInfo);
        Assert.NotNull(parameters);
        return new HtmlUpdaterToolCommand("Test", _logger, _environment.CreateHttpClientFactory(), parameters,
            new Mock<IParametersManager>().Object);
    }
}
