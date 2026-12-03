using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AppCliTools.CliParametersEdit;
using Microsoft.Extensions.DependencyInjection;
using ParametersManagement.LibDatabaseParameters;
using SupportTools.Menu.SupportToolsParametersEdit;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Menu.SupportToolsParametersEdit;

public sealed class SmartSchemaUsagesTests
{
    private const string SchemaName = "Reduce";

    private readonly SupportToolsParameters _parameters = new();

    //a menu may hold two schema fields, so the name ends with the field and the link is the menu
    [Fact]
    public void Find_ListsEveryPlaceOfTheSchemaInMenuOrderWithItsField()
    {
        // Arrange
        UseEverywhere();

        // Act
        List<ItemUsage> result = SmartSchemaUsages.Find(_parameters, SchemaName);

        // Assert
        const string editor = "Support Tools Parameters Editor";
        const string exchange = $"{editor}/Databases Backup Files Exchange Parameters";
        Assert.Equal([
            new ItemUsage($"{editor}/Smart Schema Name For Local", editor),
            new ItemUsage($"{editor}/Smart Schema Name For Exchange", editor),
            new ItemUsage($"{exchange}/Exchange Smart Schema Name", exchange),
            new ItemUsage($"{exchange}/Local Smart Schema Name", exchange),
            new ItemUsage("Project Creator/Use Smart Schema", "Project Creator"),
            new ItemUsage("G1/App/Prod Copy Database Parameters/Smart Schema Name",
                "G1/App/Prod Copy Database Parameters"),
            new ItemUsage("G1/App/Srv|Prod/Current Database Parameters/Smart Schema Name",
                "G1/App/Srv|Prod/Current Database Parameters")
        ], result);
    }

    [Fact]
    public void Find_WhenNothingUsesTheSchema_ReturnsNothing()
    {
        // Arrange
        _parameters.SmartSchemaNameForLocal = "Other";
        _parameters.Projects["App"] = new ProjectModel
        {
            DevDatabaseParameters = new DatabaseParameters { SmartSchemaName = "reduce" }
        };

        // Act & Assert
        Assert.Empty(SmartSchemaUsages.Find(_parameters, SchemaName));
    }

    [Fact]
    public void Find_WhenUsesDatabaseIsOff_MarksTheDatabasePlacesAndLinksToTheProject()
    {
        // Arrange
        _parameters.Projects["App"] = new ProjectModel
        {
            ProjectGroupName = "G1",
            UsesDatabase = false,
            DevDatabaseParameters = new DatabaseParameters { SmartSchemaName = SchemaName }
        };

        // Act
        ItemUsage result = Assert.Single(SmartSchemaUsages.Find(_parameters, SchemaName));

        // Assert
        Assert.Equal(
            new ItemUsage("G1/App/Dev Database Parameters/Smart Schema Name (Uses Database is off)", "G1/App"),
            result);
    }

    //every link ends in a menu that shows the schema in the field its name ends with
    [Fact]
    public async Task Find_EveryMenuLinkLeadsToTheMenuThatShowsTheSchema()
    {
        // Arrange
        UseEverywhere();
        // ReSharper disable once using
        await using ServiceProvider serviceProvider = UsageMenuLinks.CreateServiceProvider(_parameters);

        // Act
        List<ItemUsage> usages = SmartSchemaUsages.Find(_parameters, SchemaName);

        // Assert
        Assert.Equal(7, usages.Count);
        foreach (ItemUsage usage in usages)
        {
            string fieldName = usage.Name.Split('/')[^1];
            Assert.StartsWith(SchemaName,
                await UsageMenuLinks.GetMenuItemStatus(serviceProvider, usage.MenuLink, fieldName));
        }
    }

    private void UseEverywhere()
    {
        _parameters.SmartSchemaNameForLocal = SchemaName;
        _parameters.SmartSchemaNameForExchange = SchemaName;
        _parameters.DatabasesBackupFilesExchangeParameters = new DatabasesBackupFilesExchangeParameters
        {
            ExchangeSmartSchemaName = SchemaName, LocalSmartSchemaName = SchemaName
        };
        _parameters.AppProjectCreatorAllParameters = new AppProjectCreatorAllParameters { UseSmartSchema = SchemaName };
        _parameters.Projects["App"] = new ProjectModel
        {
            ProjectGroupName = "G1",
            ProdCopyDatabaseParameters = new DatabaseParameters { SmartSchemaName = SchemaName },
            ServerInfos =
            {
                ["k"] = new ServerInfoModel
                {
                    ServerName = "Srv",
                    EnvironmentName = "Prod",
                    CurrentDatabaseParameters = new DatabaseParameters { SmartSchemaName = SchemaName }
                }
            }
        };
    }
}
