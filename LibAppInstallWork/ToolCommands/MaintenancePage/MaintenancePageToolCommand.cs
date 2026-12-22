using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliParameters;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SystemTools.SharedKernel;
using SystemTools.SystemToolsShared;
using ToolsManagement.Installer.ProjectManagers;

namespace LibAppInstallWork.ToolCommands.MaintenancePage;

//საიტის გადართვა დროებით გვერდზე („მიმდინარეობს სამუშაოები“) და უკან. სერვერზე გადართვას WebAgent-ი აკეთებს, შემდეგ
//აქედან მოწმდება, საიტი მართლა გადაირთო თუ არა: დროებით გვერდს კოდი 503 აქვს
public sealed class MaintenancePageToolCommand : ToolCommand
{
    private const string TurnOnActionName = "Turn On Maintenance Page";
    private const string TurnOffActionName = "Turn Off Maintenance Page";
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(20);
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger _logger;
    private readonly MaintenancePageParameters _parameters;

    // ReSharper disable once ConvertToPrimaryConstructor
    public MaintenancePageToolCommand(ILogger logger, IHttpClientFactory httpClientFactory,
        MaintenancePageParameters parameters, IParametersManager parametersManager) : base(logger,
        parameters.PageFileName is null ? TurnOffActionName : TurnOnActionName, parameters, parametersManager,
        parameters.PageFileName is null ? TurnOffActionName : TurnOnActionName, true)
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _parameters = parameters;
    }

    protected override async ValueTask<bool> RunAction(CancellationToken cancellationToken = default)
    {
        string siteDomain = _parameters.SiteDomain;
        bool turnOn = _parameters.PageFileName is not null;

        IProjectsManager? projectsManager = ProjectsManagersFactory.CreateProjectsManager(_logger, _httpClientFactory,
            _parameters.InstallerBaseParameters.WebAgentForInstall,
            _parameters.InstallerBaseParameters.LocalInstallerSettings?.InstallFolder, false);
        if (projectsManager is null)
        {
            StShared.WriteErrorLine($"projects manager is not created for site {siteDomain}", true, _logger);
            return false;
        }

        Result result = _parameters.PageFileName is null
            ? await projectsManager.TurnOffMaintenancePage(siteDomain, cancellationToken)
            : await projectsManager.TurnOnMaintenancePage(siteDomain,
                await File.ReadAllTextAsync(_parameters.PageFileName, cancellationToken), cancellationToken);
        if (result.IsFailure)
        {
            StShared.WriteErrorLine(
                $"Maintenance page of {siteDomain} is not turned {(turnOn ? "on" : "off")}", true, _logger);
            result.Error.PrintErrorsOnConsole();
            return false;
        }

        return await CheckSite(siteDomain, turnOn, cancellationToken);
    }

    private async ValueTask<bool> CheckSite(string siteDomain, bool turnedOn, CancellationToken cancellationToken)
    {
        string address = $"https://{siteDomain}/";
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(CheckTimeout);
            // ReSharper disable once using
            using HttpClient httpClient = _httpClientFactory.CreateClient();
            // ReSharper disable once using
            using HttpResponseMessage response = await httpClient.GetAsync(new Uri(address), timeout.Token);

            bool isOk = turnedOn
                ? response.StatusCode == HttpStatusCode.ServiceUnavailable
                : response.StatusCode < HttpStatusCode.InternalServerError;
            if (isOk)
            {
                StShared.ConsoleWriteInformationLine(_logger, true, "{0} answers {1}, as expected", address,
                    (int)response.StatusCode);
                return true;
            }

            StShared.WriteErrorLine(
                $"The server switched {siteDomain}, but {address} answers {(int)response.StatusCode}", true, _logger);
            return false;
        }
        catch (Exception ex) when (ex is HttpRequestException ||
                                   ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            StShared.WriteErrorLine(
                $"The server switched {siteDomain}, but {address} can not be checked: {ex.Message}", true, _logger);
            return false;
        }
    }
}
