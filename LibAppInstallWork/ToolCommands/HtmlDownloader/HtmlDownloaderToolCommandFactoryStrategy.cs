using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using LibAppInstallWork.ToolCommands.HtmlUpdater;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SupportToolsData;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace LibAppInstallWork.ToolCommands.HtmlDownloader;

// ReSharper disable once UnusedType.Global
public sealed class HtmlDownloaderToolCommandFactoryStrategy : IToolCommandFactoryStrategy
{
    private readonly IApplication _app;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<HtmlDownloaderToolCommandFactoryStrategy> _logger;

    // ReSharper disable once ConvertToPrimaryConstructor
    public HtmlDownloaderToolCommandFactoryStrategy(IApplication app,
        ILogger<HtmlDownloaderToolCommandFactoryStrategy> logger, IHttpClientFactory httpClientFactory)
    {
        _app = app;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
    }

    public string ToolCommandName => nameof(EProjectServerTools.HtmlDownloader);

    public async ValueTask<IToolCommand?> CreateToolCommand(IParametersManager parametersManager,
        IFactoryStrategyParameters factoryStrategyParameters, CancellationToken cancellationToken = default)
    {
        var projectServerToolsFactoryStrategyParameters =
            (ProjectServerToolsFactoryStrategyParameters)factoryStrategyParameters;
        string projectName = projectServerToolsFactoryStrategyParameters.ProjectName;
        ServerInfoModel serverInfo = projectServerToolsFactoryStrategyParameters.ServerInfo;

        var supportToolsParameters = (SupportToolsParameters)parametersManager.Parameters;

        //Download Html-ს Update Html-ის იგივე პარამეტრები სჭირდება: public_html, HtmlDeployFolder და ფაილსაცავი
        HtmlUpdaterParameters? htmlUpdaterParameters =
            await HtmlUpdaterParameters.Create(supportToolsParameters, projectName, serverInfo, true,
                cancellationToken);
        if (htmlUpdaterParameters is not null)
        {
            return new HtmlDownloaderToolCommand(_app.AppName, _logger, _httpClientFactory, htmlUpdaterParameters,
                parametersManager);
        }

        StShared.WriteErrorLine("htmlUpdaterParameters is null", true);
        return null;
    }
}
