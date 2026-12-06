using System.Collections.Generic;
using System.Linq;
using AppCliTools.CliParametersEdit;
using ParametersManagement.LibDatabaseParameters;
using SupportTools.Menu.CreateProject;
using SupportToolsData.Models;

namespace SupportTools.Menu.SupportToolsParametersEdit;

//ჭკვიანი სქემის გამოყენების ადგილები: Support Tools Parameters Editor-ის Smart Schema Name For Local და For Exchange,
//Databases Backup Files Exchange Parameters-ის ორი სქემა, ახალი პროექტების შემქმნელის Use Smart Schema და პროექტების
//ბაზის პარამეტრები. ერთ მენიუში სქემის ორი ველი შეიძლება იყოს, ამიტომ სახელი მენიუს გზაა ბოლოში ველის სახელით, ბმული
//კი ამ მენიუს გზაა (როგორც ApiClientUsages-ში). ინსტრუმენტები სქემას ზუსტი სახელით პოულობენ, ამიტომ აქაც ასე
public static class SmartSchemaUsages
{
    public static List<ItemUsage> Find(SupportToolsParameters parameters, string smartSchemaName)
    {
        List<ItemUsage> usages = [];

        //მთავარ მენიუში Support Tools Parameters Editor პირველია, Project Creator კი პროექტების ჯგუფებამდეა.
        //რედაქტორში Smart Schema Name For Local მის For Exchange-ზე წინაა
        const string editorLink = SupportToolsParametersEditor.MenuName;
        AddIfUses(usages, parameters.SmartSchemaNameForLocal, smartSchemaName, editorLink,
            nameof(SupportToolsParameters.SmartSchemaNameForLocal));
        AddIfUses(usages, parameters.SmartSchemaNameForExchange, smartSchemaName, editorLink,
            nameof(SupportToolsParameters.SmartSchemaNameForExchange));

        DatabasesBackupFilesExchangeParameters? exchangeParameters = parameters.DatabasesBackupFilesExchangeParameters;
        string exchangeLink =
            $"{editorLink}/{UsagePlaces.FieldName(nameof(SupportToolsParameters.DatabasesBackupFilesExchangeParameters))}";
        AddIfUses(usages, exchangeParameters?.ExchangeSmartSchemaName, smartSchemaName, exchangeLink,
            nameof(DatabasesBackupFilesExchangeParameters.ExchangeSmartSchemaName));
        AddIfUses(usages, exchangeParameters?.LocalSmartSchemaName, smartSchemaName, exchangeLink,
            nameof(DatabasesBackupFilesExchangeParameters.LocalSmartSchemaName));

        AddIfUses(usages, parameters.AppProjectCreatorAllParameters?.UseSmartSchema, smartSchemaName,
            ProjectCreatorSubMenuCliMenuCommand.MenuName, nameof(AppProjectCreatorAllParameters.UseSmartSchema));

        string fieldName = UsagePlaces.FieldName(nameof(DatabaseParameters.SmartSchemaName));
        foreach ((string projectName, ProjectModel project) in UsagePlaces.ProjectsInMenuOrder(parameters))
        {
            string projectLink = UsagePlaces.ProjectLink(projectName, project);
            usages.AddRange(UsagePlaces.DatabaseParametersPlaces(projectLink, project)
                .Where(x => x.DatabaseParameters?.SmartSchemaName == smartSchemaName).Select(x =>
                    UsagePlaces.CreateDatabaseParametersUsage(parameters, project, projectLink, x.Path,
                        $"{x.Path}/{fieldName}")));
        }

        return usages;
    }

    private static void AddIfUses(List<ItemUsage> usages, string? fieldValue, string smartSchemaName, string menuLink,
        string propertyName)
    {
        if (fieldValue == smartSchemaName)
        {
            usages.Add(new ItemUsage($"{menuLink}/{UsagePlaces.FieldName(propertyName)}", menuLink));
        }
    }
}
