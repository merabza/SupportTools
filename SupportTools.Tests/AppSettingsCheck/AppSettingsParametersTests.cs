using System.Linq;
using LibAppInstallWork.AppSettingsCheck;
using Newtonsoft.Json;
using Xunit;

namespace SupportTools.Tests.AppSettingsCheck;

public sealed class AppSettingsParametersTests
{
    [Fact]
    public void Parse_WithSectionsAndArrays_GivesConfigurationKeysInFileOrder()
    {
        // Arrange
        const string json = """
                            {
                              "Logging": { "LogLevel": { "Default": "Information" } },
                              "Serilog": { "WriteTo": [ { "Name": "Console" }, { "Name": "File", "Args": { "path": "log.txt" } } ] },
                              "AllowedHosts": "*"
                            }
                            """;

        // Act
        AppSettingsParameters sut = AppSettingsParameters.Parse(json);

        // Assert
        Assert.Equal(
        [
            "Logging:LogLevel:Default", "Serilog:WriteTo:0:Name", "Serilog:WriteTo:1:Name",
            "Serilog:WriteTo:1:Args:path", "AllowedHosts"
        ], sut.Items.Select(x => x.Key));
        Assert.All(sut.Items, x => Assert.False(x.IsEmpty));
    }

    //the configuration keeps an empty object or array as a key with an empty value
    [Theory]
    [InlineData("\"\"")]
    [InlineData("\"   \"")]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("[]")]
    public void Parse_WithEmptyValue_GivesEmptyParameter(string value)
    {
        // Act
        AppSettingsParameters sut = AppSettingsParameters.Parse($$"""{ "A": { "B": {{value}} } }""");

        // Assert
        AppSettingsParameter parameter = Assert.Single(sut.Items);
        Assert.Equal("A:B", parameter.Key);
        Assert.True(parameter.IsEmpty);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("false")]
    [InlineData("\"x\"")]
    [InlineData("\"2026-11-30T10:00:00\"")]
    public void Parse_WithValue_GivesFilledParameter(string value)
    {
        // Act
        AppSettingsParameters sut = AppSettingsParameters.Parse($$"""{ "A": {{value}} }""");

        // Assert
        Assert.False(Assert.Single(sut.Items).IsEmpty);
    }

    [Fact]
    public void Parse_WithEmptyRoot_GivesNoParameters()
    {
        // Act / Assert
        Assert.Empty(AppSettingsParameters.Parse("{}").Items);
    }

    //appsettings files may have comments and trailing commas, as the .NET configuration allows
    [Fact]
    public void Parse_WithCommentsAndTrailingCommas_ReadsTheParameters()
    {
        // Arrange
        const string json = """
                            {
                              // a comment
                              "A": 1, /* another */
                              "B": [ "x", ],
                            }
                            """;

        // Act
        AppSettingsParameters sut = AppSettingsParameters.Parse(json);

        // Assert
        Assert.Equal(["A", "B:0"], sut.Items.Select(x => x.Key));
    }

    [Theory]
    [InlineData("[ 1 ]")]
    [InlineData("{ \"A\": ")]
    public void Parse_WhenJsonIsNotAnObject_Throws(string json)
    {
        // Act / Assert
        Assert.ThrowsAny<JsonReaderException>(() => AppSettingsParameters.Parse(json));
    }

    //a key with ":" is the key of the nested section, so a flat user secrets file overrides the nested appsettings
    [Fact]
    public void Overlay_WithFlatKeys_ReplacesValuesIgnoringCaseAndAddsNewKeysAtTheEnd()
    {
        // Arrange
        AppSettingsParameters sut =
            AppSettingsParameters.Parse("""{ "Email": { "Server": "", "Port": 25 }, "Other": 1 }""");
        AppSettingsParameters userSecrets =
            AppSettingsParameters.Parse("""{ "email:server": "smtp", "Email:Password": "p" }""");

        // Act
        sut.Overlay(userSecrets);

        // Assert
        Assert.Equal(["email:server", "Email:Port", "Other", "Email:Password"], sut.Items.Select(x => x.Key));
        Assert.All(sut.Items, x => Assert.False(x.IsEmpty));
    }

    [Fact]
    public void Parse_WithRepeatedKeyInOneFile_KeepsTheLastValueAtTheFirstPlace()
    {
        // Act
        AppSettingsParameters sut = AppSettingsParameters.Parse("""{ "A": { "B": "x" }, "C": 1, "A:B": "" }""");

        // Assert
        Assert.Equal(["A:B", "C"], sut.Items.Select(x => x.Key));
        Assert.True(sut.Items[0].IsEmpty);
    }

    [Theory]
    [InlineData("Serilog:WriteTo:1:Args:path", "Serilog:WriteTo:[]:Args:path")]
    [InlineData("CorsSettings:Origins:12", "CorsSettings:Origins:[]")]
    [InlineData("Sso:ClientSecrets:app-1", "Sso:ClientSecrets:app-1")]
    [InlineData("A:1x:B", "A:1x:B")]
    public void Shape_ReplacesArrayIndexes(string key, string expected)
    {
        // Act / Assert
        Assert.Equal(expected, new AppSettingsParameter(key, false).Shape);
    }
}
