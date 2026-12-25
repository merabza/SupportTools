using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using LibAppInstallWork.Models;
using LibAppInstallWork.ToolCommands;
using LibAppInstallWork.ToolCommands.ProgramUpdater;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibParameters;
using Xunit;

namespace SupportTools.Tests.ToolCommands;

//Program Updater of a plain program and of a service, end to end over UpdaterTestEnvironment: the package is reused
//(no dotnet), the settings file goes to a local exchange folder, the WebAgent is a fake
[Collection(ConsoleCaptureCollection.Name)]
public sealed class UpdaterToolCommandsTests : IDisposable
{
    private const string UpdatePath = "POST /projects/update";
    private const string UpdateServicePath = "POST /projects/updateservice";
    private const string GetVersionPath = "GET /projects/getversion/5051/v1";
    private const string GetSettingsVersionPath = "GET /projects/getappsettingsversion/5051/v1";

    //the WebAgent's answers: an installed version, and the archive's version already installed with ForceInstall off
    //(SupportTools#35: a success, so the client prints no error)
    private const string InstalledBody = "{\"Version\":\"1.0\",\"AlreadyInstalled\":false}";
    private const string AlreadyInstalledBody = "{\"Version\":\"1.0\",\"AlreadyInstalled\":true}";

    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly UpdaterTestEnvironment _environment = new();
    private readonly RecordingLogger _logger = new();
    private readonly TextWriter _originalConsoleOutput;

    public UpdaterToolCommandsTests()
    {
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
        _environment.AddPackage();
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        _environment.Dispose();
    }

    [Fact]
    public async Task ProgramUpdater_WhenTheInstallSucceeds_InstallsTheReusedPackage()
    {
        // Arrange
        _environment.WebAgent.Respond(UpdatePath, () => (HttpStatusCode.OK, InstalledBody));
        ProgramUpdaterToolCommand sut = await CreateProgramUpdater();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Contains(_environment.WebAgent.Requests, x => x.EndsWith("/projects/update", StringComparison.Ordinal));
        Assert.Contains(_logger.Messages,
            x => x.Message.EndsWith("build and upload skipped", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ProgramUpdater_WhenTheInstallFails_ReturnsFalse()
    {
        // Arrange
        _environment.WebAgent.Respond(UpdatePath, () => (HttpStatusCode.InternalServerError, string.Empty));
        ProgramUpdaterToolCommand sut = await CreateProgramUpdater();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
        Assert.Contains((LogLevel.Error, $"project {UpdaterTestEnvironment.ProjectName} not updated"),
            _logger.Messages);
    }

    [Fact]
    public async Task ProgramUpdater_WhenTheEnvironmentIsEmpty_FailsWithoutRequests()
    {
        // Arrange
        ProgramUpdaterToolCommand sut = await CreateProgramUpdater();
        _environment.ServerInfo.EnvironmentName = string.Empty;

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
        Assert.Empty(_environment.WebAgent.Requests);
        Assert.Contains((LogLevel.Error, "Environment  is empty"), _logger.Messages);
    }

    [Fact]
    public async Task ProgramUpdater_WhenThePackageStepFails_DoesNotInstall()
    {
        // Arrange
        ProgramUpdaterToolCommand sut = await CreateProgramUpdater();
        _environment.ServerInfo.ServerName = " ";

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
        Assert.Empty(_environment.WebAgent.Requests);
        Assert.Contains((LogLevel.Error, "Server name is not specified"), _logger.Messages);
    }

    [Fact]
    public async Task ServiceUpdater_WhenEverythingSucceeds_ChecksTheReusedPackagesVersionAndTheSettings()
    {
        // Arrange
        _environment.WebAgent.Respond(UpdateServicePath, () => (HttpStatusCode.OK, InstalledBody));
        _environment.WebAgent.Respond(GetVersionPath, () => (HttpStatusCode.OK, UpdaterTestEnvironment.PackageVersion));
        _environment.WebAgent.Respond(GetSettingsVersionPath,
            () => (HttpStatusCode.OK, _environment.UploadedSettingsVersion()));
        ServiceUpdaterToolCommand sut = await CreateServiceUpdater();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Equal(3, _environment.WebAgent.Requests.Count);
        Assert.EndsWith("/projects/updateservice", _environment.WebAgent.Requests[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task ServiceUpdater_WhenTheRunningVersionDiffers_FailsBeforeTheSettingsCheck()
    {
        // Arrange
        _environment.WebAgent.Respond(UpdateServicePath, () => (HttpStatusCode.OK, InstalledBody));
        _environment.WebAgent.Respond(GetVersionPath, () => (HttpStatusCode.OK, "0.0.0.0"));
        ServiceUpdaterToolCommand sut = await CreateServiceUpdater();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
        Assert.Equal(2, _environment.WebAgent.Requests.Count);
        Assert.Contains(
            (LogLevel.Error,
                $"project {UpdaterTestEnvironment.ProjectName}/{UpdaterTestEnvironment.EnvironmentName} version check failed"),
            _logger.Messages);
    }

    [Fact]
    public async Task ServiceUpdater_WhenTheEnvironmentIsEmpty_FailsWithoutRequests()
    {
        // Arrange
        ServiceUpdaterToolCommand sut = await CreateServiceUpdater();
        _environment.ServerInfo.EnvironmentName = string.Empty;

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
        Assert.Empty(_environment.WebAgent.Requests);
        Assert.Contains((LogLevel.Error, "Environment  is empty"), _logger.Messages);
    }

    [Fact]
    public async Task ServiceUpdater_WhenOpenPortIsOnAndNoPortIsFound_FailsBeforeThePackage()
    {
        // Arrange
        ServiceUpdaterToolCommand sut = await CreateServiceUpdater();
        _environment.ServerInfo.OpenPort = true;
        await File.WriteAllTextAsync(_environment.SettingsFileName, "{}");

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
        Assert.Empty(_environment.WebAgent.Requests);
        Assert.DoesNotContain(_logger.Messages,
            x => x.Message.EndsWith("build and upload skipped", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ServiceUpdater_WhenThePackageStepFails_DoesNotUploadTheSettings()
    {
        // Arrange
        ServiceUpdaterToolCommand sut = await CreateServiceUpdater();
        _environment.ServerInfo.ServerName = " ";

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
        Assert.Empty(_environment.WebAgent.Requests);
        Assert.Empty(Directory.GetFiles(_environment.ExchangeFolder, "*.json"));
    }

    [Fact]
    public async Task ServiceUpdater_WhenTheSettingsCannotBeUploaded_DoesNotInstall()
    {
        // Arrange
        ServiceUpdaterToolCommand sut = await CreateServiceUpdater();
        File.Delete(_environment.SettingsFileName);

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
        Assert.Empty(_environment.WebAgent.Requests);
    }

    [Fact]
    public async Task ServiceUpdater_WhenTheInstallFails_ReturnsFalse()
    {
        // Arrange
        _environment.WebAgent.Respond(UpdateServicePath, () => (HttpStatusCode.InternalServerError, string.Empty));
        ServiceUpdaterToolCommand sut = await CreateServiceUpdater();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
        Assert.Single(_environment.WebAgent.Requests);
        Assert.Contains(
            (LogLevel.Error,
                $"project {UpdaterTestEnvironment.ProjectName}/{UpdaterTestEnvironment.EnvironmentName} was not updated"),
            _logger.Messages);
    }

    [Fact]
    public async Task ProgramUpdater_WhenTheLatestVersionIsInstalledAndTheUserAgrees_InstallsAgainWithForceInstall()
    {
        // Arrange
        int calls = 0;
        _environment.WebAgent.Respond(UpdatePath,
            () => ++calls == 1 ? (HttpStatusCode.OK, AlreadyInstalledBody) : (HttpStatusCode.OK, InstalledBody));
        List<string> questions = [];
        ProgramUpdaterToolCommand sut = await CreateProgramUpdater(question =>
        {
            questions.Add(question);
            return true;
        });

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Equal(2, calls);
        Assert.Equal(
        [
            $"The latest version of {UpdaterTestEnvironment.ProjectName}/{UpdaterTestEnvironment.EnvironmentName} is already installed. Reinstall it?"
        ], questions);
        string[] bodies = UpdateBodies("/projects/update");
        Assert.Contains("\"ForceInstall\":false", bodies[0], StringComparison.Ordinal);
        Assert.Contains("\"ForceInstall\":true", bodies[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task ProgramUpdater_WhenTheLatestVersionIsInstalledAndTheUserRefuses_SucceedsWithoutReinstalling()
    {
        // Arrange
        _environment.WebAgent.Respond(UpdatePath, () => (HttpStatusCode.OK, AlreadyInstalledBody));
        ProgramUpdaterToolCommand sut = await CreateProgramUpdater(_ => false);

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Single(UpdateBodies("/projects/update"));
        Assert.Contains((LogLevel.Information, "Installation skipped"), _logger.Messages);
        Assert.DoesNotContain(_logger.Messages, x => x.Level == LogLevel.Error);
    }

    [Fact]
    public async Task ProgramUpdater_WhenTheLatestVersionIsInstalledAndNothingCanBeAsked_SucceedsWithoutReinstalling()
    {
        // Arrange
        _environment.WebAgent.Respond(UpdatePath, () => (HttpStatusCode.OK, AlreadyInstalledBody));
        ProgramUpdaterToolCommand sut = await CreateProgramUpdater();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Single(UpdateBodies("/projects/update"));
    }

    [Fact]
    public async Task ServiceUpdater_WhenTheLatestVersionIsInstalledAndTheUserRefuses_StillChecksTheRunningVersions()
    {
        // Arrange
        _environment.WebAgent.Respond(UpdateServicePath, () => (HttpStatusCode.OK, AlreadyInstalledBody));
        _environment.WebAgent.Respond(GetVersionPath, () => (HttpStatusCode.OK, UpdaterTestEnvironment.PackageVersion));
        _environment.WebAgent.Respond(GetSettingsVersionPath,
            () => (HttpStatusCode.OK, _environment.UploadedSettingsVersion()));
        ServiceUpdaterToolCommand sut = await CreateServiceUpdater(_ => false);

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        string[] bodies = UpdateBodies("/projects/updateservice");
        Assert.Single(bodies);
        Assert.Contains("\"ForceInstall\":false", bodies[0], StringComparison.Ordinal);
        Assert.Contains(_environment.WebAgent.Requests,
            x => x.EndsWith("/getversion/5051/v1", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ServiceUpdater_WhenTheInstallFailsWithAnotherError_DoesNotAsk()
    {
        // Arrange
        _environment.WebAgent.Respond(UpdateServicePath, () => (HttpStatusCode.InternalServerError, string.Empty));
        bool asked = false;
        ServiceUpdaterToolCommand sut = await CreateServiceUpdater(_ =>
        {
            asked = true;
            return true;
        });

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
        Assert.False(asked);
    }

    private string[] UpdateBodies(string pathEnd)
    {
        return
        [
            .. _environment.WebAgent.Requests
                .Select((request, index) => (request, body: _environment.WebAgent.Bodies[index]))
                .Where(x => x.request.EndsWith(pathEnd, StringComparison.Ordinal)).Select(x => x.body)
        ];
    }

    private async Task<ProgramUpdaterToolCommand> CreateProgramUpdater(Func<string, bool>? confirmReinstall = null)
    {
        var parameters = await ProgramUpdaterParameters.Create(_logger, _environment.Parameters,
            UpdaterTestEnvironment.ProjectName, _environment.ServerInfo, default);
        Assert.NotNull(parameters);
        return new ProgramUpdaterToolCommand("Test", _logger, _environment.CreateHttpClientFactory(), parameters,
            new Mock<IParametersManager>().Object, false, confirmReinstall);
    }

    private async Task<ServiceUpdaterToolCommand> CreateServiceUpdater(Func<string, bool>? confirmReinstall = null)
    {
        var parameters = await ServiceUpdaterParameters.Create(_logger, _environment.Parameters,
            UpdaterTestEnvironment.ProjectName, _environment.ServerInfo);
        Assert.NotNull(parameters);
        return new ServiceUpdaterToolCommand("Test", _logger, _environment.CreateHttpClientFactory(), parameters,
            new Mock<IParametersManager>().Object, false, confirmReinstall);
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
