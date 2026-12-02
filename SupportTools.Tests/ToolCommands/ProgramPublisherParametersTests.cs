using System;
using System.Globalization;
using System.IO;
using LibAppInstallWork.ToolCommands.ProgPublisher;
using Microsoft.Extensions.Logging.Abstractions;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.ToolCommands;

[Collection(ConsoleCaptureCollection.Name)]
public sealed class ProgramPublisherParametersTests : IDisposable
{
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly UpdaterTestEnvironment _environment = new();
    private readonly TextWriter _originalConsoleOutput;

    public ProgramPublisherParametersTests()
    {
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        _environment.Dispose();
    }

    [Fact]
    public void Create_WhenEverythingIsSpecified_ReturnsTheParametersWithTheReuseData()
    {
        // Arrange
        SupportToolsParameters parameters = _environment.Parameters;
        parameters.UploadTempExtension = ".tmp";

        // Act
        ProgramPublisherParameters? result = Create();

        // Assert
        Assert.NotNull(result);
        Assert.Equal(UpdaterTestEnvironment.Runtime, result.Runtime);
        Assert.Equal(UpdaterTestEnvironment.ProjectName, result.ProjectName);
        Assert.Equal(
            Path.Combine(_environment.ProjectFolder, "Repo", UpdaterTestEnvironment.ProjectName,
                $"{UpdaterTestEnvironment.ProjectName}.csproj"), result.MainProjectFileName);
        Assert.Same(_environment.ServerInfo, result.ServerInfo);
        Assert.Equal(parameters.PublisherWorkFolder, result.WorkFolder);
        Assert.Equal(".tmp", result.UploadTempExtension);
        Assert.Equal(UpdaterTestEnvironment.DateMask, result.DateMask);
        Assert.Same(parameters.FileStorages["Exchange"], result.FileStorageForExchange);
        Assert.Same(parameters.SmartSchemas["KeepNewest"], result.SmartSchemaForExchange);
        Assert.Same(parameters.SmartSchemas["KeepNewest"], result.SmartSchemaForLocal);
        Assert.Same(parameters.Projects[UpdaterTestEnvironment.ProjectName].RedundantFileNames,
            result.RedundantFileNames);
        Assert.True(result.CheckBeforeSave());
        Assert.Equal(["Srv-Prod"], result.BuiltPackageReuse.ServerEnvironmentPrefixes);
        Assert.Equal([Path.Combine(_environment.ProjectFolder, "Repo")], result.BuiltPackageReuse.GitFolders);
    }

    [Fact]
    public void Create_WhenTheProjectsParametersFileDateMaskIsSet_UsesIt()
    {
        // Arrange
        _environment.Parameters.Projects[UpdaterTestEnvironment.ProjectName].ParametersFileDateMask = "yyyyMMdd";

        // Act
        ProgramPublisherParameters? result = Create();

        // Assert
        Assert.Equal("yyyyMMdd", result?.DateMask);
    }

    [Fact]
    public void Create_WhenTheServerNameIsEmpty_ReturnsNull()
    {
        // Arrange
        _environment.ServerInfo.ServerName = " ";

        // Act & Assert
        AssertFails("Server name is not specified");
    }

    [Fact]
    public void Create_WhenTheMainProjectIsNotSpecified_ReturnsNull()
    {
        // Arrange
        _environment.Parameters.Projects[UpdaterTestEnvironment.ProjectName] = new ProjectModel
        {
            ProjectFolderName = _environment.ProjectFolder, GitProjectNames = ["Repo"]
        };

        // Act & Assert
        AssertFails($"Main project does not specified for {UpdaterTestEnvironment.ProjectName}");
    }

    [Fact]
    public void Create_WhenTheExchangeSmartSchemaIsNotSpecified_ReturnsNull()
    {
        // Arrange
        _environment.Parameters.SmartSchemaNameForExchange = " ";

        // Act & Assert
        AssertFails("SmartSchemaNameForLocal does not specified");
    }

    [Fact]
    public void Create_WhenTheLocalSmartSchemaIsNotSpecified_ReturnsNull()
    {
        // Arrange
        _environment.Parameters.SmartSchemaNameForLocal = null;

        // Act & Assert
        AssertFails("SmartSchemaNameForLocal does not specified");
    }

    [Fact]
    public void Create_WhenTheExchangeFileStorageIsNotSpecified_ReturnsNull()
    {
        // Arrange
        _environment.Parameters.FileStorageNameForExchange = string.Empty;

        // Act & Assert
        AssertFails("FileStorageNameForExchange does not specified");
    }

    [Fact]
    public void Create_WhenTheServerHasNoRuntime_ReturnsNull()
    {
        // Arrange
        _environment.Parameters.Servers[UpdaterTestEnvironment.ServerName].Runtime = " ";

        // Act & Assert
        AssertFails($"server.Runtime does not specified for server {UpdaterTestEnvironment.ServerName}");
    }

    [Fact]
    public void Create_WhenThePublisherWorkFolderIsNotSpecified_ReturnsNull()
    {
        // Arrange
        _environment.Parameters.PublisherWorkFolder = null;

        // Act & Assert
        AssertFails("supportToolsParameters.PublisherWorkFolder does not specified");
    }

    [Fact]
    public void Create_WhenNoParametersFileDateMaskIsSpecified_ReturnsNull()
    {
        // Arrange
        _environment.Parameters.ParametersFileDateMask = " ";

        // Act & Assert
        AssertFails("parametersFileDateMask does not specified");
    }

    [Fact]
    public void Create_WhenAReferencedRecordIsMissing_ReturnsNullWithTheExceptionsMessage()
    {
        // Arrange
        _environment.Parameters.Servers.Clear();

        // Act
        ProgramPublisherParameters? result = Create();

        // Assert
        Assert.Null(result);
        Assert.Contains("[ERROR]", _consoleOutput.ToString(), StringComparison.Ordinal);
        Assert.Contains(UpdaterTestEnvironment.ServerName, _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    private ProgramPublisherParameters? Create()
    {
        return ProgramPublisherParameters.Create(NullLogger.Instance, _environment.Parameters,
            UpdaterTestEnvironment.ProjectName, _environment.ServerInfo);
    }

    private void AssertFails(string expectedError)
    {
        ProgramPublisherParameters? result = Create();

        Assert.Null(result);
        Assert.Contains($"[ERROR] {expectedError}", _consoleOutput.ToString(), StringComparison.Ordinal);
    }
}
