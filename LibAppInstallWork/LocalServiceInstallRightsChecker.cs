using System;
using LibAppInstallWork.Models;
using SystemTools.SystemToolsShared;
using ToolsManagement.Installer.ServiceInstaller;

namespace LibAppInstallWork;

public static class LocalServiceInstallRightsChecker
{
    //მიმდინარე კომპიუტერზე სერვისის დაინსტალირება Windows-ზე ადმინისტრატორის, Linux-ზე root-ის უფლებებს მოითხოვს. ეს
    //მოწმდება პროცესის დაწყებამდე, რომ უფლებების უქონლობა პაკეტის აგებისა და ატვირთვის შემდეგ არ გამოჩნდეს.
    //ვებ-აგენტით ინსტალაციისას უფლებები ვებ-აგენტს სჭირდება და არა მიმდინარე პროცესს
    public static bool HasRequiredRights(InstallerBaseParameters installerBaseParameters, string projectName)
    {
        if (installerBaseParameters.LocalInstallerSettings is null || AdministratorRights.IsRunningAsAdministrator())
        {
            return true;
        }

        string howToRun = OperatingSystem.IsWindows() ? "Run the program as administrator" : "Run the program as root";
        StShared.WriteErrorLine(
            $"Service {projectName} is installed on this computer, which requires administrator rights. {howToRun}",
            true);
        return false;
    }
}
