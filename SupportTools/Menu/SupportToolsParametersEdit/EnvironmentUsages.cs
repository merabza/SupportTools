using System.Collections.Generic;
using System.Linq;
using SupportTools.Menu.CreateProject;
using SupportTools.Models;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.Menu.SupportToolsParametersEdit;

//გარემოს გამოყენების ადგილები: ახალი პროექტების შემქმნელის Production Environment Name და პროექტების სერვერები.
//სახელი იმ მენიუს გზაა, რომელშიც გარემო ჩანს, და ის ბმულიცაა. დამალული ადგილიც ითვლება, როგორც ServerUsages-ში:
//მის სახელს ბოლოში დამმალავი პარამეტრი აწერია, ბმული კი იმ მენიუშია, სადაც ეს პარამეტრი ჩანს
public static class EnvironmentUsages
{
    private static readonly string HideRemoteOnlyProjectsIsOn =
        $"({nameof(SupportToolsParameters.HideRemoteOnlyProjects).SplitWithSpacesCamelParts()} is on)";

    public static List<EnvironmentUsage> Find(SupportToolsParameters parameters, string environmentName)
    {
        List<EnvironmentUsage> usages = [];

        //Project Creator პროექტების ჯგუფებამდეა. გარემოს სახელი ზუსტად ედრება, როგორც ServerUsages-ში სერვერისა
        if (parameters.AppProjectCreatorAllParameters?.ProductionEnvironmentName == environmentName)
        {
            usages.Add(new EnvironmentUsage(ProjectCreatorSubMenuCliMenuCommand.MenuName,
                ProjectCreatorSubMenuCliMenuCommand.MenuName));
        }

        //ჯგუფები და მათი პროექტები მენიუს რიგით
        usages.AddRange(parameters.Projects
            .OrderBy(x => SupportToolsParameters.FixProjectGroupName(x.Value.ProjectGroupName)).ThenBy(x => x.Key)
            .SelectMany(x => FindInProject(parameters, x.Key, x.Value, environmentName)));

        return usages;
    }

    //პროექტის სერვერები პროექტის მენიუშია, თითოეული ServerName|EnvironmentName სახელით (ServerInfosListFactoryStrategy,
    //იმავე რიგით). გარემოს სახელი მის მენიუში Environment Name ველია
    private static IEnumerable<EnvironmentUsage> FindInProject(SupportToolsParameters parameters, string projectName,
        ProjectModel project, string environmentName)
    {
        string projectLink = $"{SupportToolsParameters.FixProjectGroupName(project.ProjectGroupName)}/{projectName}";
        return project.ServerInfos.Values.Where(x => x.EnvironmentName == environmentName)
            .OrderBy(x => x.GetItemKey())
            .Select(x => CreateUsage(parameters, project, $"{projectLink}/{x.GetItemKey()}"));
    }

    private static EnvironmentUsage CreateUsage(SupportToolsParameters parameters, ProjectModel project, string path)
    {
        //HideRemoteOnlyProjects-ისას remote პროექტი ჯგუფების და პროექტების სიებში არ ჩანს (D3)
        if (parameters.HideRemoteOnlyProjects && !ProjectPresence.IsLocal(project))
        {
            return new EnvironmentUsage($"{path} {HideRemoteOnlyProjectsIsOn}",
                SupportToolsParametersEditor.MenuName);
        }

        return new EnvironmentUsage(path, path);
    }
}
