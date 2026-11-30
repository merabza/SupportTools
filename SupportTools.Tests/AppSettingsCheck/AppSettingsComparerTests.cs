using LibAppInstallWork.AppSettingsCheck;
using Xunit;

namespace SupportTools.Tests.AppSettingsCheck;

//reference: the main project's appsettings.json with its user secrets; upload: App Settings Json Source File
public sealed class AppSettingsComparerTests
{
    private const EAppSettingsDifferenceKind Missing = EAppSettingsDifferenceKind.Missing;
    private const EAppSettingsDifferenceKind NotFilled = EAppSettingsDifferenceKind.NotFilled;
    private const EAppSettingsDifferenceKind Extra = EAppSettingsDifferenceKind.Extra;

    [Fact]
    public void Compare_WhenKeysDifferOnlyByCase_FindsNoDifference()
    {
        // Act
        AppSettingsComparison result = Compare("""{ "Data": { "ConnectionString": "a" }, "Port": 1 }""",
            """{ "data": { "connectionstring": "b" }, "PORT": 2 }""");

        // Assert
        Assert.Empty(result.MissingOrNotFilled);
        Assert.Empty(result.Extra);
    }

    [Fact]
    public void Compare_WhenParameterOfExistingSectionIsMissing_ReportsTheParameter()
    {
        // Act
        AppSettingsComparison result = Compare("""{ "Email": { "Server": "smtp", "Password": "p" } }""",
            """{ "Email": { "Server": "smtp" } }""");

        // Assert
        Assert.Equal([new AppSettingsDifference(Missing, "Email:Password", 1, false)], result.MissingOrNotFilled);
        Assert.Empty(result.Extra);
    }

    [Fact]
    public void Compare_WhenWholeSectionIsMissing_ReportsTheSectionOnceWithItsParametersCount()
    {
        // Act
        AppSettingsComparison result = Compare(
            """{ "EmailSettings": { "SmtpServer": "smtp", "SmtpPort": 587, "Sender": { "Name": "n" } }, "A": 1 }""",
            """{ "A": 1 }""");

        // Assert
        Assert.Equal([new AppSettingsDifference(Missing, "EmailSettings", 3, false)], result.MissingOrNotFilled);
    }

    [Fact]
    public void Compare_WhenMissingSectionHasOneParameter_ReportsTheParameter()
    {
        // Act
        AppSettingsComparison result = Compare("""{ "Data": { "Db": { "ConnectionString": "c" } } }""", "{}");

        // Assert
        Assert.Equal([new AppSettingsDifference(Missing, "Data:Db:ConnectionString", 1, false)],
            result.MissingOrNotFilled);
    }

    [Fact]
    public void Compare_WhenMissingParameterIsEmptyInReferenceToo_MarksIt()
    {
        // Act
        AppSettingsComparison result = Compare("""{ "LicenseKey": "", "A": 1 }""", """{ "A": 1 }""");

        // Assert
        Assert.Equal([new AppSettingsDifference(Missing, "LicenseKey", 1, true)], result.MissingOrNotFilled);
    }

    [Theory]
    [InlineData("\"\"")]
    [InlineData("\" \"")]
    [InlineData("null")]
    public void Compare_WhenUploadValueIsEmpty_ReportsItNotFilled(string emptyValue)
    {
        // Act
        AppSettingsComparison result = Compare("""{ "Email": { "Server": "smtp" } }""",
            $$"""{ "Email": { "Server": {{emptyValue}} } }""");

        // Assert
        Assert.Equal([new AppSettingsDifference(NotFilled, "Email:Server", 1, false)], result.MissingOrNotFilled);
    }

    [Fact]
    public void Compare_WhenValueIsEmptyInBothFiles_ReportsItNotFilledAndEmptyInReference()
    {
        // Act
        AppSettingsComparison result = Compare("""{ "Pattern": "" }""", """{ "Pattern": "" }""");

        // Assert
        Assert.Equal([new AppSettingsDifference(NotFilled, "Pattern", 1, true)], result.MissingOrNotFilled);
    }

    [Fact]
    public void Compare_WhenUploadHasExtraParameterAndSection_ReportsThemInUploadOrder()
    {
        // Act
        AppSettingsComparison result = Compare("""{ "Db": { "Server": "s" } }""",
            """{ "SendTo": [ { "Target": "t", "Storage": "s" } ], "Db": { "Server": "s", "Old": "o" }, "Flag": true }""");

        // Assert
        Assert.Empty(result.MissingOrNotFilled);
        Assert.Equal(
        [
            new AppSettingsDifference(Extra, "SendTo", 2, false), new AppSettingsDifference(Extra, "Db:Old", 1, false),
            new AppSettingsDifference(Extra, "Flag", 1, false)
        ], result.Extra);
    }

    //the number of array elements is a value, not the structure of the file
    [Theory]
    [InlineData("""{ "Origins": [ "https://a.ge" ] }""")]
    [InlineData("""{ "Origins": [ "https://a.ge", "https://b.ge", "https://c.ge", "https://d.ge" ] }""")]
    public void Compare_WhenArraysHaveDifferentLengths_FindsNoDifference(string upload)
    {
        // Act
        AppSettingsComparison result =
            Compare("""{ "Origins": [ "http://localhost:1", "http://localhost:2", "http://localhost:3" ] }""", upload);

        // Assert
        Assert.Empty(result.MissingOrNotFilled);
        Assert.Empty(result.Extra);
    }

    [Fact]
    public void Compare_WhenArrayElementsDifferInOrder_FindsNoDifference()
    {
        // Act
        AppSettingsComparison result = Compare(
            """{ "WriteTo": [ { "Name": "Console" }, { "Name": "File", "Args": { "path": "a.txt" } } ] }""",
            """{ "WriteTo": [ { "Name": "File", "Args": { "path": "b.txt" } } ] }""");

        // Assert
        Assert.Empty(result.MissingOrNotFilled);
        Assert.Empty(result.Extra);
    }

    [Fact]
    public void Compare_WhenNoArrayElementOfUploadHasAField_ReportsTheFieldOfAnyElement()
    {
        // Act
        AppSettingsComparison result = Compare(
            """{ "WriteTo": [ { "Name": "Console" }, { "Name": "File", "Args": { "path": "a.txt" } } ] }""",
            """{ "WriteTo": [ { "Name": "Console" }, { "Name": "Seq" } ] }""");

        // Assert
        Assert.Equal([new AppSettingsDifference(Missing, "WriteTo:[]:Args:path", 1, false)],
            result.MissingOrNotFilled);
        Assert.Empty(result.Extra);
    }

    [Fact]
    public void Compare_WhenArrayElementOfUploadIsEmpty_ReportsThatElement()
    {
        // Act
        AppSettingsComparison result = Compare("""{ "ApiKeys": [ { "ApiKey": "a" } ] }""",
            """{ "ApiKeys": [ { "ApiKey": "a" }, { "ApiKey": "" } ] }""");

        // Assert
        Assert.Equal([new AppSettingsDifference(NotFilled, "ApiKeys:1:ApiKey", 1, false)], result.MissingOrNotFilled);
    }

    //appsettings.json leaves an empty array and the user secrets fill it ("CorsSettings:Origins:0"), as in the real
    //projects; the upload has its own origins
    [Fact]
    public void Compare_WhenReferenceArrayIsEmptyPlaceholderFilledByUserSecrets_FindsNoDifference()
    {
        // Arrange
        AppSettingsParameters reference = AppSettingsParameters.Parse("""{ "CorsSettings": { "Origins": [] } }""");
        reference.Overlay(AppSettingsParameters.Parse(
            """{ "CorsSettings:Origins:0": "http://localhost:3000", "CorsSettings:Origins:1": "http://localhost:5173" }"""));

        // Act
        AppSettingsComparison result = AppSettingsComparer.Compare(reference,
            AppSettingsParameters.Parse("""{ "CorsSettings": { "Origins": [ "https://errata.ge" ] } }"""));

        // Assert
        Assert.Empty(result.MissingOrNotFilled);
        Assert.Empty(result.Extra);
    }

    //an empty section of appsettings.json is a place left for the server's values
    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("\"\"")]
    public void Compare_WhenUploadFillsEmptyReferenceSection_ReportsNothingExtra(string emptyValue)
    {
        // Act
        AppSettingsComparison result = Compare($$"""{ "WebAgents": {{emptyValue}} }""",
            """{ "WebAgents": { "guria": { "Server": "s", "ApiKey": "k" } } }""");

        // Assert
        Assert.Empty(result.MissingOrNotFilled);
        Assert.Empty(result.Extra);
    }

    [Fact]
    public void Compare_WhenUploadLeavesFilledReferenceArrayEmpty_ReportsTheArrayNotFilled()
    {
        // Act
        AppSettingsComparison result = Compare("""{ "Origins": [ "http://localhost:3000" ] }""",
            """{ "Origins": [] }""");

        // Assert
        Assert.Equal([new AppSettingsDifference(NotFilled, "Origins", 1, false)], result.MissingOrNotFilled);
        Assert.Empty(result.Extra);
    }

    //entries of a dictionary are keys of the file, so another name on the server is both missing and extra
    [Fact]
    public void Compare_WhenDictionaryEntriesHaveOtherNames_ReportsEachEntryOnce()
    {
        // Act
        AppSettingsComparison result = Compare(
            """{ "Connections": { "PazisiWa": { "Server": "s", "User": "u" } } }""",
            """{ "Connections": { "rigaWa": { "Server": "s", "ServerUser": "u" } } }""");

        // Assert
        Assert.Equal([new AppSettingsDifference(Missing, "Connections:PazisiWa", 2, false)],
            result.MissingOrNotFilled);
        Assert.Equal([new AppSettingsDifference(Extra, "Connections:rigaWa", 2, false)], result.Extra);
    }

    [Fact]
    public void Compare_WhenSeveralDifferences_KeepsTheReferenceOrderForMissingAndNotFilled()
    {
        // Act
        AppSettingsComparison result = Compare(
            """{ "A": "a", "B": { "X": 1, "Y": 2 }, "C": "c", "D": "" }""",
            """{ "D": "", "C": "", "A": "a" }""");

        // Assert
        Assert.Equal(
        [
            new AppSettingsDifference(Missing, "B", 2, false), new AppSettingsDifference(NotFilled, "C", 1, false),
            new AppSettingsDifference(NotFilled, "D", 1, true)
        ], result.MissingOrNotFilled);
    }

    private static AppSettingsComparison Compare(string referenceJson, string uploadJson)
    {
        return AppSettingsComparer.Compare(AppSettingsParameters.Parse(referenceJson),
            AppSettingsParameters.Parse(uploadJson));
    }
}
