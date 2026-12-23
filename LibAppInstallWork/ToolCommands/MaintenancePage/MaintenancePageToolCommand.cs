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

    //პირველი ჩართვისას nginx პარამეტრებს ფონურად ტვირთავს და საიტს ცოტა ხანს ისევ ძველი პროცესი პასუხობს, ამიტომ
    //მოსალოდნელ პასუხს რამდენიმე ცდა ელოდება
    private const int CheckAttempts = 10;
    private static readonly TimeSpan CheckTimeout = TimeSpan.FromSeconds(30);
    private readonly TimeSpan _checkDelay;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger _logger;
    private readonly MaintenancePageParameters _parameters;

    public MaintenancePageToolCommand(ILogger logger, IHttpClientFactory httpClientFactory,
        MaintenancePageParameters parameters, IParametersManager parametersManager) : this(logger, httpClientFactory,
        parameters, parametersManager, TimeSpan.FromSeconds(1))
    {
    }

    //ცდებს შორის ლოდინი პარამეტრადაა გამოტანილი, რომ ტესტებმა არ იცადონ
    // ReSharper disable once ConvertToPrimaryConstructor
    internal MaintenancePageToolCommand(ILogger logger, IHttpClientFactory httpClientFactory,
        MaintenancePageParameters parameters, IParametersManager parametersManager, TimeSpan checkDelay) : base(logger,
        parameters.PageFileName is null ? TurnOffActionName : TurnOnActionName, parameters, parametersManager,
        parameters.PageFileName is null ? TurnOffActionName : TurnOnActionName, true)
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _parameters = parameters;
        _checkDelay = checkDelay;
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

            int statusCode = 0;
            for (int attempt = 1; attempt <= CheckAttempts; attempt++)
            {
                if (attempt > 1)
                {
                    await Task.Delay(_checkDelay, timeout.Token);
                }

                // ReSharper disable once using
                using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(address));
                //ყოველი ცდა ახალი კავშირით, რომ nginx-ის ძველმა პროცესმა არ უპასუხოს
                request.Headers.ConnectionClose = true;
                // ReSharper disable once using
                using HttpResponseMessage response = await httpClient.SendAsync(request, timeout.Token);
                statusCode = (int)response.StatusCode;
                if (turnedOn
                        ? response.StatusCode == HttpStatusCode.ServiceUnavailable
                        : response.StatusCode < HttpStatusCode.InternalServerError)
                {
                    StShared.ConsoleWriteInformationLine(_logger, true, "{0} answers {1}, as expected", address,
                        statusCode);
                    return true;
                }
            }

            StShared.WriteErrorLine($"The server switched {siteDomain}, but {address} answers {statusCode}", true,
                _logger);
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
