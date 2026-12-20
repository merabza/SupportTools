using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SystemTools.SharedKernel;
using WebAgentContracts.WebAgentProjectsApiContracts.V1.Responses;

namespace LibAppInstallWork.ToolActions;

//ინსტალაცია აუცილებელი დაინსტალირების გარეშე. თუ ბოლო ვერსია უკვე დაინსტალირებულია (პასუხის AlreadyInstalled),
//მომხმარებელს ეკითხება გადაინსტალირებას და თანხმობისას ბრძანება მეორედ იგზავნება აუცილებელი დაინსტალირებით.
//confirmReinstall null-ია, როცა კითხვა შეუძლებელია (კონსოლის გარეშე): მაშინ ინსტალაცია უბრალოდ გამოტოვებულად ითვლება.
//უარიც და გამოტოვებაც წარმატებაა: პროგრამა ისედაც ბოლო ვერსიაზეა
internal static class ReinstallOffer
{
    public static async ValueTask<Result<ProgramInstallResult>> Install(
        Func<bool, ValueTask<Result<ProgramInstallResult>>> install, Func<string, bool>? confirmReinstall,
        ILogger logger, string projectName, string environmentName)
    {
        Result<ProgramInstallResult> result = await install(false);
        if (result.IsFailure || !result.Value.AlreadyInstalled)
        {
            return result;
        }

        if (logger.IsEnabled(LogLevel.Information))
        {
            logger.LogInformation("Version {Version} of {ProjectName}/{EnvironmentName} is already installed",
                result.Value.Version, projectName, environmentName);
        }

        if (confirmReinstall is null ||
            !confirmReinstall(
                $"The latest version of {projectName}/{environmentName} is already installed. Reinstall it?"))
        {
            logger.LogInformation("Installation skipped");
            return result;
        }

        return await install(true);
    }
}
