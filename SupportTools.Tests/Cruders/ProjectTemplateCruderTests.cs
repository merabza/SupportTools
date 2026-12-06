using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using AppCliTools.LibDataInput;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibParameters;
using SupportTools.CliMenuCommands;
using SupportTools.Cruders;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.SelectProjectAllowTools;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.ServerInfosList;
using SupportTools.Menu.ProjectTemplates;
using SupportTools.Tests.Registry.Mappers;
using SupportToolsData;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;
using Xunit;

namespace SupportTools.Tests.Cruders;

public sealed class ProjectTemplateCruderTests
{
    private const string TemplateName = "Service Template";

    private readonly SupportToolsParameters _parameters = new();
    private readonly Mock<IParametersManager> _parametersManager = new();

    public ProjectTemplateCruderTests()
    {
        _parameters.ProjectModelTemplates[TemplateName] = ProjectTestData.NewProject();
        _parametersManager.SetupGet(x => x.Parameters).Returns(_parameters);
        _parametersManager.Setup(x => x.Save(It.IsAny<IParameters>(), It.IsAny<string>(), It.IsAny<string?>(),
            It.IsAny<CancellationToken>())).ReturnsAsync(true);
    }

    [Fact]
    public void GetListMenu_ListsTemplatesAfterNewProjectTemplate()
    {
        // Act
        List<string> names = [.. CliMenuTestAccess.GetMenuItems(CreateSut().GetListMenu()).Select(x => x.MenuItemName)];

        // Assert
        Assert.Equal("Project Templates", CreateSut().CrudNamePlural);
        Assert.Equal(["New Project Template", TemplateName], names.Take(2));
    }

    [Fact]
    public void FieldEditors_AreTheFieldEditorsOfProject()
    {
        // Arrange
        var projectCruder = ProjectCruder.Create(new Mock<IApplication>().Object, new Mock<ILogger>().Object,
            new Mock<IHttpClientFactory>().Object, _parametersManager.Object);

        // Act
        List<string> templateFields = [.. CliMenuTestAccess.GetFieldEditors(CreateSut()).Select(x => x.PropertyName)];

        // Assert
        Assert.Equal(CliMenuTestAccess.GetFieldEditors(projectCruder).Select(x => x.PropertyName), templateFields);
    }

    //the commands of the record, then its fields, then the parts that the project edits in its own menu
    [Fact]
    public void GetItemMenu_WhenTemplateExists_OffersCreateProjectFieldsAndProjectParts()
    {
        // Act
        List<CliMenuItem> items = CliMenuTestAccess.GetMenuItems(CreateSut().GetItemMenu(TemplateName));
        List<string> names = [.. items.Select(x => x.MenuItemName)];

        // Assert
        Assert.Equal(
            ["Delete this record", "Edit All fields in sequence", "Create Project From Template", "Record Name"],
            names.Take(4));
        Assert.IsType<CreateProjectFromTemplateCliMenuCommand>(items[2].CliMenuCommand);
        int redundant = names.IndexOf("Create New Redundant File Name");
        Assert.True(redundant > 4);
        Assert.Equal(["Class1.cs", "WeatherForecast.cs", "Git", "Select Allow tools...", "New Server"],
            names.Skip(redundant + 1).Take(5));
        Assert.IsType<ProjectTemplateGitsCliMenuCommand>(items[redundant + 3].CliMenuCommand);
        Assert.IsType<SelectProjectAllowToolsCliMenuCommand>(items[redundant + 4].CliMenuCommand);
        Assert.Equal(["Merinson|Test", "PAZISI|Production"], names.Skip(redundant + 6).Take(2));
        Assert.IsType<ServerInfoSubMenuCliMenuCommand>(items[redundant + 6].CliMenuCommand);
    }

    //the template follows the project's rules: an IsDbTools template hides the application fields
    [Fact]
    public void GetItemMenu_WhenTemplateIsDbTools_HidesTheApplicationFields()
    {
        // Arrange
        _parameters.ProjectModelTemplates[TemplateName] = new ProjectModel { ProjectType = EProjectType.IsDbTools };

        // Act
        List<string> names =
            [.. CliMenuTestAccess.GetMenuItems(CreateSut().GetItemMenu(TemplateName)).Select(x => x.MenuItemName)];

        // Assert
        Assert.Contains("Project Type", names);
        Assert.DoesNotContain("Major Version", names);
        Assert.DoesNotContain("Main Project Name", names);
    }

    [Fact]
    public void GetItemMenu_WhenTemplateIsMissing_OffersNoPartsOfIt()
    {
        // Act
        List<string> names =
            [.. CliMenuTestAccess.GetMenuItems(CreateSut().GetItemMenu("Missing")).Select(x => x.MenuItemName)];

        // Assert
        Assert.Equal([
            "Delete this record", "Edit All fields in sequence", "Create Project From Template",
            "Exit to Project Templates menu"
        ], names);
    }

    //a redundant file name is shown as the name of its item, like in the project menu
    [Fact]
    public void GetItemMenu_ShowsTheRedundantFileNamesAsNames()
    {
        // Act
        List<CliMenuItem> items = CliMenuTestAccess.GetMenuItems(CreateSut().GetItemMenu(TemplateName));

        // Assert
        CliMenuItem redundant = Assert.Single(items, x => x.MenuItemName == "Class1.cs");
        Assert.True(redundant.CliMenuCommand.NameIsStatus);
    }

    [Fact]
    public void ServerInfoMenu_OfTemplate_HasOnlyFieldsAndAllowTools()
    {
        // Arrange
        var sut = ServerInfoCruder.Create(new Mock<IApplication>().Object, new Mock<IServiceProvider>().Object,
            new Mock<ILogger>().Object, new Mock<IHttpClientFactory>().Object, _parametersManager.Object, TemplateName,
            EProjectRecordKind.Template);

        // Act
        List<CliMenuItem> items = CliMenuTestAccess.GetMenuItems(sut.GetItemMenu(ProjectTestData.ProdKey));

        // Assert
        Assert.DoesNotContain(items, x => x.CliMenuCommand is CopyServerInfoCliMenuCommand);
        Assert.DoesNotContain(items, x => x.CliMenuCommand is CheckAppSettingsFileCliMenuCommand);
        Assert.DoesNotContain(items, x => x.CliMenuCommand is ProjectServerToolTaskCliMenuCommand);
        Assert.IsType<SelectServerAllowToolsCliMenuCommand>(items[^2].CliMenuCommand);
        Assert.Contains(items, x => x.MenuItemName == "Server Name");
    }

    [Fact]
    public void GitsMenu_OfTemplate_OffersAddAndTheTemplateGits()
    {
        // Arrange
        var sut = new ProjectTemplateGitsCliMenuCommand(new Mock<ILogger>().Object,
            new Mock<IHttpClientFactory>().Object, _parametersManager.Object, TemplateName);

        // Act
        List<CliMenuItem> items = CliMenuTestAccess.GetMenuItems(sut.GetSubMenu());

        // Assert
        Assert.Equal("Git", sut.Name);
        Assert.Equal("Git Projects", sut.GetSubMenu().Caption);
        Assert.Equal(["Add Git Project", "AppFake", "SystemTools", "Exit to level up menu"],
            items.Select(x => x.MenuItemName));
        Assert.IsType<NewGitCliMenuCommand>(items[0].CliMenuCommand);
    }

    [Fact]
    public void GitsMenu_WhenTemplateIsMissing_OffersOnlyTheAdd()
    {
        // Arrange
        var sut = new ProjectTemplateGitsCliMenuCommand(new Mock<ILogger>().Object,
            new Mock<IHttpClientFactory>().Object, _parametersManager.Object, "Missing");

        // Act
        List<CliMenuItem> items = CliMenuTestAccess.GetMenuItems(sut.GetSubMenu());

        // Assert
        Assert.Equal(["Add Git Project", "Exit to level up menu"], items.Select(x => x.MenuItemName));
    }

    //the delete of a git removes that git from this template
    [Fact]
    public async Task GitMenu_OfTemplate_DeletesTheGitFromTheTemplate()
    {
        // Arrange
        var sut = new ProjectTemplateGitCliMenuCommand(_parametersManager.Object, TemplateName, "SystemTools");
        CliMenuSet menu = sut.GetSubMenu();
        List<CliMenuItem> items = CliMenuTestAccess.GetMenuItems(menu);
        var delete = Assert.IsType<DeleteGitProjectCliMenuCommand>(items[0].CliMenuCommand);
        Inputer.AnswerYesToAll = true;

        // Act
        bool result;
        try
        {
            result = await CliMenuTestAccess.InvokeRunBody(delete);
        }
        finally
        {
            Inputer.AnswerYesToAll = false;
        }

        // Assert
        Assert.Equal("SystemTools", sut.Name);
        Assert.Equal("SystemTools", menu.Caption);
        Assert.Equal(["Delete Git Project", "Exit to Git menu"], items.Select(x => x.MenuItemName));
        Assert.True(result);
        Assert.Equal(["AppFake"], _parameters.ProjectModelTemplates[TemplateName].GitProjectNames);
    }

    [Fact]
    public async Task SelectProjectAllowTools_OfTemplate_ChangesTemplateOnly()
    {
        // Arrange
        _parameters.Projects[TemplateName] = ProjectTestData.NewProject();
        var sut = new SelectProjectAllowToolsCliMenuCommand(_parametersManager.Object, TemplateName,
            EProjectRecordKind.Template, (_, checks) =>
            {
                foreach (string key in checks.Keys.ToList())
                {
                    checks[key] = false;
                }
            });

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(sut);

        // Assert
        Assert.True(result);
        //RecreateDevDatabase is hidden (UsesDatabase is off), so its choice stays
        Assert.Equal([EProjectTools.RecreateDevDatabase],
            _parameters.ProjectModelTemplates[TemplateName].AllowToolsList);
        Assert.Equal(2, _parameters.Projects[TemplateName].AllowToolsList.Count);
    }

    [Fact]
    public async Task SelectServerAllowTools_OfTemplate_ChangesTemplateServer()
    {
        // Arrange
        var sut = new SelectServerAllowToolsCliMenuCommand(_parametersManager.Object, TemplateName,
            ProjectTestData.TestKey, EProjectRecordKind.Template,
            (_, checks) => checks[nameof(EProjectServerTools.ProgramUpdater)] = true);

        // Act
        bool result = await CliMenuTestAccess.InvokeRunBody(sut);

        // Assert
        Assert.True(result);
        Assert.Contains(EProjectServerTools.ProgramUpdater,
            _parameters.ProjectModelTemplates[TemplateName].ServerInfos[ProjectTestData.TestKey].AllowToolsList!);
    }

    [Fact]
    public void RedundantFileNameCruder_OfTemplate_ListsTemplateNames()
    {
        // Arrange
        _parameters.ProjectModelTemplates[TemplateName].RedundantFileNames.Add("Only.cs");

        // Act
        var sut = new RedundantFileNameCruder(_parametersManager.Object, TemplateName, EProjectRecordKind.Template);

        // Assert
        Assert.Equal(3, sut.Count);
        Assert.Contains("Only.cs", sut.GetKeys());
    }

    private ProjectTemplateCruder CreateSut()
    {
        return ProjectTemplateCruder.Create(new Mock<IApplication>().Object, new Mock<IServiceProvider>().Object,
            new Mock<ILogger>().Object, new Mock<IHttpClientFactory>().Object, _parametersManager.Object);
    }
}
