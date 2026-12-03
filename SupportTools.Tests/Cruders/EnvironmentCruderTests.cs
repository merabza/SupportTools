using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters;
using AppCliTools.CliParameters.CliMenuCommands;
using AppCliTools.CliTools.CliMenuCommands;
using Moq;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportTools.Cruders;
using SupportTools.Models;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Cruders;

public sealed class EnvironmentCruderTests
{
    private readonly SupportToolsParameters _parameters = new();
    private readonly Mock<IParametersManager> _parametersManager = new();

    public EnvironmentCruderTests()
    {
        _parameters.Environments["Development"] = "Local development";
        _parametersManager.SetupGet(x => x.Parameters).Returns(_parameters);
    }

    [Fact]
    public void Constructor_WhenCalled_NamesTheEnvironmentRecords()
    {
        // Act
        var sut = new EnvironmentCruder(_parametersManager.Object, []);

        // Assert
        Assert.Equal("Environment", sut.CrudName);
        Assert.Equal("Environments", sut.CrudNamePlural);
    }

    [Fact]
    public void Constructor_WhenCalled_EditsTheGivenDictionary()
    {
        // Arrange
        Dictionary<string, string> environments = new() { ["Testing"] = "Test servers" };

        // Act
        var sut = new EnvironmentCruder(_parametersManager.Object, environments);

        // Assert
        Assert.True(sut.ContainsRecordWithKey("Testing"));
        Assert.False(sut.ContainsRecordWithKey("Development"));
        Assert.Equal("Test servers", sut.GetStatusFor("Testing"));
    }

    [Fact]
    public async Task Create_WhenCalled_EditsTheEnvironmentsOfTheParameters()
    {
        // Arrange
        var sut = EnvironmentCruder.Create(_parametersManager.Object);

        // Act
        await CliMenuTestAccess.InvokeAddRecordWithKey(sut, "Production", new TextItemData { Text = "Live servers" });

        // Assert
        Assert.True(sut.ContainsRecordWithKey("Development"));
        Assert.Equal("Live servers", _parameters.Environments["Production"]);
    }

    [Fact]
    public void GetListMenu_WhenCalled_ListsTheEnvironmentsAndOffersToGenerateTheStandardOnes()
    {
        // Act
        CliMenuSet listMenu = EnvironmentCruder.Create(_parametersManager.Object).GetListMenu();

        // Assert
        List<CliMenuCommand> commands = [.. CliMenuTestAccess.GetMenuItems(listMenu).Select(x => x.CliMenuCommand)];
        Assert.Equal(["Development"], commands.OfType<ItemSubMenuCliMenuCommand>().Select(x => x.Name));
        Assert.Single(commands.OfType<GenerateStandardEnvironmentsCliMenuCommand>());
    }

    //the Environments list of the parameters editor also counts the places that use an environment (EnvironmentUsages)
    [Theory]
    [InlineData("Development", 0, "Local development, Usage count: 0")]
    [InlineData("Development", 2, "Local development, Usage count: 2")]
    [InlineData("Empty", 1, "Usage count: 1")]
    public void GetStatusFor_WhenUsagesAreGiven_AddsTheUsageCount(string environmentName, int usageCount,
        string expected)
    {
        // Arrange
        _parameters.Environments["Empty"] = "";
        EnvironmentCruder sut = CreateSut(name =>
            name == environmentName
                ? [.. Enumerable.Range(1, usageCount).Select(x => new EnvironmentUsage($"P{x}", $"P{x}"))]
                : [new EnvironmentUsage("Wrong", "Wrong")]);

        // Act
        string? status = sut.GetStatusFor(environmentName);

        // Assert
        Assert.Equal(expected, status);
    }

    //the environment choices (EnvironmentNameFieldEditor) create the cruder without the places
    [Fact]
    public void GetStatusFor_WithoutUsages_ShowsOnlyTheDescription()
    {
        // Act & Assert
        Assert.Equal("Local development", CreateSut().GetStatusFor("Development"));
    }

    //the places come right after the fields; choosing one goes to its menu
    [Fact]
    public void GetItemMenu_WhenUsagesAreGiven_ListsThePlacesAsMenuLinksAfterTheFields()
    {
        // Arrange
        const string hiddenPlace = "G1/Remote/Srv|Development (Hide Remote Only Projects is on)";
        EnvironmentCruder sut = CreateSut(name => name == "Development"
            ?
            [
                new EnvironmentUsage("G1/App/Srv|Development", "G1/App/Srv|Development"),
                new EnvironmentUsage(hiddenPlace, "Support Tools Parameters Editor")
            ]
            : []);

        // Act
        List<CliMenuItem> menuItems = CliMenuTestAccess.GetMenuItems(sut.GetItemMenu("Development"));

        // Assert
        Assert.Equal(["Description", "G1/App/Srv|Development", hiddenPlace, "Exit to Environments menu"],
            menuItems.Select(x => x.MenuItemName).TakeLast(4));
        Assert.Equal(["G1/App/Srv|Development", "Support Tools Parameters Editor"],
            menuItems.Select(x => x.CliMenuCommand).OfType<InfoCliMenuCommand>().Select(x => x.GetMenuLinkToGo()));
    }

    [Fact]
    public void GetItemMenu_WithoutUsages_ListsNoPlaces()
    {
        // Act
        CliMenuSet itemMenu = CreateSut().GetItemMenu("Development");

        // Assert
        Assert.DoesNotContain(CliMenuTestAccess.GetMenuItems(itemMenu), x => x.CliMenuCommand is InfoCliMenuCommand);
    }

    private EnvironmentCruder CreateSut(Func<string, IReadOnlyList<EnvironmentUsage>>? getUsages = null)
    {
        return new EnvironmentCruder(_parametersManager.Object, _parameters.Environments, getUsages);
    }
}
