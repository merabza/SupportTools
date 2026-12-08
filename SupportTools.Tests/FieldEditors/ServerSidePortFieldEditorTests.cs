using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using SupportTools.FieldEditors;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.FieldEditors;

//A new Server Side Port is offered to the Kestrel endpoint of the App Settings Json Source File too: the service listens
//on that port and Open Port opens it, while the WebAgent checks the version on Server Side Port
[Collection(ConsoleCaptureCollection.Name)]
public sealed class ServerSidePortFieldEditorTests : IDisposable
{
    private readonly string _appSettingsFileName = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.json");
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly List<(string FieldName, int DefaultValue)> _inputs = [];
    private readonly TextWriter _originalConsoleOutput;
    private readonly List<(string Question, bool DefaultValue)> _questions = [];
    private bool _answer = true;

    public ServerSidePortFieldEditorTests()
    {
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        File.Delete(_appSettingsFileName);
    }

    //after the change Open Port shows and opens the new port
    [Fact]
    public async Task UpdateField_WhenTheFileHasTheOldPort_AsksAndChangesTheFile()
    {
        // Arrange
        await File.WriteAllTextAsync(_appSettingsFileName, KestrelJson("http://*:5028"));
        ServerInfoModel serverInfo = CreateServerInfo(5028);

        // Act
        await CreateSut(5029).UpdateField(null, serverInfo);

        // Assert
        Assert.Equal([("Server Side Port", 5028)], _inputs);
        Assert.Equal([(Question(5028, 5029), true)], _questions);
        Assert.Equal(5029, serverInfo.ServerSidePort);
        Assert.Equal(KestrelJson("http://*:5029"), await File.ReadAllTextAsync(_appSettingsFileName));
        Assert.Equal("port 5029", OpenPortFieldEditor.GetPortsText(serverInfo));
    }

    [Fact]
    public async Task UpdateField_WhenTheAnswerIsNo_ChangesOnlyServerSidePort()
    {
        // Arrange
        await File.WriteAllTextAsync(_appSettingsFileName, KestrelJson("http://*:5028"));
        ServerInfoModel serverInfo = CreateServerInfo(5028);
        _answer = false;

        // Act
        await CreateSut(5029).UpdateField(null, serverInfo);

        // Assert
        Assert.Equal([(Question(5028, 5029), true)], _questions);
        Assert.Equal(5029, serverInfo.ServerSidePort);
        Assert.Equal(KestrelJson("http://*:5028"), await File.ReadAllTextAsync(_appSettingsFileName));
    }

    //a Server Side Port changed before this editor existed: entering the same port again offers the change
    [Fact]
    public async Task UpdateField_WhenTheSamePortIsEnteredAndTheFileDiffers_AsksAndChangesTheFile()
    {
        // Arrange
        await File.WriteAllTextAsync(_appSettingsFileName, KestrelJson("http://*:5028"));
        ServerInfoModel serverInfo = CreateServerInfo(5029);

        // Act
        await CreateSut(5029).UpdateField(null, serverInfo);

        // Assert
        Assert.Equal([(Question(5028, 5029), true)], _questions);
        Assert.Equal(KestrelJson("http://*:5029"), await File.ReadAllTextAsync(_appSettingsFileName));
    }

    //the file has the new port already; 0 means that the WebAgent does not check the version (the WebAgent's own records)
    [Theory]
    [InlineData("http://*:5029", 5029)]
    [InlineData("http://*:5031", 0)]
    [InlineData("http://*:5031", -1)]
    public async Task UpdateField_WhenTheFileNeedsNoChange_DoesNotAsk(string address, int newPort)
    {
        // Arrange
        await File.WriteAllTextAsync(_appSettingsFileName, KestrelJson(address));
        ServerInfoModel serverInfo = CreateServerInfo(5028);

        // Act
        await CreateSut(newPort).UpdateField(null, serverInfo);

        // Assert
        Assert.Empty(_questions);
        Assert.Equal(newPort, serverInfo.ServerSidePort);
        Assert.Equal(KestrelJson(address), await File.ReadAllTextAsync(_appSettingsFileName));
    }

    //of several ports the one of the old Server Side Port changes
    [Fact]
    public async Task UpdateField_WhenTheFileHasSeveralPorts_ChangesTheOldServerSidePort()
    {
        // Arrange
        await File.WriteAllTextAsync(_appSettingsFileName, TwoEndpointsJson("5028"));
        ServerInfoModel serverInfo = CreateServerInfo(5028);

        // Act
        await CreateSut(5029).UpdateField(null, serverInfo);

        // Assert
        Assert.Equal([(Question(5028, 5029), true)], _questions);
        Assert.Equal(TwoEndpointsJson("5029"), await File.ReadAllTextAsync(_appSettingsFileName));
    }

    //of several ports none is the old Server Side Port, so it is unknown which one to change
    [Fact]
    public async Task UpdateField_WhenNoneOfSeveralPortsIsTheOldOne_DoesNotAsk()
    {
        // Arrange
        await File.WriteAllTextAsync(_appSettingsFileName, TwoEndpointsJson("5030"));
        ServerInfoModel serverInfo = CreateServerInfo(5028);

        // Act
        await CreateSut(5029).UpdateField(null, serverInfo);

        // Assert
        Assert.Empty(_questions);
        Assert.Equal(TwoEndpointsJson("5030"), await File.ReadAllTextAsync(_appSettingsFileName));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public async Task UpdateField_WithoutFileName_ChangesOnlyServerSidePort(string? fileName)
    {
        // Arrange
        var serverInfo = new ServerInfoModel { ServerSidePort = 5028, AppSettingsJsonSourceFileName = fileName };

        // Act
        await CreateSut(5029).UpdateField(null, serverInfo);

        // Assert
        Assert.Empty(_questions);
        Assert.Equal(5029, serverInfo.ServerSidePort);
    }

    [Fact]
    public async Task UpdateField_WhenTheFileIsMissing_ChangesOnlyServerSidePort()
    {
        // Arrange
        ServerInfoModel serverInfo = CreateServerInfo(5028);

        // Act
        await CreateSut(5029).UpdateField(null, serverInfo);

        // Assert
        Assert.Empty(_questions);
        Assert.Equal(5029, serverInfo.ServerSidePort);
        Assert.False(File.Exists(_appSettingsFileName));
    }

    //the public constructor reads the port from the console: the test host has no real console, so the input throws
    //after its prompt with the current port is printed, and nothing is changed
    [Fact]
    public async Task PublicConstructor_WhenUpdatingField_PromptsWithTheCurrentPort()
    {
        // Arrange
        await File.WriteAllTextAsync(_appSettingsFileName, KestrelJson("http://*:5028"));
        ServerInfoModel serverInfo = CreateServerInfo(5028);
        var sut = new ServerSidePortFieldEditor(nameof(ServerInfoModel.ServerSidePort));

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await sut.UpdateField(null, serverInfo));

        // Assert
        Assert.Contains("Server Side Port [5028]: ", _consoleOutput.ToString(), StringComparison.Ordinal);
        Assert.Equal(5028, serverInfo.ServerSidePort);
    }

    //an escaped Url is read, but can not be changed in place: the reason is shown and the file stays
    [Fact]
    public async Task UpdateField_WhenTheFileCanNotBeChanged_ShowsTheReason()
    {
        // Arrange
        await File.WriteAllTextAsync(_appSettingsFileName, KestrelJson(@"http:\/\/*:5028"));
        ServerInfoModel serverInfo = CreateServerInfo(5028);

        // Act
        await CreateSut(5029).UpdateField(null, serverInfo);

        // Assert
        Assert.Equal([(Question(5028, 5029), true)], _questions);
        Assert.Contains(
            $"[ERROR] App Settings Json Source File {_appSettingsFileName} has no Kestrel endpoint Url with port 5028 that can be changed in place",
            _consoleOutput.ToString(), StringComparison.Ordinal);
        Assert.Equal(KestrelJson(@"http:\/\/*:5028"), await File.ReadAllTextAsync(_appSettingsFileName));
    }

    private ServerSidePortFieldEditor CreateSut(int enteredPort)
    {
        return new ServerSidePortFieldEditor(nameof(ServerInfoModel.ServerSidePort), (fieldName, defaultValue) =>
        {
            _inputs.Add((fieldName, defaultValue));
            return enteredPort;
        }, (question, defaultValue) =>
        {
            _questions.Add((question, defaultValue));
            return _answer;
        });
    }

    private ServerInfoModel CreateServerInfo(int serverSidePort)
    {
        return new ServerInfoModel
        {
            ServerSidePort = serverSidePort, AppSettingsJsonSourceFileName = _appSettingsFileName
        };
    }

    private string Question(int filePort, int newPort)
    {
        return
            $"Kestrel endpoint port in App Settings Json Source File {_appSettingsFileName} is {filePort}. Change it to {newPort}?";
    }

    private static string KestrelJson(string url)
    {
        return "{ \"Kestrel\": { \"Endpoints\": { \"Http\": { \"Url\": \"" + url + "\" } } } }";
    }

    private static string TwoEndpointsJson(string httpPort)
    {
        return "{ \"Kestrel\": { \"Endpoints\": { \"Http\": { \"Url\": \"http://*:" + httpPort +
               "\" }, \"Https\": { \"Url\": \"https://*:5443\" } } } }";
    }
}
