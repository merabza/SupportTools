using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SupportToolsData;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace LibAppInstallWork.ToolCommands.HtmlUpdater;

// ReSharper disable once UnusedType.Global
public sealed class HtmlUpdaterToolCommandFactoryStrategy : IToolCommandFactoryStrategy
{
    private readonly IApplication _app;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<HtmlUpdaterToolCommandFactoryStrategy> _logger;

    // ReSharper disable once ConvertToPrimaryConstructor
    public HtmlUpdaterToolCommandFactoryStrategy(IApplication app,
        ILogger<HtmlUpdaterToolCommandFactoryStrategy> logger, IHttpClientFactory httpClientFactory)
    {
        _app = app;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
    }

    public string ToolCommandName => nameof(EProjectServerTools.HtmlUpdater);

    public async ValueTask<IToolCommand?> CreateToolCommand(IParametersManager parametersManager,
        IFactoryStrategyParameters factoryStrategyParameters, CancellationToken cancellationToken = default)
    {
        var projectServerToolsFactoryStrategyParameters =
            (ProjectServerToolsFactoryStrategyParameters)factoryStrategyParameters;
        string projectName = projectServerToolsFactoryStrategyParameters.ProjectName;
        ServerInfoModel serverInfo = projectServerToolsFactoryStrategyParameters.ServerInfo;

        var supportToolsParameters = (SupportToolsParameters)parametersManager.Parameters;

        HtmlUpdaterParameters? htmlUpdaterParameters =
            await HtmlUpdaterParameters.Create(supportToolsParameters, projectName, serverInfo,
                cancellationToken: cancellationToken);
        if (htmlUpdaterParameters is not null)
        {
            return new HtmlUpdaterToolCommand(_app.AppName, _logger, _httpClientFactory, htmlUpdaterParameters,
                parametersManager);
        }

        StShared.WriteErrorLine("htmlUpdaterParameters is null", true);
        return null;
    }
}
