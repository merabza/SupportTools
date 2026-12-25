using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using LibAppInstallWork.BuiltPackages;
using LibAppInstallWork.ToolCommands.HtmlUpdater;
using LibAppInstallWork.ToolCommands.MaintenancePage;
using LibGitData.Models;
using Microsoft.Extensions.Logging;
using Moq;
using Newtonsoft.Json.Linq;
using ParametersManagement.LibParameters;
using SupportToolsData.Models;
using Xunit;
using GitProjectsModel = LibGitData.Models.GitProjects;

namespace SupportTools.Tests.ToolCommands;

//Turn On / Turn Off Maintenance Page over UpdaterTestEnvironment: the fake handler answers both as the WebAgent and as
//the site
[Collection(ConsoleCaptureCollection.Name)]
public sealed class MaintenancePageToolCommandTests : IDisposable
{
    private const string Domain = "app.example.ge";
    private const string TurnOnPath = "POST /projects/turnonmaintenancepage";
    private const string TurnOffPath = $"POST /projects/turnoffmaintenancepage/{Domain}";
    private const string SitePath = "GET /";
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly UpdaterTestEnvironment _environment = new();
    private readonly TextWriter _originalConsoleOutput;
    private readonly string _pageFileName;
    private readonly ProjectModel _project;

    public MaintenancePageToolCommandTests()
    {
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
        _project = _environment.Parameters.Projects[UpdaterTestEnvironment.ProjectName];
        _project.GitProjectNames.Add("Maintenance");
        _project.MaintenanceGitName = "Maintenance";
        _environment.Parameters.Gits["Maintenance"] = new GitDataModel { GitProjectFolderName = "MaintenanceFolder" };
        _environment.ServerInfo.SiteDomain = Domain;
        string publicHtml = Path.Combine(_environment.ProjectFolder, "MaintenanceFolder",
            HtmlUpdaterParameters.PublicHtmlFolderName);
        Directory.CreateDirectory(publicHtml);
        _pageFileName = Path.Combine(publicHtml, "index.html");
        File.WriteAllText(_pageFileName, "<h1>მალე</h1>");
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        _environment.Dispose();
    }

    [Fact]
    public async Task Run_TurnOn_SendsThePageAndChecksTheSite()
    {
        Respond(TurnOnPath, HttpStatusCode.OK);
        Respond(SitePath, HttpStatusCode.ServiceUnavailable);

        Assert.True(await Run(true));

        int index = _environment.WebAgent.Requests.FindIndex(x =>
            x.EndsWith("/turnonmaintenancepage", StringComparison.Ordinal));
        JObject body = JObject.Parse(_environment.WebAgent.Bodies[index]);
        Assert.Equal(Domain, body.Value<string>("SiteDomain"));
        Assert.Equal("<h1>მალე</h1>", body.Value<string>("PageContent"));
    }

    [Fact]
    public async Task Run_TurnOff_NeedsNoPageAndChecksTheSite()
    {
        File.Delete(_pageFileName);
        _project.MaintenanceGitName = null;
        Respond(TurnOffPath, HttpStatusCode.OK);
        Respond(SitePath, HttpStatusCode.OK);

        Assert.True(await Run(false));
    }

    //the first Turn On reloads nginx in the background: its old process may answer a few more requests
    [Fact]
    public async Task Run_TurnOnWhenTheOldNginxProcessStillAnswers_WaitsForThePage()
    {
        int siteRequests = 0;
        Respond(TurnOnPath, HttpStatusCode.OK);
        _environment.WebAgent.Respond(SitePath,
            () => (++siteRequests < 3 ? HttpStatusCode.OK : HttpStatusCode.ServiceUnavailable, string.Empty));

        Assert.True(await Run(true));
        Assert.Equal(3, siteRequests);
        Assert.DoesNotContain("The server switched", _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    //the server has done its part, but the site does not show it: the tool must not report success
    [Theory]
    [InlineData(true, HttpStatusCode.OK)]
    [InlineData(false, HttpStatusCode.ServiceUnavailable)]
    [InlineData(false, HttpStatusCode.BadGateway)]
    public async Task Run_WhenTheSiteAnswersSomethingElse_ReturnsFalse(bool turnOn, HttpStatusCode siteStatus)
    {
        Respond(TurnOnPath, HttpStatusCode.OK);
        Respond(TurnOffPath, HttpStatusCode.OK);
        Respond(SitePath, siteStatus);

        Assert.False(await Run(turnOn));
        Assert.Contains($"answers {(int)siteStatus}", _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Run_WhenTheWebAgentFails_ReturnsFalseAndDoesNotAskTheSite(bool turnOn)
    {
        Assert.False(await Run(turnOn));
        Assert.DoesNotContain("GET /", _environment.WebAgent.Requests);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("https://app.example.ge")]
    public async Task Create_WrongSiteDomain_ReturnsNull(string? siteDomain)
    {
        _environment.ServerInfo.SiteDomain = siteDomain;

        Assert.Null(await CreateParameters(true));
        Assert.Null(await CreateParameters(false));
    }

    [Fact]
    public async Task Create_TrimsTheSiteDomain()
    {
        _environment.ServerInfo.SiteDomain = $" {Domain} ";

        Assert.Equal(Domain, (await CreateParameters(false))!.SiteDomain);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("NotAGitOfTheProject")]
    public async Task Create_TurnOnWithWrongGit_ReturnsNull(string? gitName)
    {
        _project.MaintenanceGitName = gitName;

        Assert.Null(await CreateParameters(true));
    }

    [Fact]
    public async Task Create_TurnOnWithoutThePageFile_ReturnsNull()
    {
        File.Delete(_pageFileName);

        Assert.Null(await CreateParameters(true));
    }

    //the maintenance git has a public_html too, but it is not the site and not the code of the package
    [Fact]
    public void MaintenanceGit_IsNotTheSiteAndDoesNotCauseABuild()
    {
        (string? folder, _) = HtmlUpdaterParameters.FindPublicHtmlFolder(_environment.Parameters,
            UpdaterTestEnvironment.ProjectName);
        IReadOnlyList<string> gitFolders = BuiltPackageReuseParameters.Create(_environment.Parameters,
            UpdaterTestEnvironment.ProjectName, _project,
            GitProjectsModel.Create(null, _environment.Parameters.GitProjects)).GitFolders;

        Assert.Null(folder);
        Assert.Equal("Repo", Path.GetFileName(Assert.Single(gitFolders)));
    }

    [Fact]
    public void RemoveGit_MaintenanceGit_ClearsTheField()
    {
        _project.RemoveGit("Repo");
        Assert.Equal("Maintenance", _project.MaintenanceGitName);

        _project.RemoveGit("Maintenance");
        Assert.Null(_project.MaintenanceGitName);
        Assert.Empty(_project.GitProjectNames);
    }

    private void Respond(string path, HttpStatusCode statusCode)
    {
        _environment.WebAgent.Respond(path, () => (statusCode, string.Empty));
    }

    private ValueTask<MaintenancePageParameters?> CreateParameters(bool turnOn)
    {
        return MaintenancePageParameters.Create(_environment.Parameters, UpdaterTestEnvironment.ProjectName,
            _environment.ServerInfo, turnOn);
    }

    private async Task<bool> Run(bool turnOn)
    {
        MaintenancePageParameters parameters = (await CreateParameters(turnOn))!;
        var sut = new MaintenancePageToolCommand(new Mock<ILogger>().Object, _environment.CreateHttpClientFactory(),
            parameters, new Mock<IParametersManager>().Object, TimeSpan.Zero);
        return await sut.Run();
    }
}
