using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using LibAppInstallWork.ToolCommands.HtmlUpdater;
using Microsoft.Extensions.Logging;
using SystemTools.BackgroundTasks;
using SystemTools.SystemToolsShared;
using ToolsManagement.FileManagersMain;
using ToolsManagement.Installer.Html;

namespace LibAppInstallWork.ToolActions;

//Update Html-ის პირველი ნაწილი: public_html ფოლდერის შიგთავსი zip-დება
//{ServerName}-{EnvironmentName}-{ProjectName}-html-{date}{ext} სახელით და გაცვლის ფაილსაცავში იტვირთება.
//ზედმეტი ძველი არქივები ფაილსაცავშიც და ლოკალურადაც SmartSchema-ებით იშლება
public sealed class CreateHtmlArchiveAndUpload : ToolAction
{
    private readonly ILogger _logger;
    private readonly HtmlUpdaterParameters _parameters;

    // ReSharper disable once ConvertToPrimaryConstructor
    public CreateHtmlArchiveAndUpload(ILogger logger, HtmlUpdaterParameters parameters) : base(logger,
        "Create Html archive and upload", null, null, true)
    {
        _logger = logger;
        _parameters = parameters;
    }

    protected override async ValueTask<bool> RunAction(CancellationToken cancellationToken = default)
    {
        string? workFolder = FileStat.CreateFolderIfNotExists(_parameters.WorkFolder, true);
        if (workFolder is null)
        {
            _logger.LogError("Work folder {WorkFolder} can not be created", _parameters.WorkFolder);
            return false;
        }

        string prefix = HtmlUpdater.GetArchivePrefix(_parameters.ServerName, _parameters.EnvironmentName,
            _parameters.ProjectName);
        string zipFileName =
            $"{prefix}{DateTime.Now.ToString(_parameters.ArchiveDateMask, CultureInfo.InvariantCulture)}{_parameters.ArchiveExtension}";
        string zipFileFullName = Path.Combine(workFolder, zipFileName);

        if (_logger.IsEnabled(LogLevel.Information))
        {
            _logger.LogInformation("Archiving {PublicHtmlFolder} to {ZipFileFullName}...",
                _parameters.PublicHtmlFolder, zipFileFullName);
        }

        File.Delete(zipFileFullName);
        await ZipFile.CreateFromDirectoryAsync(_parameters.PublicHtmlFolder, zipFileFullName,
            CompressionLevel.Optimal, false, cancellationToken);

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
