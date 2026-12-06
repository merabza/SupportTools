using System;
using System.Collections.Generic;
using System.Net.Http;
using AppCliTools.CliMenu;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.ServerInfosList;
using SupportTools.Tests.Registry.Mappers;
using SupportToolsData;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;
using Xunit;

namespace SupportTools.Tests.Menu.ProjectGroupsList.ProjectsList.ServerInfosList;

public sealed class ServerInfoSubMenuCliMenuCommandTests
{
    private readonly SupportToolsParameters _parameters = new();
    private readonly Mock<IParametersManager> _parametersManager = new();

    public ServerInfoSubMenuCliMenuCommandTests()
    {
        _parameters.Projects[ProjectTestData.Name] = ProjectTestData.NewProject();
        _parameters.ProjectModelTemplates[ProjectTestData.Name] = ProjectTestData.NewProject();
        _parameters.ProjectModelTemplates[ProjectTestData.Name].ServerInfos.Remove(ProjectTestData.TestKey);
        _parametersManager.SetupGet(x => x.Parameters).Returns(_parameters);
    }

    [Fact]
    public void Constructor_NamesTheCommandByTheItemKeyAndLoadsASubMenu()
    {
        // Act
        var sut = new ServerInfoSubMenuCliMenuCommand(new Mock<IApplication>().Object, new Mock<ILogger>().Object,
            new Mock<IHttpClientFactory>().Object, "PAZISI|Production", _parametersManager.Object, ProjectTestData.Name,
            ProjectTestData.ProdKey, new Mock<IServiceProvider>().Object);

        // Assert
        Assert.Equal("PAZISI|Production", sut.Name);
        Assert.Equal(EMenuAction.LoadSubMenu, sut.MenuActionOnBodySuccess);
    }

    //the project's server menu offers the copy; it reads the project's ServerInfos
    [Fact]
    public void GetSubMenu_OfProject_IsTheProjectServerMenu()
    {
        // Arrange
        var sut = new ServerInfoSubMenuCliMenuCommand(new Mock<IApplication>().Object, new Mock<ILogger>().Object,
            new Mock<IHttpClientFactory>().Object, "Merinson|Test", _parametersManager.Object, ProjectTestData.Name,
            ProjectTestData.TestKey, new Mock<IServiceProvider>().Object);

        // Act
        List<CliMenuItem> items = CliMenuTestAccess.GetMenuItems(sut.GetSubMenu());

        // Assert
        Assert.Contains(items, x => x.CliMenuCommand is CopyServerInfoCliMenuCommand);
    }

    //the template has no Test server, so the template's menu cannot be the project's
    [Fact]
    public void GetSubMenu_OfTemplate_IsTheTemplateServerMenu()
    {
        // Arrange
        var sut = new ServerInfoSubMenuCliMenuCommand(new Mock<IApplication>().Object, new Mock<ILogger>().Object,
            new Mock<IHttpClientFactory>().Object, "PAZISI|Production", _parametersManager.Object, ProjectTestData.Name,
            EProjectRecordKind.Template, ProjectTestData.ProdKey, new Mock<IServiceProvider>().Object);

        // Act
        List<CliMenuItem> items = CliMenuTestAccess.GetMenuItems(sut.GetSubMenu());

        // Assert
        Assert.DoesNotContain(items, x => x.CliMenuCommand is CopyServerInfoCliMenuCommand);
        Assert.IsType<SelectServerAllowToolsCliMenuCommand>(items[^2].CliMenuCommand);
        Assert.Equal("Exit to Servers menu", items[^1].MenuItemName);
    }
}
