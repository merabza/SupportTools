using System.Threading.Tasks;
using AppCliTools.CliParametersEdit;
using Microsoft.Extensions.DependencyInjection;
using SupportTools.Menu.SupportToolsParametersEdit;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Menu.SupportToolsParametersEdit;

public sealed class RunTimeUsagesTests
{
    private const string RunTimeName = "linux-x64";

    private readonly SupportToolsParameters _parameters = new()
    {
        Servers =
        {
            ["riga"] = new ServerDataModel { Runtime = RunTimeName },
            ["PAZISI"] = new ServerDataModel { Runtime = "win-x64" },
            ["guria"] = new ServerDataModel { Runtime = RunTimeName },
            ["oslo"] = new ServerDataModel { Runtime = "Linux-X64" }
        }
    };

    [Fact]
    public void Find_ListsTheServersInNameOrder()
    {
        // Act & Assert
        Assert.Equal([
            new ItemUsage("Support Tools Parameters Editor/Servers/guria",
                "Support Tools Parameters Editor/Servers/guria"),
            new ItemUsage("Support Tools Parameters Editor/Servers/riga",
                "Support Tools Parameters Editor/Servers/riga")
        ], RunTimeUsages.Find(_parameters, RunTimeName));
    }

    [Fact]
    public async Task Find_MenuLinkLeadsToTheServerMenuThatShowsTheRunTime()
    {
        // Arrange
        // ReSharper disable once using
        await using ServiceProvider serviceProvider = UsageMenuLinks.CreateServiceProvider(_parameters);

        // Act
        ItemUsage usage = RunTimeUsages.Find(_parameters, RunTimeName)[0];

        // Assert
        Assert.StartsWith(RunTimeName,
            await UsageMenuLinks.GetMenuItemStatus(serviceProvider, usage.MenuLink, "Runtime"));
    }
}
