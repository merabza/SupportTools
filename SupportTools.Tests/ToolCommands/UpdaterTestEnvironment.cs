using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LibGitData.Models;
using Newtonsoft.Json.Linq;
using ParametersManagement.LibApiClientParameters;
using ParametersManagement.LibFileParameters.Models;
using SupportToolsData;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;
using Xunit;

namespace SupportTools.Tests.ToolCommands;

//the parameters of a remote service project whose code is a real throwaway git, with a package that was built after
//its last commit already in the exchange storage (a local folder), so Program Updater reuses it and runs no dotnet.
//The WebAgent is a routing HttpMessageHandler; its address is 127.0.0.1:0, so the message hub fails at once
internal sealed class UpdaterTestEnvironment : IDisposable
{
    public const string ProjectName = "MyService";
    public const string ServerName = "Srv";
    public const string EnvironmentName = "Prod";
    public const string Runtime = "linux-x64";
    public const string DateMask = "yyyyMMddHHmmssfff";
    private const string ExchangeName = "Exchange";
    private const string WebAgentName = "Srv.WebAgent";
    private const string SchemaName = "KeepNewest";

    private readonly string _tempFolder = Directory.CreateTempSubdirectory("SupportToolsTests_").FullName;

    public UpdaterTestEnvironment()
    {
        ProjectFolder = Path.Combine(_tempFolder, "Project");
        string gitFolder = GitTestRepositories.InitRepository(Path.Combine(ProjectFolder, "Repo"));
        string mainProjectFolder = Path.Combine(gitFolder, ProjectName);
        Directory.CreateDirectory(mainProjectFolder);
        File.WriteAllText(Path.Combine(mainProjectFolder, $"{ProjectName}.csproj"), "<Project />");
        GitTestRepositories.RunGit("-C", gitFolder, "add", "--all");
        GitTestRepositories.RunGit("-C", gitFolder, "commit", "-m", "Initial");

        ExchangeFolder = Path.Combine(_tempFolder, ExchangeName);
        Directory.CreateDirectory(ExchangeFolder);
        string settingsFolder = Path.Combine(_tempFolder, "Settings");
        Directory.CreateDirectory(settingsFolder);
        SettingsFileName = Path.Combine(settingsFolder, "appsettings.json");
        File.WriteAllText(SettingsFileName,
            """{ "Kestrel": { "Endpoints": { "Http": { "Url": "http://*:5051" } } }, "VersionInfo": { "AppSettingsVersion": "1.1" } }""");

        ServerInfo = new ServerInfoModel
        {
            ServerName = ServerName,
            EnvironmentName = EnvironmentName,
            WebAgentNameForCheck = WebAgentName,
            ServerSidePort = 5051,
            ApiVersionId = "v1",
            AppSettingsJsonSourceFileName = SettingsFileName,
            ServiceUserName = "svc"
        };

        Parameters = new SupportToolsParameters
        {
            PublisherWorkFolder = Path.Combine(_tempFolder, "Work"),
            ParametersFileDateMask = DateMask,
            ParametersFileExtension = ".json",
            ProgramArchiveDateMask = DateMask,
            ProgramArchiveExtension = ".zip",
            FileStorageNameForExchange = ExchangeName,
            SmartSchemaNameForExchange = SchemaName,
            SmartSchemaNameForLocal = SchemaName,
            Projects =
                new Dictionary<string, ProjectModel>
                {
                    [ProjectName] = new()
                    {
                        ProjectType = EProjectType.IsService,
                        ProjectFolderName = ProjectFolder,
                        MainProjectName = ProjectName,
                        GitProjectNames = ["Repo"],
                        ServerInfos = new Dictionary<string, ServerInfoModel> { ["key"] = ServerInfo }
                    }
                },
            Servers =
                new Dictionary<string, ServerDataModel>
                {
                    [ServerName] = new() { WebAgentName = WebAgentName, Runtime = Runtime }
                },
            Gits = new Dictionary<string, GitDataModel> { ["Repo"] = new() { GitProjectFolderName = "Repo" } },
            GitProjects =
                new Dictionary<string, GitProjectDataModel>
                {
                    [ProjectName] = new()
                    {
                        GitName = "Repo",
                        ProjectRelativePath = Path.Combine("Repo", ProjectName),
                        ProjectFileName = $"{ProjectName}.csproj"
                    }
                },
            ApiClients =
                new Dictionary<string, ApiClientSettings>
                {
                    [WebAgentName] = new() { Server = "http://127.0.0.1:0/", ApiKey = "key" }
                },
            FileStorages =
                new Dictionary<string, FileStorageData>
                {
                    [ExchangeName] = new() { FileStoragePath = ExchangeFolder }
                },
            SmartSchemas = new Dictionary<string, SmartSchema>
            {
                [SchemaName] = new()
                {
                    LastPreserveCount = 1,
                    Details = [new SmartSchemaDetail { PeriodType = EPeriodType.Day, PreserveCount = 1 }]
                }
            }
        };
    }

    public string ProjectFolder { get; }
    public string ExchangeFolder { get; }
    public string SettingsFileName { get; }
    public ServerInfoModel ServerInfo { get; }
    public SupportToolsParameters Parameters { get; }
    public WebAgentHandler WebAgent { get; } = new();

    public static string PackageVersion =>
        AssemblyName.GetAssemblyName(typeof(FactAttribute).Assembly.Location).Version!.ToString();

    public void Dispose()
    {
        GitTestRepositories.DeleteFolder(_tempFolder);
    }

    //a package of the project's runtime (no server name), built an hour after now (so after the last commit), holding
    //xunit's DLL as the main DLL
    public string AddPackage()
    {
        string fileName =
            $"{ProjectName}-{Runtime}-{DateTime.Now.AddHours(1).ToString(DateMask, CultureInfo.InvariantCulture)}.zip";
        using ZipArchive archive = ZipFile.Open(Path.Combine(ExchangeFolder, fileName), ZipArchiveMode.Create);
        archive.CreateEntryFromFile(typeof(FactAttribute).Assembly.Location, $"{ProjectName}.dll");
        return fileName;
    }

    public FakeHttpClientFactory CreateHttpClientFactory()
    {
        return new FakeHttpClientFactory(WebAgent);
    }

    //the version written into the settings file uploaded to the exchange storage
    public string UploadedSettingsVersion()
    {
        string file = Directory.GetFiles(ExchangeFolder, "*.json").Single();
        return JObject.Parse(File.ReadAllText(file))["VersionInfo"]!["AppSettingsVersion"]!.Value<string>()!;
    }

    internal sealed class FakeHttpClientFactory : IHttpClientFactory
    {
        private readonly HttpMessageHandler _handler;

        // ReSharper disable once ConvertToPrimaryConstructor
        public FakeHttpClientFactory(HttpMessageHandler handler)
        {
            _handler = handler;
        }

        public HttpClient CreateClient(string name)
        {
            return new HttpClient(_handler, false);
        }
    }

    //answers by the end of the path: a registered answer gives its status and body, the rest 404
    internal sealed class WebAgentHandler : HttpMessageHandler
    {
        private readonly Dictionary<string, Func<(HttpStatusCode, string)>> _responses = [];

        public List<string> Requests { get; } = [];

        //the bodies of the requests, in the order of Requests (empty when there is none)
        public List<string> Bodies { get; } = [];

        public void Respond(string methodAndPathEnd, Func<(HttpStatusCode, string)> response)
        {
            _responses[methodAndPathEnd] = response;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string requestText = $"{request.Method} {request.RequestUri!.AbsolutePath}";
            Requests.Add(requestText);
            Bodies.Add(request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken));
            (HttpStatusCode statusCode, string body) = _responses
                .Where(x => requestText.StartsWith(x.Key.Split(' ')[0] + " ", StringComparison.Ordinal) &&
                            requestText.EndsWith(x.Key.Split(' ')[1], StringComparison.Ordinal)).Select(x => x.Value())
                .DefaultIfEmpty((HttpStatusCode.NotFound, string.Empty)).First();
            return new HttpResponseMessage(statusCode)
            {
                RequestMessage = request, Content = new StringContent(body, Encoding.UTF8, "text/plain")
            };
        }
    }
}
