using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SystemTools.SharedKernel;
using ToolsManagement.Installer.Errors;

namespace LibAppInstallWork.ToolActions;

//ინსტალაცია აუცილებელი დაინსტალირების გარეშე. თუ ბოლო ვერსია უკვე დაინსტალირებულია (LatestVersionAlreadyInstalled),
//მომხმარებელს ეკითხება გადაინსტალირებას და თანხმობისას ბრძანება მეორედ იგზავნება აუცილებელი დაინსტალირებით.
//confirmReinstall null-ია, როცა კითხვა შეუძლებელია (კონსოლის გარეშე): მაშინ ინსტალაცია უბრალოდ გამოტოვებულად ითვლება.
//უარიც და გამოტოვებაც წარმატებაა: პროგრამა ისედაც ბოლო ვერსიაზეა
internal static class ReinstallOffer
{
    public static async ValueTask<Result<string>> Install(Func<bool, ValueTask<Result<string>>> install,
        Func<string, bool>? confirmReinstall, ILogger logger, string projectName, string environmentName)
    {
        Result<string> result = await install(false);
        if (result.IsSuccess || !InstallerErrors.IsLatestVersionAlreadyInstalled(result.Error))
        {
            return result;
        }

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("The latest version of {ProjectName}/{EnvironmentName} is already installed",
                projectName, environmentName);
        }

        if (confirmReinstall is null ||
            !confirmReinstall(
                $"The latest version of {projectName}/{environmentName} is already installed. Reinstall it?"))
        {
            logger.LogInformation("Installation skipped");
            return string.Empty;
        }

        return await install(true);
    }
}
