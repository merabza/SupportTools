using System;
using System.IO;
using System.Text.Json;
using System.Xml;
using LibNpmWork.FrontPackages;
using Xunit;

namespace SupportTools.Tests.FrontNpmPackages;

public sealed class JavaScriptSdkVersionsTests : IDisposable
{
    private readonly string _tempFolder = Path.Combine(Path.GetTempPath(), $"JavaScriptSdkTests_{Guid.NewGuid():N}");

    public JavaScriptSdkVersionsTests()
    {
        Directory.CreateDirectory(_tempFolder);
    }

    public void Dispose()
    {
        Directory.Delete(_tempFolder, true);
    }

    [Fact]
    public void ReadCurrentVersion_WhenEsprojHasSdkWithVersion_ReturnsTheFileAndTheVersion()
    {
        // Arrange
        WriteEsproj("appfront.esproj", "Microsoft.VisualStudio.JavaScript.SDK/1.0.3173152");

        // Act
        (string EsprojFileName, string? Version)? result = JavaScriptSdkVersions.ReadCurrentVersion(_tempFolder);

        // Assert
        Assert.Equal(("appfront.esproj", "1.0.3173152"), result);
    }

    [Fact]
    public void ReadCurrentVersion_WhenVersionHasSpaces_ReturnsItTrimmed()
    {
        // Arrange
        WriteEsproj("appfront.esproj", "Microsoft.VisualStudio.JavaScript.SDK/ 1.0.3173152 ");

        // Act
        (string EsprojFileName, string? Version)? result = JavaScriptSdkVersions.ReadCurrentVersion(_tempFolder);

        // Assert
        Assert.Equal(("appfront.esproj", "1.0.3173152"), result);
    }

    [Fact]
    public void ReadCurrentVersion_WhenSdkHasNoVersion_ReturnsTheFileWithoutVersion()
    {
        // Arrange
        WriteEsproj("appfront.esproj", "Microsoft.VisualStudio.JavaScript.SDK");

        // Act
        (string EsprojFileName, string? Version)? result = JavaScriptSdkVersions.ReadCurrentVersion(_tempFolder);

        // Assert
        Assert.Equal(("appfront.esproj", (string?)null), result);
    }

    [Fact]
    public void ReadCurrentVersion_WhenProjectHasNoSdk_ReturnsTheFileWithoutVersion()
    {
        // Arrange
        File.WriteAllText(Path.Combine(_tempFolder, "appfront.esproj"), "<Project></Project>");

        // Act
        (string EsprojFileName, string? Version)? result = JavaScriptSdkVersions.ReadCurrentVersion(_tempFolder);

        // Assert
        Assert.Equal(("appfront.esproj", (string?)null), result);
    }

    [Fact]
    public void ReadCurrentVersion_WhenSdkStartsWithTheSlash_ReturnsTheVersionAfterIt()
    {
        // Arrange
        WriteEsproj("appfront.esproj", "/1.0.1");

        // Act
        (string EsprojFileName, string? Version)? result = JavaScriptSdkVersions.ReadCurrentVersion(_tempFolder);

        // Assert
        Assert.Equal(("appfront.esproj", "1.0.1"), result);
    }

    //the first .esproj by name is read
    [Fact]
    public void ReadCurrentVersion_WhenFolderHasTwoEsprojFiles_ReadsTheFirstByName()
    {
        // Arrange
        WriteEsproj("b.esproj", "Microsoft.VisualStudio.JavaScript.SDK/2.0.0");
        WriteEsproj("a.esproj", "Microsoft.VisualStudio.JavaScript.SDK/1.0.0");

        // Act
        (string EsprojFileName, string? Version)? result = JavaScriptSdkVersions.ReadCurrentVersion(_tempFolder);

        // Assert
        Assert.Equal(("a.esproj", "1.0.0"), result);
    }

    [Fact]
    public void ReadCurrentVersion_WhenFolderHasNoEsproj_ReturnsNull()
    {
        // Act
        (string EsprojFileName, string? Version)? result = JavaScriptSdkVersions.ReadCurrentVersion(_tempFolder);

        // Assert
        Assert.Null(result);
    }

    [Fact]
    public void ReadCurrentVersion_WhenEsprojIsNotXml_Throws()
    {
        // Arrange
        File.WriteAllText(Path.Combine(_tempFolder, "appfront.esproj"), "not xml");

        // Act & Assert
        Assert.Throws<XmlException>(() => JavaScriptSdkVersions.ReadCurrentVersion(_tempFolder));
    }

    [Theory]
    [InlineData("""{"versions":["1.0.1","1.0.2-preview","1.0.3","1.0.4-beta"]}""", "1.0.3")]
    [InlineData("""{"versions":["1.0.1"]}""", "1.0.1")]
    [InlineData("""{"versions":["1.0.1-preview"]}""", null)]
    [InlineData("""{"versions":[]}""", null)]
    [InlineData("""{"versions":"1.0.1"}""", null)]
    [InlineData("""{"other":[]}""", null)]
    [InlineData("""{"versions":[1,"1.0.2",null]}""", "1.0.2")]
    public void SelectLatestStableVersion_WhenCalled_ReturnsTheLastVersionWithoutPrerelease(string json,
        string? expected)
    {
        // Act
        string? result = JavaScriptSdkVersions.SelectLatestStableVersion(json);

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public void SelectLatestStableVersion_WhenJsonIsInvalid_Throws()
    {
        // Act & Assert
        Assert.ThrowsAny<JsonException>(() => JavaScriptSdkVersions.SelectLatestStableVersion("not json"));
    }

    private void WriteEsproj(string fileName, string sdk)
    {
        File.WriteAllText(Path.Combine(_tempFolder, fileName), $"""
                                                                 <?xml version="1.0" encoding="utf-8"?>
                                                                 <Project Sdk="{sdk}">
                                                                   <PropertyGroup>
                                                                     <StartupCommand>npm run dev</StartupCommand>
                                                                   </PropertyGroup>
                                                                 </Project>
                                                                 """);
    }
}
