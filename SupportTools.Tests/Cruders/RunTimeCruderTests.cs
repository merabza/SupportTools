using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters;
using AppCliTools.CliParameters.CliMenuCommands;
using AppCliTools.CliParametersEdit;
using AppCliTools.CliTools.CliMenuCommands;
using Moq;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportTools.Cruders;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Cruders;

public sealed class RunTimeCruderTests
{
    private readonly SupportToolsParameters _parameters = new();
    private readonly Mock<IParametersManager> _parametersManager = new();

    public RunTimeCruderTests()
    {
        _parameters.RunTimes["win-x64"] = "Windows 64 bit";
        _parametersManager.SetupGet(x => x.Parameters).Returns(_parameters);
    }

    [Fact]
    public void Constructor_WhenCalled_NamesTheRunTimeRecords()
    {
        // Act
        var sut = new RunTimeCruder(_parametersManager.Object, []);

        // Assert
        Assert.Equal("RunTime", sut.CrudName);
        Assert.Equal("RunTimes", sut.CrudNamePlural);
    }

    [Fact]
    public void Constructor_WhenCalled_EditsTheGivenDictionary()
    {
        // Arrange
        Dictionary<string, string> runTimes = new() { ["osx-arm64"] = "macOS on Apple silicon" };

        // Act
        var sut = new RunTimeCruder(_parametersManager.Object, runTimes);

        // Assert
        Assert.True(sut.ContainsRecordWithKey("osx-arm64"));
        Assert.False(sut.ContainsRecordWithKey("win-x64"));
        Assert.Equal("macOS on Apple silicon", sut.GetStatusFor("osx-arm64"));
    }

    [Fact]
    public async Task Create_WhenCalled_EditsTheRunTimesOfTheParameters()
    {
        // Arrange
        var sut = RunTimeCruder.Create(_parametersManager.Object);

        // Act
        await CliMenuTestAccess.InvokeAddRecordWithKey(sut, "linux-x64", new TextItemData { Text = "Linux 64 bit" });

        // Assert
        Assert.True(sut.ContainsRecordWithKey("win-x64"));
        Assert.Equal("Linux 64 bit", _parameters.RunTimes["linux-x64"]);
    }

    [Fact]
    public void GetListMenu_WhenCalled_ListsTheRunTimesAndOffersToGenerateTheStandardOnes()
    {
        // Act
        CliMenuSet listMenu = RunTimeCruder.Create(_parametersManager.Object).GetListMenu();

        // Assert
        List<CliMenuCommand> commands = [.. CliMenuTestAccess.GetMenuItems(listMenu).Select(x => x.CliMenuCommand)];
        Assert.Equal(["win-x64"], commands.OfType<ItemSubMenuCliMenuCommand>().Select(x => x.Name));
        Assert.Single(commands.OfType<GenerateStandardRunTimesCliMenuCommand>());
    }

    //the RunTimes list of the parameters editor also counts the places that use a runtime (RunTimeUsages)
    [Fact]
    public void GetStatusFor_WhenUsagesAreGiven_AddsTheUsageCountAfterTheDescription()
    {
        // Arrange
        RunTimeCruder sut = new RunTimeCruder(_parametersManager.Object, _parameters.RunTimes, TwoPlacesOf);

        // Act & Assert
        Assert.Equal("Windows 64 bit, Usage count: 2", sut.GetStatusFor("win-x64"));
    }

    //the runtime choices create the cruder without the places
    [Fact]
    public void GetStatusFor_WithoutUsages_ShowsOnlyTheDescription()
    {
        // Act & Assert
        Assert.Equal("Windows 64 bit", RunTimeCruder.Create(_parametersManager.Object).GetStatusFor("win-x64"));
    }

    //the places come at the end of the record menu, before the escape command; choosing one goes to its menu
    [Fact]
    public void GetItemMenu_WhenUsagesAreGiven_ListsThePlacesAsMenuLinks()
    {
        // Arrange
        RunTimeCruder sut = new RunTimeCruder(_parametersManager.Object, _parameters.RunTimes, TwoPlacesOf);

        // Act
        List<CliMenuItem> menuItems = CliMenuTestAccess.GetMenuItems(sut.GetItemMenu("win-x64"));

        // Assert
        Assert.Equal(["P1", "P2"], menuItems.Select(x => x.MenuItemName).SkipLast(1).TakeLast(2));
        Assert.Equal(["L1", "L2"],
            menuItems.Select(x => x.CliMenuCommand).OfType<InfoCliMenuCommand>().Select(x => x.GetMenuLinkToGo()));
    }

    [Fact]
    public void GetItemMenu_WithoutUsages_ListsNoPlaces()
    {
        // Act
        CliMenuSet itemMenu = RunTimeCruder.Create(_parametersManager.Object).GetItemMenu("win-x64");

        // Assert
        Assert.DoesNotContain(CliMenuTestAccess.GetMenuItems(itemMenu), x => x.CliMenuCommand is InfoCliMenuCommand);
    }

    private static IReadOnlyList<ItemUsage> TwoPlacesOf(string name)
    {
        return name == "win-x64" ? [new ItemUsage("P1", "L1"), new ItemUsage("P2", "L2")] : [];
    }
}
