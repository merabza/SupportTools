using System;
using System.IO;
using System.Threading.Tasks;
using AppCliTools.CliParametersEdit;
using Microsoft.Extensions.DependencyInjection;
using SupportTools.Menu.SupportToolsParametersEdit;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Menu.SupportToolsParametersEdit;

public sealed class EditorConfigPatternUsagesTests
{
    private const string PatternName = "default";

    private readonly SupportToolsParameters _parameters = new()
    {
        Projects =
        {
            ["Beta"] = new ProjectModel { ProjectGroupName = "G1", EditorConfigPatternName = PatternName },
            ["Alpha"] = new ProjectModel { ProjectGroupName = "G2", EditorConfigPatternName = PatternName },
            ["NoGroup"] = new ProjectModel { EditorConfigPatternName = PatternName },
            ["Other"] = new ProjectModel { ProjectGroupName = "G1", EditorConfigPatternName = "Default" }
        }
    };

    //the groups and their projects in menu order; a project without a group is in the no-group menu
    [Fact]
    public void Find_ListsTheProjectsInMenuOrder()
    {
        // Arrange
        string noGroup = $"{SupportToolsParameters.FixProjectGroupName(null)}/NoGroup";

        // Act & Assert
        Assert.Equal([
            new ItemUsage(noGroup, noGroup), new ItemUsage("G1/Beta", "G1/Beta"),
            new ItemUsage("G2/Alpha", "G2/Alpha")
        ], EditorConfigPatternUsages.Find(_parameters, PatternName));
    }

    [Fact]
    public void Find_WhenHideRemoteOnlyProjectsHidesTheProject_MarksItAndLinksToTheParametersEditor()
    {
        // Arrange
        _parameters.Projects.Clear();
        _parameters.HideRemoteOnlyProjects = true;
        _parameters.Projects["Remote"] = new ProjectModel
        {
            ProjectGroupName = "G1",
            ProjectFolderName = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()),
            EditorConfigPatternName = PatternName
        };

        // Act & Assert
        Assert.Equal(
            new ItemUsage("G1/Remote (Hide Remote Only Projects is on)", SupportToolsParametersEditor.MenuName),
            Assert.Single(EditorConfigPatternUsages.Find(_parameters, PatternName)));
    }

    [Fact]
    public async Task Find_MenuLinkLeadsToTheProjectMenuThatShowsThePattern()
    {
        // Arrange
        // ReSharper disable once using
        await using ServiceProvider serviceProvider = UsageMenuLinks.CreateServiceProvider(_parameters);

        // Act
        ItemUsage usage = EditorConfigPatternUsages.Find(_parameters, PatternName)[0];

        // Assert
        Assert.StartsWith(PatternName,
            await UsageMenuLinks.GetMenuItemStatus(serviceProvider, usage.MenuLink, "Editor Config Pattern Name"));
    }
}
