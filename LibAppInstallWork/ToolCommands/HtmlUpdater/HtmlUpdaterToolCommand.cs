using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliParameters;
using LibAppInstallWork.ToolActions;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SystemTools.SharedKernel;
using SystemTools.SystemToolsShared;
using ToolsManagement.Installer.ProjectManagers;

namespace LibAppInstallWork.ToolCommands.HtmlUpdater;

//Update Html: public_html-ის არქივი ფაილსაცავში იტვირთება, შემდეგ WebAgent-ი (ან ლოკალური სერვერის შემთხვევაში
//ლოკალური ინსტალერი) მას ჩამოტვირთავს და HtmlDeployFolder-ში სრული სარკით გაშლის
public sealed class HtmlUpdaterToolCommand : ToolCommand
{
    private const string ActionName = "Update Html";
    private const string ActionDescription = "Update Html";
    private readonly string _appName;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger _logger;

    // ReSharper disable once ConvertToPrimaryConstructor
    public HtmlUpdaterToolCommand(string appName, ILogger logger, IHttpClientFactory httpClientFactory,
        HtmlUpdaterParameters htmlUpdaterParameters, IParametersManager parametersManager) : base(logger, ActionName,
        htmlUpdaterParameters, parametersManager, ActionDescription, true)
    {
        _appName = appName;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
    }

    private HtmlUpdaterParameters HtmlUpdaterParameters => (HtmlUpdaterParameters)Par;

    protected override async ValueTask<bool> RunAction(CancellationToken cancellationToken = default)
    {
        HtmlUpdaterParameters par = HtmlUpdaterParameters;

        //1. public_html-ის დაარქივება და ფაილსაცავში ატვირთვა
        var createHtmlArchiveAndUpload = new CreateHtmlArchiveAndUpload(_logger, par,
            ToolsManagement.Installer.Html.HtmlUpdater.GetArchivePrefix(par.ServerName, par.EnvironmentName,
                par.ProjectName));
        if (!await createHtmlArchiveAndUpload.Run(cancellationToken))
        {
            return false;
        }

        //2. სერვერის მხარეს არქივის ჩამოტვირთვა და ფაილების განახლება
        IIProjectsManagerWithFileStorage? projectsManager =
            ProjectsManagersFactory.CreateProjectsManagerWithFileStorage(_appName, _logger, _httpClientFactory,
                par.FileStorageForExchange, par.InstallerBaseParameters, true);
        if (projectsManager is null)
        {
            StShared.WriteErrorLine($"projects manager is not created for server {par.ServerName}", true, _logger);
            return false;
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Updating html of {ProjectName}/{EnvironmentName} in {HtmlDeployFolder}...",
                par.ProjectName, par.EnvironmentName, par.HtmlDeployFolder);
        }

        Result result = await projectsManager.UpdateHtml(par.ProjectName, par.EnvironmentName, par.HtmlDeployFolder,
            par.ArchiveDateMask, par.ArchiveExtension, cancellationToken);
        if (result.IsSuccess)
        {
            return true;
        }

        _logger.LogError("Html of project {ProjectName}/{EnvironmentName} is not updated", par.ProjectName,
            par.EnvironmentName);
        result.Error.PrintErrorsOnConsole();
        return false;
    }
}
