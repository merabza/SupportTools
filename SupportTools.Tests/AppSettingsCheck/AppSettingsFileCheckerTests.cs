using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using LibAppInstallWork.AppSettingsCheck;
using Xunit;

namespace SupportTools.Tests.AppSettingsCheck;

//a temporary workspace: the main project App\App.csproj with its appsettings.json, the upload file in Security and
//the user secrets files in Secrets, found through the injected lookup instead of %APPDATA%
public sealed class AppSettingsFileCheckerTests : IDisposable
{
    private const string ProjectWithoutUserSecrets = """<Project Sdk="Microsoft.NET.Sdk"></Project>""";

    private readonly string _appSettingsFileName;
    private readonly string _mainProjectFileName;
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("AppSettingsFileCheckerTests");
    private readonly Dictionary<string, string> _userSecretsByProject = new(StringComparer.OrdinalIgnoreCase);
    private readonly string _uploadFileName;

    public AppSettingsFileCheckerTests()
    {
        string projectFolder = Directory.CreateDirectory(Path.Combine(_root.FullName, "App")).FullName;
        _mainProjectFileName = Path.Combine(projectFolder, "App.csproj");
        File.WriteAllText(_mainProjectFileName, ProjectWithoutUserSecrets);
        _appSettingsFileName = Path.Combine(projectFolder, "appsettings.json");
        _uploadFileName = Path.Combine(Directory.CreateDirectory(Path.Combine(_root.FullName, "Security")).FullName,
            "appsettings.json");
        Directory.CreateDirectory(Path.Combine(_root.FullName, "Secrets"));
    }

    public void Dispose()
    {
        _root.Delete(true);
    }

    [Fact]
    public void Check_WhenMainProjectHasUserSecrets_ComparesWithAppSettingsAndUserSecrets()
    {
        // Arrange
        File.WriteAllText(_appSettingsFileName, """{ "ConnectionStrings": { "Default": "" }, "Port": 1 }""");
        string userSecretsFileName = AddUserSecrets(_mainProjectFileName,
            """{ "ConnectionStrings:Default": "Server=.", "Sso:ClientSecret": "s" }""");
        File.WriteAllText(_uploadFileName, """{ "ConnectionStrings": { "Default": "Server=prod" }, "Port": 2 }""");

        // Act
        AppSettingsFileCheck? result = Check();

        // Assert
        Assert.NotNull(result);
        Assert.Equal(_appSettingsFileName, result.AppSettingsFileName);
        Assert.Equal(userSecretsFileName, result.UserSecretsFileName);
        Assert.True(result.UserSecretsAdded);
        Assert.Equal(_uploadFileName, result.UploadFileName);
        Assert.Null(result.UploadUserSecretsFileName);
        Assert.Equal([new AppSettingsDifference(EAppSettingsDifferenceKind.Missing, "Sso:ClientSecret", 1, false)],
            result.Comparison.MissingOrNotFilled);
        Assert.Empty(result.Comparison.Extra);
    }

    [Fact]
    public void Check_WhenMainProjectHasNoUserSecretsId_ComparesWithAppSettingsOnly()
    {
        // Arrange
        File.WriteAllText(_appSettingsFileName, """{ "Port": 1 }""");
        File.WriteAllText(_uploadFileName, """{ "Port": 2, "Sso": { "ClientSecret": "s" } }""");

        // Act
        AppSettingsFileCheck? result = Check();

        // Assert
        Assert.NotNull(result);
        Assert.Null(result.UserSecretsFileName);
        Assert.False(result.UserSecretsAdded);
        Assert.Empty(result.Comparison.MissingOrNotFilled);
        Assert.Equal([new AppSettingsDifference(EAppSettingsDifferenceKind.Extra, "Sso:ClientSecret", 1, false)],
            result.Comparison.Extra);
    }

    [Fact]
    public void Check_WhenUserSecretsFileDoesNotExist_NamesItAndComparesWithAppSettingsOnly()
    {
        // Arrange
        string userSecretsFileName = Path.Combine(_root.FullName, "Secrets", "missing.json");
        _userSecretsByProject[_mainProjectFileName] = userSecretsFileName;
        File.WriteAllText(_appSettingsFileName, """{ "Port": 1 }""");
        File.WriteAllText(_uploadFileName, """{ "Port": 2 }""");

        // Act
        AppSettingsFileCheck? result = Check();

        // Assert
        Assert.NotNull(result);
        Assert.Equal(userSecretsFileName, result.UserSecretsFileName);
        Assert.False(result.UserSecretsAdded);
    }

    //the upload adds the user secrets of the csproj in the upload file's folder (PrepareAppSettingsParametersAction),
    //here the upload file is the main project's own appsettings.json
    [Fact]
    public void Check_WhenUploadFileIsInProjectFolder_AddsThatProjectsUserSecretsToTheUpload()
    {
        // Arrange
        File.WriteAllText(_appSettingsFileName, """{ "ConnectionStrings": { "Default": "" } }""");
        string userSecretsFileName =
            AddUserSecrets(_mainProjectFileName, """{ "ConnectionStrings:Default": "Server=." }""");

        // Act
        AppSettingsFileCheck? result =
            AppSettingsFileChecker.Check(_mainProjectFileName, _appSettingsFileName, GetUserSecretsFileName,
                out string? error);

        // Assert
        Assert.Null(error);
        Assert.NotNull(result);
        Assert.Equal(userSecretsFileName, result.UploadUserSecretsFileName);
        Assert.Empty(result.Comparison.MissingOrNotFilled);
        Assert.Empty(result.Comparison.Extra);
    }

    [Fact]
    public void Check_WhenUploadFolderHasSeveralProjects_ReturnsError()
    {
        // Arrange
        File.WriteAllText(_appSettingsFileName, "{}");
        File.WriteAllText(_uploadFileName, "{}");
        string folder = Path.GetDirectoryName(_uploadFileName)!;
        File.WriteAllText(Path.Combine(folder, "A.csproj"), ProjectWithoutUserSecrets);
        File.WriteAllText(Path.Combine(folder, "B.csproj"), ProjectWithoutUserSecrets);

        // Act
        AppSettingsFileCheck? result = Check(out string? error);

        // Assert
        Assert.Null(result);
        Assert.Equal($"{folder} has more than one csproj file, so the upload can not be prepared either", error);
    }

    [Fact]
    public void Check_WhenMainProjectFileDoesNotExist_ReturnsError()
    {
        // Arrange
        File.Delete(_mainProjectFileName);

        // Act
        AppSettingsFileCheck? result = Check(out string? error);

        // Assert
        Assert.Null(result);
        Assert.Equal($"Main project file {_mainProjectFileName} does not exist", error);
    }

    [Fact]
    public void Check_WhenAppSettingsDoesNotExist_ReturnsError()
    {
        // Arrange
        File.WriteAllText(_uploadFileName, "{}");

        // Act
        AppSettingsFileCheck? result = Check(out string? error);

        // Assert
        Assert.Null(result);
        Assert.Equal($"{_appSettingsFileName} does not exist", error);
    }

    [Fact]
    public void Check_WhenUploadFileDoesNotExist_ReturnsError()
    {
        // Arrange
        File.WriteAllText(_appSettingsFileName, "{}");

        // Act
        AppSettingsFileCheck? result = Check(out string? error);

        // Assert
        Assert.Null(result);
        Assert.Equal($"App Settings Json Source File {_uploadFileName} does not exist", error);
    }

    //Json.NET puts a part of the text into its messages, so the error shows only the place
    [Fact]
    public void Check_WhenUploadFileIsNotValidJson_ReturnsErrorWithoutItsContent()
    {
        // Arrange
        File.WriteAllText(_appSettingsFileName, "{}");
        File.WriteAllText(_uploadFileName, "{\n  \"Password\": SecretValue\n}");

        // Act
        AppSettingsFileCheck? result = Check(out string? error);

        // Assert
        Assert.Null(result);
        Assert.NotNull(error);
        Assert.Matches($@"^{Regex.Escape(_uploadFileName)} is not a valid json object \(line 2, position \d+\)$",
            error);
    }

    //the real lookup of UserSecretFileNameDetector
    [Fact]
    public void Check_WhenMainProjectHasTwoUserSecretsIds_ReturnsError()
    {
        // Arrange
        File.WriteAllText(_mainProjectFileName,
            """<Project><PropertyGroup><UserSecretsId>a</UserSecretsId><UserSecretsId>b</UserSecretsId></PropertyGroup></Project>""");
        File.WriteAllText(_appSettingsFileName, "{}");
        File.WriteAllText(_uploadFileName, "{}");

        // Act
        AppSettingsFileCheck? result = AppSettingsFileChecker.Check(_mainProjectFileName, _uploadFileName,
            out string? error);

        // Assert
        Assert.Null(result);
        Assert.Equal($"{_mainProjectFileName} has more than one UserSecretsId", error);
    }

    [Fact]
    public void Check_WhenMainProjectIsNotValidXml_ReturnsError()
    {
        // Arrange
        File.WriteAllText(_mainProjectFileName, "<Project>");
        File.WriteAllText(_appSettingsFileName, "{}");
        File.WriteAllText(_uploadFileName, "{}");

        // Act
        AppSettingsFileCheck? result = AppSettingsFileChecker.Check(_mainProjectFileName, _uploadFileName,
            out string? error);

        // Assert
        Assert.Null(result);
        Assert.NotNull(error);
        Assert.StartsWith($"{_mainProjectFileName} is not valid xml: ", error, StringComparison.Ordinal);
    }

    [Fact]
    public void Check_WithRealUserSecretsLookupAndNoUserSecretsId_ComparesWithAppSettingsOnly()
    {
        // Arrange
        File.WriteAllText(_appSettingsFileName, """{ "A": 1 }""");
        File.WriteAllText(_uploadFileName, """{ "A": 2 }""");

        // Act
        AppSettingsFileCheck? result = AppSettingsFileChecker.Check(_mainProjectFileName, _uploadFileName,
            out string? error);

        // Assert
        Assert.Null(error);
        Assert.NotNull(result);
        Assert.Null(result.UserSecretsFileName);
        Assert.Empty(result.Comparison.MissingOrNotFilled);
        Assert.Empty(result.Comparison.Extra);
    }

    private string AddUserSecrets(string projectFileName, string json)
    {
        string userSecretsFileName =
            Path.Combine(_root.FullName, "Secrets", $"{Path.GetFileNameWithoutExtension(projectFileName)}.json");
        File.WriteAllText(userSecretsFileName, json);
        _userSecretsByProject[projectFileName] = userSecretsFileName;
        return userSecretsFileName;
    }

    private string? GetUserSecretsFileName(string projectFileName)
    {
        return _userSecretsByProject.GetValueOrDefault(projectFileName);
    }

    private AppSettingsFileCheck? Check()
    {
        AppSettingsFileCheck? result = Check(out string? error);
        Assert.Null(error);
        return result;
    }

    private AppSettingsFileCheck? Check(out string? error)
    {
        return AppSettingsFileChecker.Check(_mainProjectFileName, _uploadFileName, GetUserSecretsFileName, out error);
    }
}
