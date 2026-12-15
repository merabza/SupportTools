using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using LibAppInstallWork.ToolCommands.HtmlUpdater;
using Microsoft.Extensions.Logging;
using SystemTools.BackgroundTasks;
using SystemTools.SystemToolsShared;
using ToolsManagement.FileManagersMain;
using ToolsManagement.Installer.Html;

namespace LibAppInstallWork.ToolActions;

//Update Html-ის პირველი ნაწილი: public_html ფოლდერის შიგთავსი, სერვერის მიერ შექმნილი stats და awstats ფოლდერების
//ძველი ლოკალური ასლების გარეშე, zip-დება {ServerName}-{EnvironmentName}-{ProjectName}-html-{date}{ext} სახელით და
//გაცვლის ფაილსაცავში იტვირთება.
//ზედმეტი ძველი არქივები ფაილსაცავშიც და ლოკალურადაც SmartSchema-ებით იშლება.
//Download Html იმავე გზით ინახავს ლოკალური public_html-ის სარეზერვო ასლს, თავისი prefix-ით
public sealed class CreateHtmlArchiveAndUpload : ToolAction
{
    private readonly string _archivePrefix;
    private readonly ILogger _logger;
    private readonly HtmlUpdaterParameters _parameters;

    // ReSharper disable once ConvertToPrimaryConstructor
    public CreateHtmlArchiveAndUpload(ILogger logger, HtmlUpdaterParameters parameters, string archivePrefix) : base(
        logger, "Create Html archive and upload", null, null, true)
    {
        _logger = logger;
        _parameters = parameters;
        _archivePrefix = archivePrefix;
    }

    protected override async ValueTask<bool> RunAction(CancellationToken cancellationToken = default)
    {
        string? workFolder = FileStat.CreateFolderIfNotExists(_parameters.WorkFolder, true);
        if (workFolder is null)
        {
            _logger.LogError("Work folder {WorkFolder} can not be created", _parameters.WorkFolder);
            return false;
        }

        string prefix = _archivePrefix;
        string zipFileName =
            $"{prefix}{DateTime.Now.ToString(_parameters.ArchiveDateMask, CultureInfo.InvariantCulture)}{_parameters.ArchiveExtension}";
        string zipFileFullName = Path.Combine(workFolder, zipFileName);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Archiving {PublicHtmlFolder} to {ZipFileFullName}...", _parameters.PublicHtmlFolder,
                zipFileFullName);
        }

        File.Delete(zipFileFullName);
        await HtmlFolderArchive.Create(_parameters.PublicHtmlFolder, zipFileFullName, cancellationToken);

        FileManager? exchangeFileManager =
            FileManagersFactory.CreateFileManager(true, _logger, workFolder, _parameters.FileStorageForExchange);
        if (exchangeFileManager is null)
        {
            _logger.LogError("cannot create file manager");
            File.Delete(zipFileFullName);
            return false;
        }

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Uploading {ZipFileName}...", zipFileName);
        }

        bool uploaded = exchangeFileManager.UploadFile(zipFileName, _parameters.UploadTempExtension);
        File.Delete(zipFileFullName);
        if (!uploaded)
        {
            _logger.LogError("cannot upload file {ZipFileName}", zipFileName);
            return false;
        }

        exchangeFileManager.RemoveRedundantFiles(prefix, _parameters.ArchiveDateMask, _parameters.ArchiveExtension,
            _parameters.SmartSchemaForExchange);
        FileManagersFactory.CreateFileManager(true, _logger, workFolder)?.RemoveRedundantFiles(prefix,
            _parameters.ArchiveDateMask, _parameters.ArchiveExtension, _parameters.SmartSchemaForLocal);
        return true;
    }
}
