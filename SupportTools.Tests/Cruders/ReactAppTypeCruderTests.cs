using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters;
using AppCliTools.CliParameters.CliMenuCommands;
using AppCliTools.CliParametersEdit;
using AppCliTools.CliTools.CliMenuCommands;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportTools.Cruders;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Cruders;

[Collection(ConsoleCaptureCollection.Name)]
public sealed class ReactAppTypeCruderTests : IDisposable
{
    private const string TemplateKey = "FakeReactApp";

    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly Mock<ILogger> _logger = new();
    private readonly TextWriter _originalConsoleOutput;
    private readonly SupportToolsParameters _parameters = new();
    private readonly Mock<IParametersManager> _parametersManager = new();

    public ReactAppTypeCruderTests()
    {
        _parameters.ReactAppTemplates[TemplateKey] = "FakeTemplate";
        _parametersManager.SetupGet(x => x.Parameters).Returns(_parameters);
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
    }

    [Fact]
    public void Constructor_WhenCalled_NamesTheReactAppTypeRecords()
    {
        // Act
        var sut = new ReactAppTypeCruder(_logger.Object, _parametersManager.Object, []);

        // Assert
        Assert.Equal("React App Type", sut.CrudName);
        Assert.Equal("React App Types", sut.CrudNamePlural);
    }

    [Fact]
    public void Constructor_WhenCalled_EditsTheGivenDictionary()
    {
        // Arrange
        Dictionary<string, string> templates = new() { ["OtherReactApp"] = "OtherTemplate" };

        // Act
        var sut = new ReactAppTypeCruder(_logger.Object, _parametersManager.Object, templates);

        // Assert
        Assert.True(sut.ContainsRecordWithKey("OtherReactApp"));
        Assert.False(sut.ContainsRecordWithKey(TemplateKey));
        Assert.Equal("OtherTemplate", sut.GetStatusFor("OtherReactApp"));
    }

    [Fact]
    public async Task Create_WhenCalled_EditsTheReactAppTemplatesOfTheParameters()
    {
        // Arrange
        ReactAppTypeCruder sut = CreateSut();

        // Act
        await CliMenuTestAccess.InvokeAddRecordWithKey(sut, "NewReactApp", new TextItemData { Text = "NewTemplate" });

        // Assert
        Assert.True(sut.ContainsRecordWithKey(TemplateKey));
        Assert.Equal("NewTemplate", _parameters.ReactAppTemplates["NewReactApp"]);
    }

    [Fact]
    public void GetListMenu_WhenCalled_ListsTheTypesAndOffersToReCreateAllReactApps()
    {
        // Act
        CliMenuSet listMenu = CreateSut().GetListMenu();

        // Assert
        List<CliMenuCommand> commands = GetCommands(listMenu);
        Assert.Equal([TemplateKey], commands.OfType<ItemSubMenuCliMenuCommand>().Select(x => x.Name));
        Assert.Single(commands.OfType<ReCreateAllReactAppsByTemplatesCliMenuCommand>());
    }

    [Fact]
    public void FillDetailsSubMenu_WhenTypeExists_OffersToReCreateItsReactApp()
    {
        // Arrange
        var itemMenu = new CliMenuSet(TemplateKey);

        // Act
        CreateSut().FillDetailsSubMenu(itemMenu, TemplateKey);

        // Assert
        List<CliMenuCommand> commands = GetCommands(itemMenu);
        Assert.Single(commands.OfType<ReCreateReactAppByTemplateNameCliMenuCommand>());
        //the menu items of the base cruder stay in front of it
        Assert.IsType<RecordKeyEditorCliMenuCommand>(commands[0]);
        Assert.IsType<ReCreateReactAppByTemplateNameCliMenuCommand>(commands[^1]);
    }

    [Fact]
    public void FillDetailsSubMenu_WhenTypeDoesNotExist_AddsNothing()
    {
        // Arrange
        var itemMenu = new CliMenuSet("Missing");

        // Act
        CreateSut().FillDetailsSubMenu(itemMenu, "Missing");

        // Assert
        Assert.Empty(GetCommands(itemMenu));
        Assert.Contains("React App Type with Name Missing is not exists.", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    private ReactAppTypeCruder CreateSut()
    {
        return ReactAppTypeCruder.Create(_logger.Object, _parametersManager.Object);
    }

    private static List<CliMenuCommand> GetCommands(CliMenuSet menuSet)
    {
        return [.. CliMenuTestAccess.GetMenuItems(menuSet).Select(x => x.CliMenuCommand)];
    }

    //the ReactAppTemplates list of the parameters editor also counts the places that use a template (ReactAppTemplateUsages)
    [Fact]
    public void GetStatusFor_WhenUsagesAreGiven_AddsTheUsageCountAfterTheDescription()
    {
        // Arrange
        var sut = new ReactAppTypeCruder(_logger.Object, _parametersManager.Object, _parameters.ReactAppTemplates,
            TwoPlacesOf);

        // Act & Assert
        Assert.Equal("FakeTemplate, Usage count: 2", sut.GetStatusFor("FakeReactApp"));
    }

    //the template choices create the cruder without the places
    [Fact]
    public void GetStatusFor_WithoutUsages_ShowsOnlyTheDescription()
    {
        // Act & Assert
        Assert.Equal("FakeTemplate",
            ReactAppTypeCruder.Create(_logger.Object, _parametersManager.Object).GetStatusFor("FakeReactApp"));
    }

    //the places come at the end of the record menu, before the escape command; choosing one goes to its menu
    [Fact]
    public void GetItemMenu_WhenUsagesAreGiven_ListsThePlacesAsMenuLinks()
    {
        // Arrange
        var sut = new ReactAppTypeCruder(_logger.Object, _parametersManager.Object, _parameters.ReactAppTemplates,
            TwoPlacesOf);

        // Act
        List<CliMenuItem> menuItems = CliMenuTestAccess.GetMenuItems(sut.GetItemMenu("FakeReactApp"));

        // Assert
        Assert.Equal(["P1", "P2"], menuItems.Select(x => x.MenuItemName).SkipLast(1).TakeLast(2));
        Assert.Equal(["L1", "L2"],
            menuItems.Select(x => x.CliMenuCommand).OfType<InfoCliMenuCommand>().Select(x => x.GetMenuLinkToGo()));
    }

    [Fact]
    public void GetItemMenu_WithoutUsages_ListsNoPlaces()
    {
        // Act
        CliMenuSet itemMenu = ReactAppTypeCruder.Create(_logger.Object, _parametersManager.Object)
            .GetItemMenu("FakeReactApp");

        // Assert
        Assert.DoesNotContain(CliMenuTestAccess.GetMenuItems(itemMenu), x => x.CliMenuCommand is InfoCliMenuCommand);
    }

    private static IReadOnlyList<ItemUsage> TwoPlacesOf(string name)
    {
        return name == "FakeReactApp" ? [new ItemUsage("P1", "L1"), new ItemUsage("P2", "L2")] : [];
    }
}
