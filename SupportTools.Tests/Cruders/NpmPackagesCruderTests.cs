using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters;
using AppCliTools.CliParametersEdit;
using AppCliTools.CliTools.CliMenuCommands;
using Moq;
using ParametersManagement.LibParameters;
using SupportTools.Cruders;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Cruders;

public sealed class NpmPackagesCruderTests
{
    private readonly SupportToolsParameters _parameters = new();
    private readonly Mock<IParametersManager> _parametersManager = new();

    public NpmPackagesCruderTests()
    {
        _parameters.NpmPackages["fake-ui-kit"] = "Fake UI components";
        _parametersManager.SetupGet(x => x.Parameters).Returns(_parameters);
    }

    [Fact]
    public void Constructor_WhenCalled_NamesTheNpmPackageRecords()
    {
        // Act
        var sut = new NpmPackagesCruder(_parametersManager.Object, []);

        // Assert
        Assert.Equal("Npm Package", sut.CrudName);
        Assert.Equal("Npm Packages", sut.CrudNamePlural);
    }

    [Fact]
    public void Constructor_WhenCalled_EditsTheGivenDictionary()
    {
        // Arrange
        Dictionary<string, string> npmPackages = new() { ["fake-router"] = "Fake router" };

        // Act
        var sut = new NpmPackagesCruder(_parametersManager.Object, npmPackages);

        // Assert
        Assert.True(sut.ContainsRecordWithKey("fake-router"));
        Assert.False(sut.ContainsRecordWithKey("fake-ui-kit"));
        Assert.Equal("Fake router", sut.GetStatusFor("fake-router"));
    }

    [Fact]
    public async Task Create_WhenCalled_EditsTheNpmPackagesOfTheParameters()
    {
        // Arrange
        var sut = NpmPackagesCruder.Create(_parametersManager.Object);

        // Act
        await CliMenuTestAccess.InvokeAddRecordWithKey(sut, "fake-forms", new TextItemData { Text = "Fake forms" });

        // Assert
        Assert.True(sut.ContainsRecordWithKey("fake-ui-kit"));
        Assert.Equal("Fake forms", _parameters.NpmPackages["fake-forms"]);
    }

    //the NpmPackages list of the parameters editor also counts the places that use a package (NpmPackageUsages)
    [Fact]
    public void GetStatusFor_WhenUsagesAreGiven_AddsTheUsageCountAfterTheDescription()
    {
        // Arrange
        NpmPackagesCruder sut = new NpmPackagesCruder(_parametersManager.Object, _parameters.NpmPackages, TwoPlacesOf);

        // Act & Assert
        Assert.Equal("Fake UI components, Usage count: 2", sut.GetStatusFor("fake-ui-kit"));
    }

    //the package choices create the cruder without the places
    [Fact]
    public void GetStatusFor_WithoutUsages_ShowsOnlyTheDescription()
    {
        // Act & Assert
        Assert.Equal("Fake UI components", NpmPackagesCruder.Create(_parametersManager.Object).GetStatusFor("fake-ui-kit"));
    }

    //the places come at the end of the record menu, before the escape command; choosing one goes to its menu
    [Fact]
    public void GetItemMenu_WhenUsagesAreGiven_ListsThePlacesAsMenuLinks()
    {
        // Arrange
        NpmPackagesCruder sut = new NpmPackagesCruder(_parametersManager.Object, _parameters.NpmPackages, TwoPlacesOf);

        // Act
        List<CliMenuItem> menuItems = CliMenuTestAccess.GetMenuItems(sut.GetItemMenu("fake-ui-kit"));

        // Assert
        Assert.Equal(["P1", "P2"], menuItems.Select(x => x.MenuItemName).SkipLast(1).TakeLast(2));
        Assert.Equal(["L1", "L2"],
            menuItems.Select(x => x.CliMenuCommand).OfType<InfoCliMenuCommand>().Select(x => x.GetMenuLinkToGo()));
    }

    [Fact]
    public void GetItemMenu_WithoutUsages_ListsNoPlaces()
    {
        // Act
        CliMenuSet itemMenu = NpmPackagesCruder.Create(_parametersManager.Object).GetItemMenu("fake-ui-kit");

        // Assert
        Assert.DoesNotContain(CliMenuTestAccess.GetMenuItems(itemMenu), x => x.CliMenuCommand is InfoCliMenuCommand);
    }

    private static IReadOnlyList<ItemUsage> TwoPlacesOf(string name)
    {
        return name == "fake-ui-kit" ? [new ItemUsage("P1", "L1"), new ItemUsage("P2", "L2")] : [];
    }
}
