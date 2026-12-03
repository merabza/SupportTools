using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters;
using AppCliTools.CliParameters.CliMenuCommands;
using AppCliTools.CliTools.CliMenuCommands;
using LibGitData.Models;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportTools.CliMenuCommands.GitIgnoreFileTypes;
using SupportTools.Cruders;
using SupportTools.Menu.SyncRegistry;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Cruders;

public sealed class GitIgnoreModelsCruderTests
{
    private const string PatternName = "DotnetPattern";

    private readonly Mock<IHttpClientFactory> _httpClientFactory = new();
    private readonly Mock<ILogger> _logger = new();
    private readonly SupportToolsParameters _parameters = new();
    private readonly Mock<IParametersManager> _parametersManager = new();

    public GitIgnoreModelsCruderTests()
    {
        _parameters.GitIgnorePatterns.Add(PatternName);
        _parameters.Gits["MainGit"] = new GitDataModel { GitIgnorePatternName = PatternName };
        _parameters.Gits["OtherGit"] = new GitDataModel { GitIgnorePatternName = "OtherPattern" };
        _parameters.Gits["NoPatternGit"] = new GitDataModel();
        _parametersManager.SetupGet(x => x.Parameters).Returns(_parameters);
    }

    [Fact]
    public void Constructor_WhenCalled_NamesTheGitIgnoreModelRecords()
    {
        // Act
        var sut = new GitIgnoreModelsCruder(_logger.Object, _httpClientFactory.Object, _parametersManager.Object, []);

        // Assert
        Assert.Equal("GitIgnore Model", sut.CrudName);
        Assert.Equal("GitIgnore Models", sut.CrudNamePlural);
    }

    [Fact]
    public void Constructor_WhenCalled_EditsTheGivenList()
    {
        // Act
        var sut = new GitIgnoreModelsCruder(_logger.Object, _httpClientFactory.Object, _parametersManager.Object,
            ["OtherPattern"]);

        // Assert
        Assert.True(sut.ContainsRecordWithKey("OtherPattern"));
        Assert.False(sut.ContainsRecordWithKey(PatternName));
    }

    [Fact]
    public async Task Create_WhenCalled_EditsTheGitIgnorePatternsOfTheParameters()
    {
        // Arrange
        GitIgnoreModelsCruder sut = CreateSut();

        // Act
        await CliMenuTestAccess.InvokeAddRecordWithKey(sut, "NodePattern", new TextItemData());

        // Assert
        Assert.True(sut.ContainsRecordWithKey(PatternName));
        Assert.Equal([PatternName, "NodePattern"], _parameters.GitIgnorePatterns);
    }

    [Fact]
    public void GetListMenu_WhenCalled_ListsThePatternsAndOffersTheGitIgnoreFilesCommands()
    {
        // Act
        CliMenuSet listMenu = CreateSut().GetListMenu();

        // Assert
        List<CliMenuCommand> commands = GetCommands(listMenu);
        Assert.Equal([PatternName], commands.OfType<ItemSubMenuCliMenuCommand>().Select(x => x.Name));
        Assert.Single(commands.OfType<CheckGitIgnoreFilesCliMenuCommand>());
        Assert.Single(commands.OfType<UpdateGitIgnoreFilesCliMenuCommand>());
        Assert.Single(commands.OfType<GenerateStandardGitignoreFilesCliMenuCommand>());
        //the shortcut of Sync Registry for the templates only (D4)
        Assert.Equal("Sync GitIgnorePatterns With SupportToolsServer...",
            Assert.Single(commands.OfType<SyncRegistryCliMenuCommand>()).Name);
    }

    [Fact]
    public void GetItemMenu_WhenCalled_OffersToApplyThePatternToTheProjectsWithoutOne()
    {
        // Act
        CliMenuSet itemMenu = CreateSut().GetItemMenu(PatternName);

        // Assert
        List<CliMenuCommand> commands = GetCommands(itemMenu);
        Assert.Single(commands.OfType<ApplyThisFileTypeToAllProjectsThatDoNotHaveATypeSpecifiedCliMenuCommand>());
        //the record name editor of the base cruder is still there
        Assert.Single(commands.OfType<RecordKeyEditorCliMenuCommand>());
    }

    //the count is the number of the gits that use the pattern (GitIgnorePatternUsages), whatever their projects
    [Fact]
    public void GetStatusFor_WhenGitsUseThePattern_CountsTheGits()
    {
        // Arrange
        _parameters.Gits["SecondGit"] = new GitDataModel { GitIgnorePatternName = PatternName };
        _parameters.Projects["FirstProject"] = new ProjectModel { GitProjectNames = ["MainGit", "MainGit"] };

        // Act
        string status = CreateSut().GetStatusFor(PatternName);

        // Assert
        Assert.Equal("Usage count: 2", status);
    }

    [Fact]
    public void GetStatusFor_WhenNoGitUsesThePattern_CountsNoUsage()
    {
        // Act
        string status = CreateSut().GetStatusFor("UnusedPattern");

        // Assert
        Assert.Equal("Usage count: 0", status);
    }

    [Fact]
    public void GetStatusFor_WhenPatternNameDiffersInCase_DoesNotCountIt()
    {
        // Act
        string status = CreateSut().GetStatusFor(PatternName.ToUpperInvariant());

        // Assert
        Assert.Equal("Usage count: 0", status);
    }

    //the gits that use the pattern come after the commands, linked to their menus
    [Fact]
    public void GetItemMenu_WhenGitsUseThePattern_ListsThemAsMenuLinksAfterTheCommands()
    {
        // Act
        List<CliMenuCommand> commands = GetCommands(CreateSut().GetItemMenu(PatternName));

        // Assert
        var place = Assert.IsType<InfoCliMenuCommand>(commands[^2]);
        Assert.Equal("Support Tools Parameters Editor/Gits/MainGit", place.Name);
        Assert.Equal("Support Tools Parameters Editor/Gits/MainGit", place.GetMenuLinkToGo());
        Assert.Single(commands.OfType<InfoCliMenuCommand>());
    }

    private GitIgnoreModelsCruder CreateSut()
    {
        return GitIgnoreModelsCruder.Create(_logger.Object, _httpClientFactory.Object, _parametersManager.Object);
    }

    private static List<CliMenuCommand> GetCommands(CliMenuSet menuSet)
    {
        return [.. CliMenuTestAccess.GetMenuItems(menuSet).Select(x => x.CliMenuCommand)];
    }
}
