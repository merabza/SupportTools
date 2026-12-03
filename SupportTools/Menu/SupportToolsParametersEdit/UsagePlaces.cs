using System.Collections.Generic;
using System.Linq;
using AppCliTools.CliParametersEdit;
using ParametersManagement.LibDatabaseParameters;
using SupportToolsData;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.Menu.SupportToolsParametersEdit;

//გამოყენების ადგილების მოძებნის საერთო წესები (FileStorageUsages, SmartSchemaUsages და სხვ.), იგივე, რაც
//DatabaseServerConnectionUsages-სა და ApiClientUsages-ში: ადგილის სახელი მენიუს გზაა, დამალულ ადგილს ბოლოში დამმალავი
//პარამეტრი აწერია, მისი ბმული კი იმ მენიუშია, სადაც ეს პარამეტრი ჩანს
internal static class UsagePlaces
{
    private static readonly string UsesDatabaseIsOff = $"({FieldName(nameof(ProjectModel.UsesDatabase))} is off)";

    private static readonly string HideRemoteOnlyProjectsIsOn =
        $"({FieldName(nameof(SupportToolsParameters.HideRemoteOnlyProjects))} is on)";

    //ველის რედაქტორის მენიუს ჩანაწერის სახელი, როცა რედაქტორს თავისი სახელი არ აქვს (FieldEditor.FieldName)
    public static string FieldName(string propertyName)
    {
        return propertyName.SplitWithSpacesCamelParts();
    }

    //ჯგუფები და მათი პროექტები მენიუს რიგით
    public static IEnumerable<KeyValuePair<string, ProjectModel>> ProjectsInMenuOrder(
        SupportToolsParameters parameters)
    {
        return parameters.Projects
            .OrderBy(x => SupportToolsParameters.FixProjectGroupName(x.Value.ProjectGroupName)).ThenBy(x => x.Key);
    }

    //ჯგუფის გარეშე პროექტი ჯგუფების სიაში __No Group__ ჯგუფშია (ProjectGroupsListFactoryStrategy)
    public static string ProjectLink(string projectName, ProjectModel project)
    {
        return $"{SupportToolsParameters.FixProjectGroupName(project.ProjectGroupName)}/{projectName}";
    }

    //HideRemoteOnlyProjects-ისას remote პროექტი ჯგუფების და პროექტების სიებში არ ჩანს (D3). მისი ადგილის ბმული
    //Support Tools Parameters Editor-ია, სადაც ეს პარამეტრი ჩანს. სხვა შემთხვევაში null
    public static ItemUsage? HiddenRemoteProjectUsage(SupportToolsParameters parameters, ProjectModel project,
        string name)
    {
        return parameters.HideRemoteOnlyProjects && !ProjectPresence.IsLocal(project)
            ? new ItemUsage($"{name} {HideRemoteOnlyProjectsIsOn}", SupportToolsParametersEditor.MenuName)
            : null;
    }

    //პროექტის ბაზის პარამეტრების ველები პროექტის მენიუშია, სერვერისა კი სერვერის მენიუში, რომლის სახელი
    //ServerName|EnvironmentName-ია (ServerInfosListFactoryStrategy, იმავე რიგით)
    public static IEnumerable<(string Path, DatabaseParameters? DatabaseParameters)> DatabaseParametersPlaces(
        string projectLink, ProjectModel project)
    {
        yield return ($"{projectLink}/{FieldName(nameof(ProjectModel.DevDatabaseParameters))}",
            project.DevDatabaseParameters);
        yield return ($"{projectLink}/{FieldName(nameof(ProjectModel.ProdCopyDatabaseParameters))}",
            project.ProdCopyDatabaseParameters);

        foreach (ServerInfoModel serverInfo in project.ServerInfos.Values.OrderBy(x => x.GetItemKey()))
        {
            string serverLink = $"{projectLink}/{serverInfo.GetItemKey()}";
            yield return ($"{serverLink}/{FieldName(nameof(ServerInfoModel.CurrentDatabaseParameters))}",
                serverInfo.CurrentDatabaseParameters);
            yield return ($"{serverLink}/{FieldName(nameof(ServerInfoModel.NewDatabaseParameters))}",
                serverInfo.NewDatabaseParameters);
        }
    }

    //ბაზის პარამეტრების ადგილი: name მენიუს გზაა (ბოლოში შეიძლება ველის სახელიც იყოს), path კი ბაზის პარამეტრების მენიუ
    public static ItemUsage CreateDatabaseParametersUsage(SupportToolsParameters parameters, ProjectModel project,
        string projectLink, string path, string name)
    {
        ItemUsage? hiddenRemoteProjectUsage = HiddenRemoteProjectUsage(parameters, project, name);
        if (hiddenRemoteProjectUsage is not null)
        {
            return hiddenRemoteProjectUsage;
        }

        //UsesDatabase-გამორთული პროექტის ბაზის პარამეტრები არც პროექტის და არც მისი სერვერების მენიუში არ ჩანს
        return project.ShowsDatabase()
            ? new ItemUsage(name, path)
            : new ItemUsage($"{name} {UsesDatabaseIsOff}", projectLink);
    }
}
