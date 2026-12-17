using System;
using System.Threading;
using System.Threading.Tasks;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;
using ToolsManagement.ApiClientsManagement;
using ToolsManagement.Installer.Domain;

namespace LibAppInstallWork.Models;

public sealed class InstallerBaseParameters
{
    private InstallerBaseParameters(ApiClientSettingsDomain? webAgentForInstall,
        LocalInstallerSettingsDomain? localInstallerSettings)
    {
        WebAgentForInstall = webAgentForInstall;
        LocalInstallerSettings = localInstallerSettings;
    }

    public ApiClientSettingsDomain? WebAgentForInstall { get; }
    public LocalInstallerSettingsDomain? LocalInstallerSettings { get; }

    public static async ValueTask<InstallerBaseParameters?> Create(SupportToolsParameters supportToolsParameters,
        string projectName, ServerInfoModel serverInfo, CancellationToken cancellationToken = default)
    {
        ProjectModel project = supportToolsParameters.GetProjectRequired(projectName);

        if (string.IsNullOrWhiteSpace(serverInfo.ServerName))
        {
            StShared.WriteErrorLine("Server name is not specified", true);
            return null;
        }

        ServerDataModel server = supportToolsParameters.GetServerDataRequired(serverInfo.ServerName);
        ApiClientSettingsDomain? webAgentForInstall = null;
        LocalInstallerSettingsDomain? localInstallerSettingsDomain = null;
        if (!server.IsLocal)
        {
            string? webAgentNameForInstall =
                project.UseAlternativeWebAgent ? server.WebAgentInstallerName : server.WebAgentName;
            if (string.IsNullOrWhiteSpace(webAgentNameForInstall))
            {
                StShared.WriteErrorLine(
                    $"webAgentNameForCheck does not specified for Project {projectName} and server {serverInfo.GetItemKey()}",
                    true);
                return null;
            }

            webAgentForInstall = supportToolsParameters.GetApiClientSettingsRequired(webAgentNameForInstall);
        }
        else
        {
            //ლოკალური ინსტალერი გაცვლის ფაილსაცავში ფაილებს ამ კომპიუტერის სახელით ეძებს (Environment.MachineName,
            //რეგისტრის გათვალისწინებით), SupportTools-ი კი მათ სერვერის სახელით ტვირთავს. თუ სახელები არ ემთხვევა,
            //ინსტალერი ახალ ფაილს ვერ იპოვის და ძველ ვერსიას დააყენებს, ამიტომ პაკეტის აგებამდე ვჩერდებით
            if (!LocalServerNameMatchesMachineName(serverInfo.ServerName, Environment.MachineName))
            {
                StShared.WriteErrorLine(
                    $"Server {serverInfo.ServerName} is local, but this computer's name is {Environment.MachineName}: the local installer looks for files named {Environment.MachineName}-..., while they are uploaded as {serverInfo.ServerName}-.... Rename the server to {Environment.MachineName} (the names must match exactly, with case)",
                    true);
                return null;
            }

            localInstallerSettingsDomain = await LocalInstallerSettingsDomain.Create(null, true,
                supportToolsParameters.LocalInstallerSettings, null, null, cancellationToken);

            if (localInstallerSettingsDomain is not null)
            {
                return new InstallerBaseParameters(webAgentForInstall, localInstallerSettingsDomain);
            }

            StShared.WriteErrorLine("LocalInstallerSettingsDomain does not Created", true);
            return null;
        }

        return new InstallerBaseParameters(webAgentForInstall, localInstallerSettingsDomain);
    }

    internal static bool LocalServerNameMatchesMachineName(string serverName, string machineName)
    {
        return string.Equals(serverName, machineName, StringComparison.Ordinal);
    }
}
