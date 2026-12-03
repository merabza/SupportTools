using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using Microsoft.Extensions.DependencyInjection;
using SupportTools.DependencyInjection;
using SupportTools.Menu.SupportToolsParametersEdit;
using SupportTools.Models;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Menu.SupportToolsParametersEdit;

public sealed class EnvironmentUsagesTests
{
    private const string EnvironmentName = "Prod";

    private readonly SupportToolsParameters _parameters = new()
    {
        Environments = { [EnvironmentName] = "Production", ["Other"] = "Other" }
    };

    //the order of the menus: Project Creator comes before the groups, the groups and their projects are in name order,
    //the servers of a project are in name order
    [Fact]
    public void Find_ListsEveryPlaceOfTheEnvironmentInMenuOrder()
    {
        // Arrange
        _parameters.AppProjectCreatorAllParameters = new AppProjectCreatorAllParameters
        {
            ProductionEnvironmentName = EnvironmentName
        };
        _parameters.Projects["Beta"] = new ProjectModel
        {
            ProjectGroupName = "G2", ServerInfos = { ["k"] = UsesEnvironment("Srv") }
        };
        _parameters.Projects["Alpha"] = new ProjectModel
        {
            ProjectGroupName = "G1",
            ServerInfos =
            {
                ["k3"] = UsesEnvironment("Srv3"),
                ["k2"] = new ServerInfoModel { ServerName = "Srv2", EnvironmentName = "Other" },
                ["k1"] = UsesEnvironment("Srv1")
            }
        };

        // Act
        List<EnvironmentUsage> result = EnvironmentUsages.Find(_parameters, EnvironmentName);

        // Assert
        List<string> expectedPlaces =
            ["Project Creator", "G1/Alpha/Srv1|Prod", "G1/Alpha/Srv3|Prod", "G2/Beta/Srv|Prod"];
        Assert.Equal(expectedPlaces, result.Select(x => x.Name));
        Assert.Equal(expectedPlaces, result.Select(x => x.MenuLink));
    }

    //the project creator and the project servers keep the name as it was chosen from the environments list
    [Fact]
    public void Find_WhenTheNamesDifferOnlyByCase_CountsNothing()
    {
        // Arrange
        _parameters.AppProjectCreatorAllParameters = new AppProjectCreatorAllParameters
        {
            ProductionEnvironmentName = "PROD"
        };
        _parameters.Projects["App"] = new ProjectModel
        {
            ProjectGroupName = "G1",
            ServerInfos = { ["k"] = new ServerInfoModel { ServerName = "Srv", EnvironmentName = "prod" } }
        };

        // Act & Assert
        Assert.Empty(EnvironmentUsages.Find(_parameters, EnvironmentName));
    }

    [Fact]
    public void Find_WhenNothingUsesTheEnvironment_ReturnsNothing()
    {
        // Arrange
        _parameters.AppProjectCreatorAllParameters = new AppProjectCreatorAllParameters
        {
            ProductionEnvironmentName = "Other"
        };
        _parameters.Projects["App"] = new ProjectModel
        {
            ServerInfos = { ["k"] = new ServerInfoModel { ServerName = "Srv", EnvironmentName = "Other" } }
        };

        // Act & Assert
        Assert.Empty(EnvironmentUsages.Find(_parameters, EnvironmentName));
    }

    //HideRemoteOnlyProjects leaves a remote project out of the menus
    [Fact]
    public void Find_WhenHideRemoteOnlyProjectsHidesTheProject_MarksItsPlacesAndLinksToTheParametersEditor()
    {
        // Arrange
        _parameters.HideRemoteOnlyProjects = true;
        _parameters.Projects["Local"] = new ProjectModel
        {
            ProjectGroupName = "G1",
            ProjectFolderName = AppContext.BaseDirectory,
            ServerInfos = { ["k"] = UsesEnvironment("Srv") }
        };
        _parameters.Projects["Remote"] = new ProjectModel
        {
            ProjectGroupName = "G1",
            ProjectFolderName = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()),
            ServerInfos = { ["k"] = UsesEnvironment("Srv") }
        };

        // Act
        List<EnvironmentUsage> result = EnvironmentUsages.Find(_parameters, EnvironmentName);

        // Assert
        Assert.Equal([
            new EnvironmentUsage("G1/Local/Srv|Prod", "G1/Local/Srv|Prod"),
            new EnvironmentUsage("G1/Remote/Srv|Prod (Hide Remote Only Projects is on)",
                SupportToolsParametersEditor.MenuName)
        ], result);
    }

    //a project without a group is in the group menu that the projects list names for it
    [Fact]
    public void Find_WhenTheProjectHasNoGroup_LinksThroughTheNoGroupMenu()
    {
        // Arrange
        _parameters.Projects["App"] = new ProjectModel { ServerInfos = { ["k"] = UsesEnvironment("Srv") } };

        // Act
        EnvironmentUsage result = Assert.Single(EnvironmentUsages.Find(_parameters, EnvironmentName));

        // Assert
        Assert.Equal($"{SupportToolsParameters.FixProjectGroupName(null)}/App/Srv|Prod", result.MenuLink);
    }

    //the way CliAppLoop.GoToMenu follows a link through the real menus; every link ends in a menu that shows the
    //environment. The group BaGetter has the name of a main menu command, as in the real parameters
    [Fact]
    public async Task Find_EveryMenuLinkLeadsToTheMenuThatShowsTheEnvironment()
    {
        // Arrange
        _parameters.AppProjectCreatorAllParameters = new AppProjectCreatorAllParameters
        {
            ProductionEnvironmentName = EnvironmentName
        };
        _parameters.Projects["App"] = new ProjectModel
        {
            ProjectGroupName = "BaGetter", ServerInfos = { ["k"] = UsesEnvironment("Srv") }
        };
        // ReSharper disable once using
        await using ServiceProvider serviceProvider = CreateServiceProvider();

        // Act
        List<EnvironmentUsage> usages = EnvironmentUsages.Find(_parameters, EnvironmentName);

        // Assert
        Assert.Equal(2, usages.Count);
        Assert.StartsWith(EnvironmentName,
            await GetMenuItemStatus(serviceProvider, usages[0].MenuLink, "Production Environment Name"));
        Assert.StartsWith(EnvironmentName,
            await GetMenuItemStatus(serviceProvider, usages[1].MenuLink, "Environment Name"));
    }

    [Fact]
    public async Task Find_HiddenRemoteProjectLinkLeadsToTheHideRemoteOnlyProjectsParameter()
    {
        // Arrange
        _parameters.HideRemoteOnlyProjects = true;
        _parameters.Projects["Remote"] = new ProjectModel
        {
            ProjectGroupName = "G1",
            ProjectFolderName = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()),
            ServerInfos = { ["k"] = UsesEnvironment("Srv") }
        };
        // ReSharper disable once using
        await using ServiceProvider serviceProvider = CreateServiceProvider();

        // Act
        EnvironmentUsage usage = Assert.Single(EnvironmentUsages.Find(_parameters, EnvironmentName));

        // Assert
        Assert.Equal(bool.TrueString,
            await GetMenuItemStatus(serviceProvider, usage.MenuLink, "Hide Remote Only Projects"));
    }

    private ServiceProvider CreateServiceProvider()
    {
        var services = new ServiceCollection();
        services.AddServices("SupportToolsTests", _parameters, @"D:\Fake\SupportTools.json");
        return services.BuildServiceProvider();
    }

    private static async Task<string?> GetMenuItemStatus(IServiceProvider serviceProvider, string menuLink,
        string menuItemName)
    {
        CliMenuSet? menu = await new SupportToolsMenuBuilder(serviceProvider).BuildMainMenu();
        foreach (string linkItemName in menuLink.Split('/'))
        {
            CliMenuItem? linkItem = menu?.GetLastMenuItemWithName(linkItemName);
            Assert.True(linkItem is not null, $"{linkItemName} of the menu link {menuLink} not found");
            menu = linkItem.CliMenuCommand.GetSubMenu();
        }

        CliMenuItem? menuItem = menu?.GetMenuItemWithName(menuItemName);
        Assert.True(menuItem is not null, $"{menuItemName} not found in the menu of {menuLink}");
        menuItem.CliMenuCommand.CountStatus();
        return menuItem.CliMenuCommand.StatusString;
    }

    private static ServerInfoModel UsesEnvironment(string serverName)
    {
        return new ServerInfoModel { ServerName = serverName, EnvironmentName = EnvironmentName };
    }
}
