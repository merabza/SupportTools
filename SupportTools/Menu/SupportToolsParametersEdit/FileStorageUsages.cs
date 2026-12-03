using System.Collections.Generic;
using System.Linq;
using AppCliTools.CliParametersEdit;
using SupportTools.Menu.CreateProject;
using SupportToolsData.Models;

namespace SupportTools.Menu.SupportToolsParametersEdit;

//ფაილსაცავის გამოყენების ადგილები: Support Tools Parameters Editor-ის File Storage Name For Exchange, Local Installer
//Settings-ისა და Databases Backup Files Exchange Parameters-ის ფაილსაცავები, ახალი პროექტების შემქმნელის Database
//Exchange File Storage Name და პროექტების ბაზის პარამეტრები. თითოეულ მენიუში ფაილსაცავის ერთი ველია, ამიტომ სახელი
//მენიუს გზაა და ის ბმულიცაა (როგორც DatabaseServerConnectionUsages-ში). ინსტრუმენტები ფაილსაცავს ზუსტი სახელით
//პოულობენ, ამიტომ აქაც ასე
public static class FileStorageUsages
{
    public static List<ItemUsage> Find(SupportToolsParameters parameters, string fileStorageName)
    {
        List<ItemUsage> usages = [];

        //მთავარ მენიუში Support Tools Parameters Editor პირველია, Project Creator კი პროექტების ჯგუფებამდეა
        const string editorLink = SupportToolsParametersEditor.MenuName;
        AddIfUses(usages, parameters.FileStorageNameForExchange, fileStorageName, editorLink);
        AddIfUses(usages, parameters.LocalInstallerSettings?.ProgramExchangeFileStorageName, fileStorageName,
            $"{editorLink}/{UsagePlaces.FieldName(nameof(SupportToolsParameters.LocalInstallerSettings))}");
        AddIfUses(usages, parameters.DatabasesBackupFilesExchangeParameters?.ExchangeFileStorageName,
            fileStorageName,
            $"{editorLink}/{UsagePlaces.FieldName(nameof(SupportToolsParameters.DatabasesBackupFilesExchangeParameters))}");
        AddIfUses(usages, parameters.AppProjectCreatorAllParameters?.DatabaseExchangeFileStorageName,
            fileStorageName, ProjectCreatorSubMenuCliMenuCommand.MenuName);

        foreach ((string projectName, ProjectModel project) in UsagePlaces.ProjectsInMenuOrder(parameters))
        {
            string projectLink = UsagePlaces.ProjectLink(projectName, project);
            usages.AddRange(UsagePlaces.DatabaseParametersPlaces(projectLink, project)
                .Where(x => x.DatabaseParameters?.FileStorageName == fileStorageName).Select(x =>
                    UsagePlaces.CreateDatabaseParametersUsage(parameters, project, projectLink, x.Path, x.Path)));
        }

        return usages;
    }

    private static void AddIfUses(List<ItemUsage> usages, string? fieldValue, string fileStorageName,
        string menuLink)
    {
        if (fieldValue == fileStorageName)
        {
            usages.Add(new ItemUsage(menuLink, menuLink));
        }
    }
}
