using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliParameters;
using LibAppInstallWork.ToolActions;
using LibAppInstallWork.ToolCommands.HtmlUpdater;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SystemTools.SharedKernel;
using SystemTools.SystemToolsShared;
using ToolsManagement.FileManagersMain;
using ToolsManagement.Installer.Html;
using ToolsManagement.Installer.ProjectManagers;
using WebAgentContracts.WebAgentProjectsApiContracts.V1.Responses;

namespace LibAppInstallWork.ToolCommands.HtmlDownloader;

//Download Html (Update Html-ის უკუპროცესი): WebAgent-ი (ან ლოკალური სერვერის შემთხვევაში ლოკალური ინსტალერი)
//HtmlDeployFolder-ს zip-ავს და გაცვლის ფაილსაცავში ტვირთავს, აქ არქივი ჩამოიტვირთება და სამუშაო ფოლდერში იშლება.
//ლოკალური public_html, თუ ცარიელი არ არის, ჯერ ფაილსაცავში ინახება სარეზერვო არქივად, შემდეგ კი სერვერის ფაილების
//ზუსტ სარკედ იქცევა. სერვერის მიერ შექმნილი stats და awstats ფოლდერები არც არქივებში იდება და არც სარკე ეხება:
//ლოკალური ასლები რჩება, არქივის ასლები (ძველი WebAgent-ი მათ ჯერ კიდევ აგზავნის) არ აიღება.
//ორივე არქივი ფაილსაცავში რჩება და ძველები SmartSchema-თი იშლება
public sealed class HtmlDownloaderToolCommand : ToolCommand
{
    private const string ActionName = "Download Html";
    private const string ActionDescription = "Download Html";
    private readonly string _appName;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger _logger;

    // ReSharper disable once ConvertToPrimaryConstructor
    public HtmlDownloaderToolCommand(string appName, ILogger logger, IHttpClientFactory httpClientFactory,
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

        string? workFolder = FileStat.CreateFolderIfNotExists(par.WorkFolder, true);
        if (workFolder is null)
        {
            StShared.WriteErrorLine($"Work folder {par.WorkFolder} can not be created", true, _logger);
            return false;
        }

        //1. სერვერის მხარეს html ფაილების დაარქივება და ფაილსაცავში ატვირთვა
        HtmlArchiveFileParameters? archive = await CreateServerArchive(par, cancellationToken);
        if (archive is null)
        {
            return false;
        }

        FileManager? exchangeFileManager =
            FileManagersFactory.CreateFileManager(true, _logger, workFolder, par.FileStorageForExchange);
        if (exchangeFileManager is null)
        {
            StShared.WriteErrorLine("cannot create file manager", true, _logger);
            return false;
        }

        string archiveFileFullName = Path.Combine(workFolder, archive.Name);
        string extractedFolder = Path.Combine(workFolder, Path.GetFileNameWithoutExtension(archive.Name));
        try
        {
            //2. არქივის ჩამოტვირთვა და სამუშაო ფოლდერში გაშლა, რომ დაზიანებულმა არქივმა public_html არ შეცვალოს
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("Downloading {ArchiveName}...", archive.Name);
            }

            if (!exchangeFileManager.DownloadFile(archive.Name, par.UploadTempExtension))
            {
                StShared.WriteErrorLine($"cannot download file {archive.Name}", true, _logger);
                return false;
            }

            if (Directory.Exists(extractedFolder))
            {
                Directory.Delete(extractedFolder, true);
            }

            await ZipFile.ExtractToDirectoryAsync(archiveFileFullName, extractedFolder, cancellationToken);

            //3. ლოკალური public_html-ის სარეზერვო ასლის ფაილსაცავში ატვირთვა
            if (Directory.EnumerateFileSystemEntries(par.PublicHtmlFolder).Any())
            {
                var backupLocalHtml = new CreateHtmlArchiveAndUpload(_logger, par,
                    ToolsManagement.Installer.Html.HtmlDownloader.GetLocalBackupPrefix(Environment.MachineName,
                        par.ProjectName));
                if (!await backupLocalHtml.Run(cancellationToken))
                {
                    StShared.WriteErrorLine("Local public_html is not backed up, so it is not changed", true, _logger);
                    return false;
                }
            }

            //4. ლოკალური public_html ხდება სერვერის ფაილების ზუსტი სარკე (stats და awstats-ის გარდა)
            HtmlFolderMirror.Mirror(extractedFolder, par.PublicHtmlFolder);
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("Html files of {ServerName}/{EnvironmentName} are copied to {PublicHtmlFolder}",
                    par.ServerName, par.EnvironmentName, par.PublicHtmlFolder);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            StShared.WriteException(ex, true, _logger);
            return false;
        }
        finally
        {
            if (Directory.Exists(extractedFolder))
            {
                Directory.Delete(extractedFolder, true);
            }

            File.Delete(archiveFileFullName);
        }

        //5. სერვერიდან მიღებული ძველი არქივების წაშლა ფაილსაცავში
        exchangeFileManager.RemoveRedundantFiles(archive.Prefix, archive.DateMask, archive.Suffix,
            par.SmartSchemaForExchange);
        return true;
    }

    private async ValueTask<HtmlArchiveFileParameters?> CreateServerArchive(HtmlUpdaterParameters par,
        CancellationToken cancellationToken)
    {
        IIProjectsManagerWithFileStorage? projectsManager =
            ProjectsManagersFactory.CreateProjectsManagerWithFileStorage(_appName, _logger, _httpClientFactory,
                par.FileStorageForExchange, par.InstallerBaseParameters, true);
        if (projectsManager is null)
        {
            StShared.WriteErrorLine($"projects manager is not created for server {par.ServerName}", true, _logger);
            return null;
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Archiving html of {ProjectName}/{EnvironmentName} in {HtmlDeployFolder}...",
                par.ProjectName, par.EnvironmentName, par.HtmlDeployFolder);
        }

        Result<HtmlArchiveFileParameters> result = await projectsManager.DownloadHtml(par.ProjectName,
            par.EnvironmentName, par.HtmlDeployFolder, par.ArchiveDateMask, par.ArchiveExtension,
            par.UploadTempExtension, cancellationToken);
        if (result.IsFailure)
        {
            _logger.LogError("Html of project {ProjectName}/{EnvironmentName} is not archived on the server",
                par.ProjectName, par.EnvironmentName);
            result.Error.PrintErrorsOnConsole();
            return null;
        }

        //სახელი სერვერიდან მოდის: მხოლოდ ფაილის სახელი უნდა იყოს, რომ სამუშაო ფოლდერის გარეთ არაფერი ჩაიწეროს
        HtmlArchiveFileParameters archive = result.Value;
        if (string.IsNullOrWhiteSpace(archive.Name) || Path.GetFileName(archive.Name) != archive.Name ||
            archive.Name.Contains("..", StringComparison.Ordinal))
        {
            StShared.WriteErrorLine($"The server returned a wrong archive name {archive.Name}", true, _logger);
            return null;
        }

        return archive;
    }
}
