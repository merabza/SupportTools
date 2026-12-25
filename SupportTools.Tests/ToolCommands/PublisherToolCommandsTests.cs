using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using LibAppInstallWork.ToolCommands;
using LibAppInstallWork.ToolCommands.AppSettingsEncoder;
using LibAppInstallWork.ToolCommands.AppSettingsPreparer;
using LibAppInstallWork.ToolCommands.ProgPublisher;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ParametersManagement.LibParameters;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.ToolCommands;

//Prog Publisher of a plain program and of a service over UpdaterTestEnvironment, whose package is newer than the last
//commit: the user is asked about the rebuild. The answer is always no here, because yes runs the real dotnet
[Collection(ConsoleCaptureCollection.Name)]
public sealed class PublisherToolCommandsTests : IDisposable
{
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly UpdaterTestEnvironment _environment = new();
    private readonly TextWriter _originalConsoleOutput = Console.Out;
    private readonly string _package;
    private readonly List<string> _questions = [];

    public PublisherToolCommandsTests()
    {
        Console.SetOut(_consoleOutput);
        _package = _environment.AddPackage();
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        _environment.Dispose();
    }

    [Fact]
    public async Task ProgramPublisher_WhenTheRebuildIsRefused_KeepsThePackage()
    {
        // Arrange
        var sut = new ProgramPublisherToolCommand(NullLogger.Instance, CreatePublisherParameters(),
            Mock.Of<IParametersManager>(), RefuseRebuild);

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.StartsWith($"Package {_package} ", Assert.Single(_questions), StringComparison.Ordinal);
        Assert.Equal([_package], Directory.GetFiles(_environment.ExchangeFolder).Select(Path.GetFileName));
    }

    [Fact]
    public async Task ServicePublisher_WhenTheRebuildIsRefused_StillUploadsTheSettings()
    {
        // Arrange
        ServicePublisherToolCommand sut = CreateServicePublisher();

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        Assert.Single(_questions);
        Assert.Equal([_package], Directory.GetFiles(_environment.ExchangeFolder, "*.zip").Select(Path.GetFileName));
        Assert.NotEqual("1.1", _environment.UploadedSettingsVersion());
    }

    [Fact]
    public async Task ServicePublisher_WhenThePackageStepFails_DoesNotUploadTheSettings()
    {
        // Arrange
        ServicePublisherToolCommand sut = CreateServicePublisher();
        _environment.ServerInfo.ServerName = " ";

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.False(result);
        Assert.Empty(Directory.GetFiles(_environment.ExchangeFolder, "*.json"));
    }

    [Fact]
    public async Task ServicePublisher_WithEncoderParameters_UploadsTheEncodedSettings()
    {
        // Arrange
        string settingsFolder = Path.GetDirectoryName(_environment.SettingsFileName)!;
        string keysFileName = Path.Combine(settingsFolder, "keys.json");
        await File.WriteAllTextAsync(keysFileName, """{ "Keys": [ "Kestrel:Endpoints:Http:Url" ] }""");
        string encodedFileName = Path.Combine(settingsFolder, "encoded.json");
        var encoderSource = new SupportToolsParameters
        {
            Projects =
            {
                [UpdaterTestEnvironment.ProjectName] = new ProjectModel
                {
                    AppSetEnKeysJsonFileName = keysFileName, KeyGuidPart = "TestKeyPart"
                }
            }
        };
        _environment.ServerInfo.AppSettingsEncodedJsonFileName = encodedFileName;
        var encoderParameters = AppSettingsEncoderParameters.Create(encoderSource, UpdaterTestEnvironment.ProjectName,
            _environment.ServerInfo);
        Assert.NotNull(encoderParameters);
        ServicePublisherToolCommand sut = CreateServicePublisher(encoderParameters);

        // Act
        bool result = await sut.Run();

        // Assert
        Assert.True(result);
        string uploadedFileName = Assert.Single(Directory.GetFiles(_environment.ExchangeFolder, "*.json"));
        string uploaded = await File.ReadAllTextAsync(uploadedFileName);
        Assert.DoesNotContain("http://*:5051", uploaded, StringComparison.Ordinal);
        Assert.Equal(await File.ReadAllTextAsync(encodedFileName), uploaded);
    }

    private ServicePublisherToolCommand CreateServicePublisher(AppSettingsEncoderParameters? encoderParameters = null)
    {
        var preparerParameters = AppSettingsPreparerParameters.Create(_environment.Parameters,
            UpdaterTestEnvironment.ProjectName, _environment.ServerInfo);
        Assert.NotNull(preparerParameters);
        return new ServicePublisherToolCommand(NullLogger.Instance, CreatePublisherParameters(), preparerParameters,
            encoderParameters, Mock.Of<IParametersManager>(), RefuseRebuild);
    }

    private bool RefuseRebuild(string question)
    {
        _questions.Add(question);
        return false;
    }

    private ProgramPublisherParameters CreatePublisherParameters()
    {
        var result = ProgramPublisherParameters.Create(NullLogger.Instance, _environment.Parameters,
            UpdaterTestEnvironment.ProjectName, _environment.ServerInfo);
        Assert.NotNull(result);
        return result;
    }
}
