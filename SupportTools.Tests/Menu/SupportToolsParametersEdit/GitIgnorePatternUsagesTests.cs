using System.Threading.Tasks;
using AppCliTools.CliParametersEdit;
using LibGitData.Models;
using Microsoft.Extensions.DependencyInjection;
using SupportTools.Menu.SupportToolsParametersEdit;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Menu.SupportToolsParametersEdit;

public sealed class GitIgnorePatternUsagesTests
{
    private const string PatternName = "CSharp";

    private readonly SupportToolsParameters _parameters = new()
    {
        GitIgnorePatterns = { PatternName, "React" },
        Gits =
        {
            ["SystemTools"] = new GitDataModel { GitIgnorePatternName = PatternName },
            ["Front"] = new GitDataModel { GitIgnorePatternName = "React" },
            ["AppCliTools"] = new GitDataModel { GitIgnorePatternName = PatternName },
            ["Old"] = new GitDataModel { GitIgnorePatternName = "csharp" }
        }
    };

    [Fact]
    public void Find_ListsTheGitsInNameOrder()
    {
        // Act & Assert
        Assert.Equal([
            new ItemUsage("Support Tools Parameters Editor/Gits/AppCliTools",
                "Support Tools Parameters Editor/Gits/AppCliTools"),
            new ItemUsage("Support Tools Parameters Editor/Gits/SystemTools",
                "Support Tools Parameters Editor/Gits/SystemTools")
        ], GitIgnorePatternUsages.Find(_parameters, PatternName));
    }

    [Fact]
    public async Task Find_MenuLinkLeadsToTheGitMenuThatShowsThePattern()
    {
        // Arrange
        // ReSharper disable once using
        await using ServiceProvider serviceProvider = UsageMenuLinks.CreateServiceProvider(_parameters);

        // Act
        ItemUsage usage = GitIgnorePatternUsages.Find(_parameters, PatternName)[0];

        // Assert
        Assert.StartsWith(PatternName,
            await UsageMenuLinks.GetMenuItemStatus(serviceProvider, usage.MenuLink, "Git Ignore Pattern Name"));
    }
}
