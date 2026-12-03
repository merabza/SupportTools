using System.Threading.Tasks;
using AppCliTools.CliParametersEdit;
using Microsoft.Extensions.DependencyInjection;
using SupportTools.Menu.SupportToolsParametersEdit;
using SupportToolsData;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Menu.SupportToolsParametersEdit;

public sealed class ReactAppTemplateUsagesTests
{
    private const string ReactTemplateName = "redux-typescript";

    private readonly SupportToolsParameters _parameters = new()
    {
        AppProjectCreatorAllParameters = new AppProjectCreatorAllParameters
        {
            Templates =
            {
                ["Web"] = UsesTemplate(true),
                ["Console"] = new TemplateModel { ReactTemplateName = "Other" },
                ["Api"] = UsesTemplate(false)
            }
        }
    };

    //the templates are in name order in the Project Creator menu; React Template Name shows only with Use React
    [Fact]
    public void Find_ListsTheTemplatesInNameOrderAndMarksTheOnesWithoutUseReact()
    {
        // Act & Assert
        Assert.Equal([
            new ItemUsage("Project Creator/Api (Use React is off)", "Project Creator/Api"),
            new ItemUsage("Project Creator/Web", "Project Creator/Web")
        ], ReactAppTemplateUsages.Find(_parameters, ReactTemplateName));
    }

    [Fact]
    public void Find_WithoutProjectCreatorParameters_ReturnsNothing()
    {
        // Act & Assert
        Assert.Empty(ReactAppTemplateUsages.Find(new SupportToolsParameters(), ReactTemplateName));
    }

    [Fact]
    public async Task Find_MenuLinkLeadsToTheTemplateMenuThatShowsTheReactTemplate()
    {
        // Arrange
        // ReSharper disable once using
        await using ServiceProvider serviceProvider = UsageMenuLinks.CreateServiceProvider(_parameters);

        // Act
        ItemUsage usage = ReactAppTemplateUsages.Find(_parameters, ReactTemplateName)[1];

        // Assert
        Assert.StartsWith(ReactTemplateName,
            await UsageMenuLinks.GetMenuItemStatus(serviceProvider, usage.MenuLink, "React Template Name"));
        Assert.Equal(bool.FalseString,
            await UsageMenuLinks.GetMenuItemStatus(serviceProvider, "Project Creator/Api", "Use React"));
    }

    private static TemplateModel UsesTemplate(bool useReact)
    {
        return new TemplateModel
        {
            SupportProjectType = ESupportProjectType.Api, UseReact = useReact, ReactTemplateName = ReactTemplateName
        };
    }
}
