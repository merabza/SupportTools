using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SupportToolsData;
using SupportToolsData.Models;

namespace LibAppInstallWork.ToolCommands.MaintenancePage;

// ReSharper disable once UnusedType.Global
public sealed class MaintenancePageTurnOffToolCommandFactoryStrategy : IToolCommandFactoryStrategy
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<MaintenancePageTurnOffToolCommandFactoryStrategy> _logger;

    // ReSharper disable once ConvertToPrimaryConstructor
    public MaintenancePageTurnOffToolCommandFactoryStrategy(
        ILogger<MaintenancePageTurnOffToolCommandFactoryStrategy> logger, IHttpClientFactory httpClientFactory)
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
    }

    public string ToolCommandName => nameof(EProjectServerTools.MaintenancePageTurnOff);

    public async ValueTask<IToolCommand?> CreateToolCommand(IParametersManager parametersManager,
        IFactoryStrategyParameters factoryStrategyParameters, CancellationToken cancellationToken = default)
    {
        var strategyParameters = (ProjectServerToolsFactoryStrategyParameters)factoryStrategyParameters;
        var maintenancePageParameters = await MaintenancePageParameters.Create(
            (SupportToolsParameters)parametersManager.Parameters, strategyParameters.ProjectName,
            strategyParameters.ServerInfo, false, cancellationToken);
        return maintenancePageParameters is null
            ? null
            : new MaintenancePageToolCommand(_logger, _httpClientFactory, maintenancePageParameters,
                parametersManager);
    }
}
