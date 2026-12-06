using System;
using System.IO;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.CliParametersEdit;
using Microsoft.Extensions.DependencyInjection;
using SupportTools.Menu.SupportToolsParametersEdit;
using SupportToolsData;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Menu.SupportToolsParametersEdit;

public sealed class NpmPackageUsagesTests
{
    private const string PackageName = "react-redux";

    private readonly SupportToolsParameters _parameters = new()
    {
        Projects =
        {
            ["Web"] = new ProjectModel { ProjectGroupName = "G2", FrontNpmPackageNames = [PackageName] },
            ["Db"] = new ProjectModel
            {
                ProjectGroupName = "G1",
                ProjectType = EProjectType.IsDbTools,
                FrontNpmPackageNames = [PackageName]
            },
            ["Other"] = new ProjectModel { ProjectGroupName = "G1", FrontNpmPackageNames = ["React-Redux"] }
        }
    };

    //IsDbTools hides the list in the project menu, where the project type is shown
    [Fact]
    public void Find_ListsTheProjectListsInMenuOrderAndMarksTheIsDbToolsProjects()
    {
        // Act & Assert
        Assert.Equal([
            new ItemUsage("G1/Db/Front Npm Package Names (Project Type is IsDbTools)", "G1/Db"),
            new ItemUsage("G2/Web/Front Npm Package Names", "G2/Web/Front Npm Package Names")
        ], NpmPackageUsages.Find(_parameters, PackageName));
    }

    [Fact]
    public void Find_WhenHideRemoteOnlyProjectsHidesTheProject_MarksItAndLinksToTheParametersEditor()
    {
        // Arrange
        _parameters.HideRemoteOnlyProjects = true;
        _parameters.Projects["Remote"] = new ProjectModel
        {
            ProjectGroupName = "G3",
            ProjectFolderName = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()),
            FrontNpmPackageNames = [PackageName]
        };

        // Act & Assert
        Assert.Equal(
            new ItemUsage("G3/Remote/Front Npm Package Names (Hide Remote Only Projects is on)",
                SupportToolsParametersEditor.MenuName), NpmPackageUsages.Find(_parameters, PackageName)[^1]);
    }

    [Fact]
    public async Task Find_EveryMenuLinkLeadsToTheMenuThatShowsThePackageOrTheProjectType()
    {
        // Arrange
        // ReSharper disable once using
        await using ServiceProvider serviceProvider = UsageMenuLinks.CreateServiceProvider(_parameters);

        // Act
        var usages = NpmPackageUsages.Find(_parameters, PackageName);

        // Assert
        Assert.Equal(nameof(EProjectType.IsDbTools),
            await UsageMenuLinks.GetMenuItemStatus(serviceProvider, usages[0].MenuLink, "Project Type"));
        CliMenuSet listMenu = await UsageMenuLinks.GetMenu(serviceProvider, usages[1].MenuLink);
        Assert.Contains(CliMenuTestAccess.GetMenuItems(listMenu), x => x.MenuItemName == PackageName);
    }
}
