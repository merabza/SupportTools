using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using LibAppInstallWork.ToolCommands.ServiceInstallScriptCreator;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace SupportTools.Tests.ServiceInstallScriptCreator;

public sealed class CreateServiceInstallScriptToolActionTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"ServiceInstallScript-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    [Fact]
    public async Task Run_WithPorts_OpensEachPortBeforeTheServiceStarts()
    {
        string script = await CreateScript([5051, 5443]);

        int open5051 = script.IndexOf("\nopen_port 5051\n", StringComparison.Ordinal);
        int open5443 = script.IndexOf("\nopen_port 5443\n", StringComparison.Ordinal);
        int moveFiles = script.IndexOf("sudo mv -v $expandedFolderName/*", StringComparison.Ordinal);
        int serviceStart = script.IndexOf("sudo systemctl start $serviceEnvName.service", StringComparison.Ordinal);
        Assert.True(moveFiles > 0 && open5051 > moveFiles && open5443 > open5051 && serviceStart > open5443);
        Assert.Contains("open_port() {", script, StringComparison.Ordinal);
        Assert.Contains("sudo nft add element inet $webminTable $webminTcpPorts \"{ $1 }\"", script,
            StringComparison.Ordinal);
        Assert.Contains("Kestrel endpoints: 5051, 5443", script, StringComparison.Ordinal);
        Assert.DoesNotContain("\r", script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_WithoutPorts_OpensNoPort()
    {
        string script = await CreateScript([]);

        Assert.DoesNotContain("\nopen_port ", script, StringComparison.Ordinal);
        Assert.Contains("Kestrel endpoints: none, Open Port is off", script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_SettingsFile_IsDownloadedReadableOnlyByItsOwner()
    {
        string script = await CreateScript([]);

        int removeExisting = script.IndexOf("\nrm -f \"$downloadSettingsJsonFileName\"\n", StringComparison.Ordinal);
        int download =
            script.IndexOf(
                "\nif ! (umask 077 && curl -sS --fail -u \"$user:$pass\" " +
                "\"ftp://$ftpSite$directory$latestSettingsJsonFileName\" " +
                "-o \"$downloadSettingsJsonFileName\"); then\n", StringComparison.Ordinal);
        Assert.True(removeExisting > 0 && download > removeExisting);
        //umask მხოლოდ ამ curl-ს ეხება: პროგრამის ფაილები სერვისის მომხმარებელმა უნდა წაიკითხოს
        Assert.DoesNotContain("\numask ", script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_SettingsFile_GoesToTheServiceUserBeforeTheServiceStarts()
    {
        string script = await CreateScript([]);

        int moveFiles = script.IndexOf("sudo mv -v $expandedFolderName/*", StringComparison.Ordinal);
        int changeOwner =
            script.IndexOf("\nsudo chown -h \"$userName\" \"$projectInstallFullPath/$SettingsFileName\"\n",
                StringComparison.Ordinal);
        int serviceStart = script.IndexOf("sudo systemctl start $serviceEnvName.service", StringComparison.Ordinal);
        Assert.True(moveFiles > 0 && changeOwner > moveFiles && serviceStart > changeOwner);
        Assert.Contains("\nuserName=svcUser\n", script, StringComparison.Ordinal);
        Assert.Contains("\nUser=$userName\n", script, StringComparison.Ordinal);
    }

    //SupportTools#35: the program archive has no server and environment in its name, the settings file still has them
    [Fact]
    public async Task Run_WithoutSpaEnvMode_LooksForTheArchiveByProjectAndRuntime()
    {
        string script = await CreateScript([]);

        Assert.Contains("\ndownloadFilePrefix=\"App-linux-x64-\"\n", script, StringComparison.Ordinal);
        Assert.Contains("\ndownloadSettingsFilePrefix=\"$myHostname-$environmentName-$projectName-\"\n", script,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_WithSpaEnvMode_AddsTheModeToTheArchivePrefix()
    {
        string script = await CreateScript([], " dev ");

        Assert.Contains("\ndownloadFilePrefix=\"App-linux-x64-dev-\"\n", script, StringComparison.Ordinal);
    }

    //a prefix without a mode also matches the packages of a mode, whose names sort higher (a letter after a digit)
    [Fact]
    public async Task Run_ChoosesOnlyArchivesWithTheDateRightAfterThePrefix()
    {
        string script = await CreateScript([]);

        Assert.Contains(
            "datePart=${f#\"$downloadFilePrefix\"}\n" +
            "    if [[ $datePart != *-* ]] && [[ $f > $zipfilename ]]; then\n", script, StringComparison.Ordinal);
    }

    //the process line is "dotnet <main dll>": the old check grepped the service name, found nothing and never stopped
    //the service, so the old process kept running over the new files and loaded new assemblies next to its old ones
    [Fact]
    public async Task Run_StopsTheServiceAndEveryProcessOfTheMainDllBeforeTheFilesAreReplaced()
    {
        string script = await CreateScript([]);

        int stop = script.IndexOf("\nsudo systemctl stop $serviceEnvName.service 2>/dev/null\n",
            StringComparison.Ordinal);
        int kill = script.IndexOf("\n  sudo kill $(pgrep -f \"$mainDllFileName\")\n", StringComparison.Ordinal);
        int forceKill = script.IndexOf("\n    sudo kill -9 $(pgrep -f \"$mainDllFileName\")\n",
            StringComparison.Ordinal);
        int removeOldFiles = script.IndexOf("\nrm -rf $projectInstallFullPath/*\n", StringComparison.Ordinal);
        Assert.True(stop > 0 && kill > stop && forceKill > kill && removeOldFiles > forceKill);
        Assert.DoesNotContain("grep $serviceEnvName", script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Run_ReloadsSystemdBeforeTheServiceStarts()
    {
        string script = await CreateScript([]);

        int writeUnit = script.IndexOf("cat >$serviceConfigFileName <<fin", StringComparison.Ordinal);
        int reload = script.IndexOf("\nsudo systemctl daemon-reload\n", StringComparison.Ordinal);
        int start = script.IndexOf("\nsudo systemctl start $serviceEnvName.service\n", StringComparison.Ordinal);
        Assert.True(writeUnit > 0 && reload > writeUnit && start > reload);
    }

    private async Task<string> CreateScript(int[] ports, string? spaEnvMode = null)
    {
        string scriptFileName = Path.Combine(_folder, "AppInstall.sh");
        var sut = new CreateServiceInstallScriptToolAction(NullLogger.Instance, scriptFileName, ports, "ftp.example",
            "ftpUser", "/install/", "App", "sig", "App description", "linux-x64", "Test", spaEnvMode,
            "/home/u/download", "/opt/apps", "appsettings.json", "svcUser");

        Assert.True(await sut.Run(CancellationToken.None));
        return await File.ReadAllTextAsync(scriptFileName);
    }
}
