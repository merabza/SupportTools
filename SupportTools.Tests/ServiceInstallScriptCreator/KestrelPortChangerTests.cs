using System;
using System.IO;
using System.Text;
using LibAppInstallWork;
using Xunit;

namespace SupportTools.Tests.ServiceInstallScriptCreator;

//The Server Side Port editor changes the Kestrel port of an appsettings file: only the port digits of the
//Kestrel:Endpoints:*:Url values change, the rest of the text and of the bytes stays
public sealed class KestrelPortChangerTests : IDisposable
{
    private readonly string _fileName = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
    private readonly string _folderName = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}");

    public void Dispose()
    {
        File.Delete(_fileName);
        if (Directory.Exists(_folderName))
        {
            Directory.Delete(_folderName);
        }
    }

    //another Url with the same port, a comment and non-ASCII text stay, whatever the line endings are (the text ends
    //with one too)
    [Theory]
    [InlineData("\r\n")]
    [InlineData("\n")]
    [InlineData("\r")]
    public void ChangePort_WithFormattedJson_ChangesOnlyTheKestrelPortDigits(string newLine)
    {
        // Arrange
        string[] lines =
        [
            "{",
            "  // \"Url\": \"http://*:5028\" ქართული",
            "  \"WebAgent\": { \"Url\": \"http://*:5028\" },",
            "  \"Kestrel\": {",
            "    \"Endpoints\": {",
            "      \"Http\": {",
            "        \"Url\":   \"http://*:5028\"",
            "      }",
            "    }",
            "  }",
            "}"
        ];
        string json = string.Join(newLine, lines) + newLine;
        lines[6] = "        \"Url\":   \"http://*:5029\"";

        // Act
        string? result = KestrelPortChanger.ChangePort(json, 5028, 5029);

        // Assert
        Assert.Equal(string.Join(newLine, lines) + newLine, result);
    }

    //Json.NET reads single-quoted strings too
    [Fact]
    public void ChangePort_WithSingleQuotedUrl_ChangesThePort()
    {
        Assert.Equal("{'Kestrel':{'Endpoints':{'Http':{'Url':'http://*:5029'}}}}",
            KestrelPortChanger.ChangePort("{'Kestrel':{'Endpoints':{'Http':{'Url':'http://*:5028'}}}}", 5028, 5029));
    }

    //a longer port moves the text after it, so the later Url must be changed first
    [Fact]
    public void ChangePort_WithSeveralUrlsAndALongerPort_ChangesEveryUrl()
    {
        // Arrange
        const string json =
            """{"Kestrel":{"Endpoints":{"A":{"Url":"http://*:80"},"B":{"Url":"http://localhost:80"}}}}""";

        // Act
        string? result = KestrelPortChanger.ChangePort(json, 80, 8080);

        // Assert
        Assert.Equal("""{"Kestrel":{"Endpoints":{"A":{"Url":"http://*:8080"},"B":{"Url":"http://localhost:8080"}}}}""",
            result);
    }

    [Fact]
    public void ChangePort_WithMinifiedJson_ChangesThePort()
    {
        Assert.Equal(KestrelJson("http://*:5029"),
            KestrelPortChanger.ChangePort(KestrelJson("http://*:5028"), 5028, 5029));
    }

    [Fact]
    public void ChangePort_WithSeveralEndpoints_ChangesOnlyTheUrlsWithTheOldPort()
    {
        // Arrange
        const string json = """
                            { "Kestrel": { "Endpoints": {
                              "Http": { "Url": "http://*:5028" },
                              "Https": { "Url": "https://*:5443" },
                              "Local": { "Url": "http://localhost:5028/api" } } } }
                            """;
        const string expected = """
                                { "Kestrel": { "Endpoints": {
                                  "Http": { "Url": "http://*:5029" },
                                  "Https": { "Url": "https://*:5443" },
                                  "Local": { "Url": "http://localhost:5029/api" } } } }
                                """;

        // Act
        string? result = KestrelPortChanger.ChangePort(json, 5028, 5029);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(" http://*:5080 ", " http://*:5081 ")]
    [InlineData("http://[::]:5080", "http://[::]:5081")]
    [InlineData("http://*:05080/", "http://*:5081/")]
    public void ChangePort_WithUrlForms_ChangesOnlyThePortDigits(string address, string expected)
    {
        Assert.Equal(KestrelJson(expected), KestrelPortChanger.ChangePort(KestrelJson(address), 5080, 5081));
    }

    [Theory]
    [InlineData("""{ "Kestrel": { "Endpoints": { "Http": { "Url": "http://*:5031" } } } }""")]
    [InlineData("""{ "Kestrel": { "Url": "http://*:5028" }, "Urls": "http://*:5028" }""")]
    public void ChangePort_WithoutKestrelEndpointUrlWithTheOldPort_ReturnsNull(string json)
    {
        Assert.Null(KestrelPortChanger.ChangePort(json, 5028, 5029));
    }

    //an escaped Url can not be changed without rewriting its text
    [Fact]
    public void ChangePort_WithEscapedUrl_ReturnsNull()
    {
        Assert.Null(KestrelPortChanger.ChangePort(KestrelJson(@"http:\/\/*:5028"), 5028, 5029));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ChangePortInFile_WhenThePortIsThere_ChangesItAndKeepsTheBom(bool withBom)
    {
        // Arrange
        byte[] bom = withBom ? [0xEF, 0xBB, 0xBF] : [];
        File.WriteAllBytes(_fileName, [.. bom, .. Encoding.UTF8.GetBytes(FormattedJson("5028"))]);

        // Act
        string? error = KestrelPortChanger.ChangePortInFile(_fileName, 5028, 5029);

        // Assert
        Assert.Null(error);
        Assert.Equal([.. bom, .. Encoding.UTF8.GetBytes(FormattedJson("5029"))], File.ReadAllBytes(_fileName));
    }

    [Fact]
    public void ChangePortInFile_WhenThePortIsNotThere_ReturnsTheReasonAndKeepsTheFile()
    {
        // Arrange
        File.WriteAllText(_fileName, KestrelJson("http://*:5031"));

        // Act
        string? error = KestrelPortChanger.ChangePortInFile(_fileName, 5028, 5029);

        // Assert
        Assert.Equal(
            $"App Settings Json Source File {_fileName} has no Kestrel endpoint Url with port 5028 that can be changed in place",
            error);
        Assert.Equal(KestrelJson("http://*:5031"), File.ReadAllText(_fileName));
    }

    [Fact]
    public void ChangePortInFile_WithInvalidJson_ReturnsTheReasonAndKeepsTheFile()
    {
        // Arrange
        File.WriteAllText(_fileName, "{ not json");

        // Act
        string? error = KestrelPortChanger.ChangePortInFile(_fileName, 5028, 5029);

        // Assert
        Assert.StartsWith($"App Settings Json Source File {_fileName} was not changed: ", error,
            StringComparison.Ordinal);
        Assert.Equal("{ not json", File.ReadAllText(_fileName));
    }

    //a folder can not be read as a file (access is denied)
    [Fact]
    public void ChangePortInFile_WhenThePathIsAFolder_ReturnsTheReason()
    {
        // Arrange
        Directory.CreateDirectory(_folderName);

        // Act
        string? error = KestrelPortChanger.ChangePortInFile(_folderName, 5028, 5029);

        // Assert
        Assert.StartsWith($"App Settings Json Source File {_folderName} was not changed: ", error,
            StringComparison.Ordinal);
    }

    [Fact]
    public void ChangePortInFile_WithMissingFile_ReturnsTheReason()
    {
        // Act
        string? error = KestrelPortChanger.ChangePortInFile(_fileName, 5028, 5029);

        // Assert
        Assert.StartsWith($"App Settings Json Source File {_fileName} was not changed: ", error,
            StringComparison.Ordinal);
        Assert.False(File.Exists(_fileName));
    }

    //a byte that is not UTF-8 would be lost by the rewrite, so the file is not changed
    [Fact]
    public void ChangePortInFile_WithInvalidUtf8_ReturnsTheReasonAndKeepsTheFile()
    {
        // Arrange
        byte[] bytes =
        [
            .. Encoding.UTF8.GetBytes(KestrelJson("http://*:5028")[..^1] + ",\"Name\":\""), 0xFF,
            .. Encoding.UTF8.GetBytes("\"}")
        ];
        File.WriteAllBytes(_fileName, bytes);

        // Act
        string? error = KestrelPortChanger.ChangePortInFile(_fileName, 5028, 5029);

        // Assert
        Assert.StartsWith($"App Settings Json Source File {_fileName} was not changed: ", error,
            StringComparison.Ordinal);
        Assert.Equal(bytes, File.ReadAllBytes(_fileName));
    }

    private static string KestrelJson(string url)
    {
        return "{\"Kestrel\":{\"Endpoints\":{\"Http\":{\"Url\":\"" + url + "\"}}}}";
    }

    private static string FormattedJson(string port)
    {
        return "{\r\n  \"Kestrel\": { \"Endpoints\": { \"Http\": { \"Url\": \"http://*:" + port +
               "\" } } },\r\n  \"Name\": \"ქართული\"\r\n}";
    }
}
