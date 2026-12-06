using System.Collections.Generic;
using Newtonsoft.Json;
using ParametersManagement.LibDatabaseParameters;
using SupportTools.Menu.ProjectTemplates;
using SupportTools.Tests.Registry.Mappers;
using SupportToolsData;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Menu.ProjectTemplates;

public sealed class ProjectTemplatePlaceholdersTests
{
    [Fact]
    public void Copy_WhenProjectHasEveryField_ReturnsEqualButSeparateProject()
    {
        // Arrange
        ProjectModel project = ProjectTestData.NewProject();

        // Act
        ProjectModel copy = ProjectTemplatePlaceholders.Copy(project);

        // Assert
        Assert.Equal(JsonConvert.SerializeObject(project), JsonConvert.SerializeObject(copy));
        Assert.NotSame(project.ServerInfos, copy.ServerInfos);
        Assert.NotSame(project.ServerInfos[ProjectTestData.ProdKey], copy.ServerInfos[ProjectTestData.ProdKey]);
        Assert.NotSame(project.DevDatabaseParameters, copy.DevDatabaseParameters);
        Assert.NotSame(project.GitProjectNames, copy.GitProjectNames);
    }

    [Fact]
    public void Copy_WhenCopyIsChanged_KeepsOriginalUnchanged()
    {
        // Arrange
        ProjectModel project = ProjectTestData.NewProject();
        ProjectModel copy = ProjectTemplatePlaceholders.Copy(project);

        // Act
        copy.GitProjectNames.Add("Other");
        copy.ServerInfos[ProjectTestData.ProdKey].AllowToolsList!.Clear();
        copy.AllowToolsList.Clear();

        // Assert
        Assert.Equal(["AppFake", "SystemTools"], project.GitProjectNames);
        Assert.Equal(2, project.ServerInfos[ProjectTestData.ProdKey].AllowToolsList!.Count);
        Assert.Equal([EProjectTools.RecreateDevDatabase, EProjectTools.GenerateApiRoutes], project.AllowToolsList);
    }

    [Fact]
    public void FindNames_WhenTemplateHasNone_ReturnsEmpty()
    {
        // Act
        List<string> names = ProjectTemplatePlaceholders.FindNames(ProjectTestData.NewProject());

        // Assert
        Assert.Empty(names);
    }

    //values, list items, nested objects and dictionary keys; each name once, in the order of first appearance, with case
    [Fact]
    public void FindNames_WhenTemplateHasPlaceholders_ReturnsEveryNameOnceInOrderOfFirstAppearance()
    {
        // Arrange
        var template = new ProjectModel
        {
            ProjectGroupName = "{Group}",
            ProjectFolderName = @"D:\1WorkDotnet\{ProjectName}",
            SolutionFileName = @"D:\1WorkDotnet\{ProjectName}\{ProjectName}\{ProjectName}.slnx",
            MainProjectName = "{ProjectName}{Suffix}",
            DevDatabaseParameters = new DatabaseParameters { DatabaseName = "{ProjectName}{DbSuffix}" },
            GitProjectNames = ["{ProjectName}", "{group}"],
            ServerInfos = { ["{Server}|Prod"] = new ServerInfoModel { ServerName = "{Server}" } }
        };

        // Act
        List<string> names = ProjectTemplatePlaceholders.FindNames(template);

        // Assert
        Assert.Equal(["Group", "ProjectName", "Suffix", "DbSuffix", "group", "Server"], names);
    }

    [Fact]
    public void FindNames_WhenNameIsOnlyInADictionaryKey_FindsIt()
    {
        // Arrange
        var template = new ProjectModel { Endpoints = { ["{Entity}Items"] = new EndpointModel() } };

        // Act
        List<string> names = ProjectTemplatePlaceholders.FindNames(template);

        // Assert
        Assert.Equal(["Entity"], names);
    }

    [Fact]
    public void FindNames_WhenBracesAreEmptyNestedOrUnclosed_IgnoresThem()
    {
        // Arrange
        var template = new ProjectModel
        {
            ProjectDescription = "{} {{Name}} {Unclosed and {Closed}", ProjectGroupName = "{Line\nBreak}"
        };

        // Act
        List<string> names = ProjectTemplatePlaceholders.FindNames(template);

        // Assert
        Assert.Equal(["Name", "Closed"], names);
    }

    [Fact]
    public void Apply_WhenValuesAreGiven_ReplacesValuesNestedValuesListItemsAndKeys()
    {
        // Arrange
        var withPlaceholders = new ProjectModel
        {
            ProjectType = EProjectType.IsService,
            ProjectFolderName = @"D:\1WorkDotnet\{ProjectName}",
            MainProjectName = "{ProjectName}",
            DevDatabaseParameters =
                new DatabaseParameters { DatabaseName = "{ProjectName}Dev", CommandTimeOut = 600 },
            GitProjectNames = ["{ProjectName}", "SystemTools"],
            Endpoints = { ["{ProjectName}Items"] = new EndpointModel { EndpointRoute = "{Route}" } },
            ServerInfos =
            {
                ["{Server}|Prod"] = new ServerInfoModel
                {
                    ServerName = "{Server}",
                    EnvironmentName = "Prod",
                    AllowToolsList = [EProjectServerTools.ProgramUpdater]
                }
            },
            AllowToolsList = [EProjectTools.GenerateApiRoutes]
        };
        Dictionary<string, string> values = new() { ["ProjectName"] = "AppNew", ["Server"] = "riga", ["Route"] = "x" };

        // Act
        ProjectTemplateApplyResult result = ProjectTemplatePlaceholders.Apply(withPlaceholders, values);

        // Assert
        Assert.Null(result.Error);
        var project = Assert.IsType<ProjectModel>(result.Project);
        Assert.Equal(EProjectType.IsService, project.ProjectType);
        Assert.Equal(@"D:\1WorkDotnet\AppNew", project.ProjectFolderName);
        Assert.Equal("AppNew", project.MainProjectName);
        Assert.Equal("AppNewDev", project.DevDatabaseParameters!.DatabaseName);
        Assert.Equal(600, project.DevDatabaseParameters.CommandTimeOut);
        Assert.Equal(["AppNew", "SystemTools"], project.GitProjectNames);
        Assert.Equal("x", Assert.Contains("AppNewItems", project.Endpoints).EndpointRoute);
        ServerInfoModel serverInfo = Assert.Contains("riga|Prod", project.ServerInfos);
        Assert.Equal("riga", serverInfo.ServerName);
        Assert.Equal([EProjectServerTools.ProgramUpdater], serverInfo.AllowToolsList);
        Assert.Equal([EProjectTools.GenerateApiRoutes], project.AllowToolsList);
        Assert.Equal("{ProjectName}", withPlaceholders.MainProjectName);
    }

    [Fact]
    public void Apply_WhenTemplateHasNoPlaceholders_ReturnsEqualProject()
    {
        // Arrange
        ProjectModel template = ProjectTestData.NewProject();

        // Act
        ProjectTemplateApplyResult result =
            ProjectTemplatePlaceholders.Apply(template, new Dictionary<string, string> { ["ProjectName"] = "X" });

        // Assert
        Assert.Equal(JsonConvert.SerializeObject(template), JsonConvert.SerializeObject(result.Project));
    }

    [Fact]
    public void Apply_WhenNameHasNoValue_KeepsPlaceholder()
    {
        // Arrange
        var template = new ProjectModel { MainProjectName = "{ProjectName}.{Unknown}" };

        // Act
        ProjectTemplateApplyResult result =
            ProjectTemplatePlaceholders.Apply(template, new Dictionary<string, string> { ["ProjectName"] = "App" });

        // Assert
        Assert.Equal("App.{Unknown}", result.Project!.MainProjectName);
    }

    [Fact]
    public void Apply_WhenValueHoldsBraces_DoesNotReplaceThemAgain()
    {
        // Arrange
        var template = new ProjectModel { MainProjectName = "{A}{B}" };

        // Act
        ProjectTemplateApplyResult result = ProjectTemplatePlaceholders.Apply(template,
            new Dictionary<string, string> { ["A"] = "{B}", ["B"] = "b" });

        // Assert
        Assert.Equal("{B}b", result.Project!.MainProjectName);
    }

    [Fact]
    public void Apply_WhenNamesDifferInCase_ReplacesOnlyTheExactName()
    {
        // Arrange
        var template = new ProjectModel { MainProjectName = "{ProjectName}-{projectname}" };

        // Act
        ProjectTemplateApplyResult result =
            ProjectTemplatePlaceholders.Apply(template, new Dictionary<string, string> { ["ProjectName"] = "App" });

        // Assert
        Assert.Equal("App-{projectname}", result.Project!.MainProjectName);
    }

    [Fact]
    public void Apply_WhenTwoKeysBecomeEqual_ReturnsErrorWithoutProject()
    {
        // Arrange
        var template = new ProjectModel
        {
            ServerInfos =
            {
                ["{Server}|Prod"] = new ServerInfoModel { ServerName = "{Server}", EnvironmentName = "Prod" },
                ["riga|Prod"] = new ServerInfoModel { ServerName = "riga", EnvironmentName = "Prod" }
            }
        };

        // Act
        ProjectTemplateApplyResult result =
            ProjectTemplatePlaceholders.Apply(template, new Dictionary<string, string> { ["Server"] = "riga" });

        // Assert
        Assert.Null(result.Project);
        Assert.Equal("ServerInfos.riga|Prod is repeated after the replacement", result.Error);
    }

    [Fact]
    public void Apply_WhenSeveralKeysBecomeEqual_JoinsTheErrors()
    {
        // Arrange
        var template = new ProjectModel
        {
            Endpoints = { ["{A}"] = new EndpointModel(), ["x"] = new EndpointModel() },
            RouteClasses = { ["{A}"] = new RouteClassModel(), ["x"] = new RouteClassModel() }
        };

        // Act
        ProjectTemplateApplyResult result =
            ProjectTemplatePlaceholders.Apply(template, new Dictionary<string, string> { ["A"] = "x" });

        // Assert
        Assert.Equal("Endpoints.x is repeated after the replacement; RouteClasses.x is repeated after the replacement",
            result.Error);
    }
}
