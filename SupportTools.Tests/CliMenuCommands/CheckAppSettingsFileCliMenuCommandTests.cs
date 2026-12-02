using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using LibAppInstallWork.AppSettingsCheck;
using LibGitData.Models;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportToolsData;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.CliMenuCommands;

//a temporary workspace: the main project AppX\AppX\AppX.csproj (no UserSecretsId, so %APPDATA% is never read) with
//its appsettings.json, and the upload file Security\appsettings.json
[Collection(ConsoleCaptureCollection.Name)]
public sealed class CheckAppSettingsFileCliMenuCommandTests : IDisposable
{
    private const string ProjectName = "AppX";
    private const string ServerName = "PAZISI|Prod";

    private readonly string _appSettingsFileName;
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly TextWriter _originalConsoleOutput;
    private readonly SupportToolsParameters _parameters = new();
    private readonly Mock<IParametersManager> _parametersManager = new();
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("CheckAppSettingsFileTests");
    private readonly string _uploadFileName;

    public CheckAppSettingsFileCliMenuCommandTests()
    {
        string projectFolder = Directory.CreateDirectory(Path.Combine(_root.FullName, "AppX", "AppX")).FullName;
        File.WriteAllText(Path.Combine(projectFolder, "AppX.csproj"),
            """<Project Sdk="Microsoft.NET.Sdk"></Project>""");
        _appSettingsFileName = Path.Combine(projectFolder, "appsettings.json");
        _uploadFileName = Path.Combine(Directory.CreateDirectory(Path.Combine(_root.FullName, "Security")).FullName,
            "appsettings.json");

        _parameters.GitProjects[ProjectName] = new GitProjectDataModel
        {
            GitName = ProjectName, ProjectRelativePath = @"AppX\AppX", ProjectFileName = "AppX.csproj"
        };
        _parameters.Projects[ProjectName] = CreateProject(ProjectName);
        _parametersManager.SetupGet(x => x.Parameters).Returns(_parameters);

        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        _root.Delete(true);
    }

    [Fact]
    public async Task RunBody_WhenUploadFileDiffers_ListsMissingNotFilledAndExtraParameters()
    {
        // Arrange
        await File.WriteAllTextAsync(_appSettingsFileName, """
                                                           {
                                                             "Kestrel": { "Endpoints": { "Http": { "Url": "http://*:5000" } } },
                                                             "EmailSettings": { "SmtpServer": "smtp", "SmtpPort": 587 },
                                                             "MediatRLicenseKey": ""
                                                           }
                                                           """);
        await File.WriteAllTextAsync(_uploadFileName, """
                                                      {
                                                        "Kestrel": { "Endpoints": { "Http": { "Url": "" } } },
                                                        "ForwardedHeaders_Enabled": true
                                                      }
                                                      """);

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.True(result);
        Assert.Equal(
            string.Join(Environment.NewLine, $"Upload file (App Settings Json Source File Name): {_uploadFileName}",
                $"Compared with: {_appSettingsFileName}", "User secrets: none, the main project has no UserSecretsId",
                string.Empty, "Missing or not filled in the upload file (3):",
                "  Kestrel:Endpoints:Http:Url: not filled", "  EmailSettings (2 parameters): missing",
                "  MediatRLicenseKey: missing (empty in appsettings.json too)", string.Empty,
                "Extra in the upload file, not in appsettings.json (1):", "  ForwardedHeaders_Enabled", string.Empty),
            _consoleOutput.ToString());
    }

    [Fact]
    public async Task RunBody_WhenUploadFileHasEveryParameter_ReportsNoDifference()
    {
        // Arrange
        await File.WriteAllTextAsync(_appSettingsFileName, """{ "Data": { "ConnectionString": "Server=." } }""");
        await File.WriteAllTextAsync(_uploadFileName, """{ "data": { "connectionString": "Server=prod" } }""");

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.True(result);
        string output = _consoleOutput.ToString();
        Assert.Contains($"{Environment.NewLine}Missing or not filled in the upload file: none{Environment.NewLine}",
            output, StringComparison.Ordinal);
        Assert.Contains(
            $"{Environment.NewLine}Extra in the upload file, not in appsettings.json: none{Environment.NewLine}",
            output, StringComparison.Ordinal);
    }

    //the files hold passwords and keys, so only the keys of the parameters are written
    [Fact]
    public async Task RunBody_WhenFilesHaveSecrets_NeverWritesValues()
    {
        // Arrange
        await File.WriteAllTextAsync(_appSettingsFileName,
            """{ "Smtp": { "Password": "DevPassword1" }, "ApiKey": "DevApiKey2" }""");
        await File.WriteAllTextAsync(_uploadFileName, """{ "Smtp": { "Password": "" }, "OldApiKey": "ProdApiKey3" }""");

        // Act
        await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        string output = _consoleOutput.ToString();
        Assert.Contains("  Smtp:Password: not filled", output, StringComparison.Ordinal);
        Assert.Contains("  ApiKey: missing", output, StringComparison.Ordinal);
        Assert.Contains("  OldApiKey", output, StringComparison.Ordinal);
        Assert.DoesNotContain("DevPassword1", output, StringComparison.Ordinal);
        Assert.DoesNotContain("DevApiKey2", output, StringComparison.Ordinal);
        Assert.DoesNotContain("ProdApiKey3", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunBody_WhenSourceFileNameIsNotSpecified_ReturnsFalse()
    {
        // Arrange
        _parameters.Projects[ProjectName].ServerInfos[ServerName].AppSettingsJsonSourceFileName = " ";

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.False(result);
        Assert.Contains($"App Settings Json Source File Name is not specified for server {ServerName}",
            _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunBody_WhenMainProjectNameIsNotSpecified_ReturnsFalse()
    {
        // Arrange
        _parameters.Projects[ProjectName] = CreateProject(null);

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.False(result);
        Assert.Contains($"Main Project Name is not specified for project {ProjectName}", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunBody_WhenGitProjectsHasNoMainProject_ReturnsFalseAndNamesTheUpdateCommand()
    {
        // Arrange
        _parameters.GitProjects.Clear();

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.False(result);
        Assert.Contains(
            $"GitProjects has no {ProjectName} (MainProjectName of project {ProjectName}): run \"Update Git Projects\"",
            _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunBody_WhenUploadFileDoesNotExist_ReturnsFalse()
    {
        // Arrange
        await File.WriteAllTextAsync(_appSettingsFileName, "{}");

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(CreateSut());

        // Assert
        Assert.False(result);
        Assert.Contains($"App Settings Json Source File {_uploadFileName} does not exist", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task RunBody_WhenServerDoesNotExist_ReturnsFalse()
    {
        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(new CheckAppSettingsFileCliMenuCommand(
            new Mock<ILogger>().Object, _parametersManager.Object, ProjectName, "NoSuchServer"));

        // Assert
        Assert.False(result);
        Assert.Contains($"Server NoSuchServer of project {ProjectName} does not exist", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    //red: a value of appsettings.json (with user secrets) is missing or empty; yellow: it is empty there too, or extra
    [Theory]
    [InlineData(EAppSettingsDifferenceKind.Missing, false, ConsoleColor.Red)]
    [InlineData(EAppSettingsDifferenceKind.NotFilled, false, ConsoleColor.Red)]
    [InlineData(EAppSettingsDifferenceKind.Missing, true, ConsoleColor.Yellow)]
    [InlineData(EAppSettingsDifferenceKind.NotFilled, true, ConsoleColor.Yellow)]
    [InlineData(EAppSettingsDifferenceKind.Extra, false, ConsoleColor.Yellow)]
    public void GetColor_ByKindAndReference_GivesColor(EAppSettingsDifferenceKind kind, bool emptyInReference,
        ConsoleColor expected)
    {
        // Act / Assert
        Assert.Equal(expected,
            CheckAppSettingsFileCliMenuCommand.GetColor(new AppSettingsDifference(kind, "A", 1, emptyInReference)));
    }

    [Theory]
    [InlineData(EAppSettingsDifferenceKind.Missing, 1, false, "A: missing")]
    [InlineData(EAppSettingsDifferenceKind.Missing, 4, true,
        "A (4 parameters): missing (empty in appsettings.json and user secrets too)")]
    [InlineData(EAppSettingsDifferenceKind.NotFilled, 1, true,
        "A: not filled (empty in appsettings.json and user secrets too)")]
    [InlineData(EAppSettingsDifferenceKind.Extra, 2, false, "A (2 parameters)")]
    public void GetText_ByDifference_GivesLine(EAppSettingsDifferenceKind kind, int parametersCount,
        bool emptyInReference, string expected)
    {
        // Act / Assert
        Assert.Equal(expected,
            CheckAppSettingsFileCliMenuCommand.GetText(
                new AppSettingsDifference(kind, "A", parametersCount, emptyInReference),
                "appsettings.json and user secrets"));
    }

    private ProjectModel CreateProject(string? mainProjectName)
    {
        return new ProjectModel
        {
            ProjectType = EProjectType.IsService,
            ProjectFolderName = _root.FullName,
            MainProjectName = mainProjectName,
            ServerInfos =
            {
                [ServerName] = new ServerInfoModel
                {
                    ServerName = "PAZISI",
                    EnvironmentName = "Prod",
                    AppSettingsJsonSourceFileName = _uploadFileName
                }
            }
        };
    }

    private CheckAppSettingsFileCliMenuCommand CreateSut()
    {
        return new CheckAppSettingsFileCliMenuCommand(new Mock<ILogger>().Object, _parametersManager.Object,
            ProjectName, ServerName);
    }
}
