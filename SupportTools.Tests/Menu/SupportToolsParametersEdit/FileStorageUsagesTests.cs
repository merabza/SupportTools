using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AppCliTools.CliParametersEdit;
using Microsoft.Extensions.DependencyInjection;
using ParametersManagement.LibDatabaseParameters;
using SupportTools.Menu.SupportToolsParametersEdit;
using SupportToolsData.Models;
using ToolsManagement.Installer.Models;
using Xunit;

namespace SupportTools.Tests.Menu.SupportToolsParametersEdit;

public sealed class FileStorageUsagesTests
{
    private const string StorageName = "Exchange";

    private readonly SupportToolsParameters _parameters = new();

    //the order of the menus: the parameters editor (its field, Local Installer Settings, Databases Backup Files Exchange
    //Parameters), Project Creator, then the groups and their projects in name order with their database parameters
    [Fact]
    public void Find_ListsEveryPlaceOfTheFileStorageInMenuOrder()
    {
        // Arrange
        UseEverywhere();

        // Act
        List<ItemUsage> result = FileStorageUsages.Find(_parameters, StorageName);

        // Assert
        List<string> expectedPlaces =
        [
            "Support Tools Parameters Editor", "Support Tools Parameters Editor/Local Installer Settings",
            "Support Tools Parameters Editor/Databases Backup Files Exchange Parameters", "Project Creator",
            "G1/App/Dev Database Parameters", "G1/App/Srv|Prod/New Database Parameters"
        ];
        Assert.Equal(expectedPlaces, result.Select(x => x.Name));
        Assert.Equal(expectedPlaces, result.Select(x => x.MenuLink));
    }

    [Fact]
    public void Find_WhenTheNamesDifferOnlyByCase_CountsNothing()
    {
        // Arrange
        _parameters.FileStorageNameForExchange = "EXCHANGE";
        _parameters.Projects["App"] = new ProjectModel
        {
            DevDatabaseParameters = new DatabaseParameters { FileStorageName = "exchange" }
        };

        // Act & Assert
        Assert.Empty(FileStorageUsages.Find(_parameters, StorageName));
    }

    //UsesDatabase off hides the database parameters of the project and of its servers
    [Fact]
    public void Find_WhenUsesDatabaseIsOff_MarksTheDatabasePlacesAndLinksToTheProject()
    {
        // Arrange
        _parameters.Projects["App"] = new ProjectModel
        {
            ProjectGroupName = "G1",
            UsesDatabase = false,
            DevDatabaseParameters = new DatabaseParameters { FileStorageName = StorageName }
        };

        // Act
        ItemUsage result = Assert.Single(FileStorageUsages.Find(_parameters, StorageName));

        // Assert
        Assert.Equal(new ItemUsage("G1/App/Dev Database Parameters (Uses Database is off)", "G1/App"), result);
    }

    [Fact]
    public void Find_WhenHideRemoteOnlyProjectsHidesTheProject_MarksItsPlacesAndLinksToTheParametersEditor()
    {
        // Arrange
        _parameters.HideRemoteOnlyProjects = true;
        _parameters.Projects["Remote"] = new ProjectModel
        {
            ProjectGroupName = "G1",
            ProjectFolderName = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()),
            DevDatabaseParameters = new DatabaseParameters { FileStorageName = StorageName }
        };

        // Act
        ItemUsage result = Assert.Single(FileStorageUsages.Find(_parameters, StorageName));

        // Assert
        Assert.Equal(
            new ItemUsage("G1/Remote/Dev Database Parameters (Hide Remote Only Projects is on)",
                SupportToolsParametersEditor.MenuName), result);
    }

    //every link ends in a menu that shows the file storage
    [Fact]
    public async Task Find_EveryMenuLinkLeadsToTheMenuThatShowsTheFileStorage()
    {
        // Arrange
        UseEverywhere();
        // ReSharper disable once using
        await using ServiceProvider serviceProvider = UsageMenuLinks.CreateServiceProvider(_parameters);
        string[] fieldNames =
        [
            "File Storage Name For Exchange", "Program Exchange File Storage Name", "Exchange File Storage Name",
            "Database Exchange File Storage Name", "File Storage Name", "File Storage Name"
        ];

        // Act
        List<ItemUsage> usages = FileStorageUsages.Find(_parameters, StorageName);

        // Assert
        Assert.Equal(fieldNames.Length, usages.Count);
        foreach ((ItemUsage usage, string fieldName) in usages.Zip(fieldNames))
        {
            Assert.StartsWith(StorageName,
                await UsageMenuLinks.GetMenuItemStatus(serviceProvider, usage.MenuLink, fieldName));
        }
    }

    private void UseEverywhere()
    {
        _parameters.FileStorageNameForExchange = StorageName;
        _parameters.LocalInstallerSettings = new InstallerSettings { ProgramExchangeFileStorageName = StorageName };
        _parameters.DatabasesBackupFilesExchangeParameters =
            new DatabasesBackupFilesExchangeParameters { ExchangeFileStorageName = StorageName };
        _parameters.AppProjectCreatorAllParameters =
            new AppProjectCreatorAllParameters { DatabaseExchangeFileStorageName = StorageName };
        _parameters.Projects["App"] = new ProjectModel
        {
            ProjectGroupName = "G1",
            DevDatabaseParameters = new DatabaseParameters { FileStorageName = StorageName },
            ProdCopyDatabaseParameters = new DatabaseParameters { FileStorageName = "Other" },
            ServerInfos =
            {
                ["k"] = new ServerInfoModel
                {
                    ServerName = "Srv",
                    EnvironmentName = "Prod",
                    NewDatabaseParameters = new DatabaseParameters { FileStorageName = StorageName }
                }
            }
        };
    }
}
