using System;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using Microsoft.Extensions.DependencyInjection;
using SupportTools.DependencyInjection;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Menu.SupportToolsParametersEdit;

//follows a menu link the way CliAppLoop.GoToMenu does, through the real menus of AddServices
internal static class UsageMenuLinks
{
    public static ServiceProvider CreateServiceProvider(SupportToolsParameters parameters)
    {
        var services = new ServiceCollection();
        services.AddServices("SupportToolsTests", parameters, @"D:\Fake\SupportTools.json");
        return services.BuildServiceProvider();
    }

    public static async Task<CliMenuSet> GetMenu(IServiceProvider serviceProvider, string menuLink)
    {
        CliMenuSet? menu = await new SupportToolsMenuBuilder(serviceProvider).BuildMainMenu();
        foreach (string linkItemName in menuLink.Split('/'))
        {
            CliMenuItem? linkItem = menu?.GetLastMenuItemWithName(linkItemName);
            Assert.True(linkItem is not null, $"{linkItemName} of the menu link {menuLink} not found");
            menu = linkItem.CliMenuCommand.GetSubMenu();
        }

        Assert.NotNull(menu);
        return menu;
    }

    public static async Task<string?> GetMenuItemStatus(IServiceProvider serviceProvider, string menuLink,
        string menuItemName)
    {
        CliMenuSet menu = await GetMenu(serviceProvider, menuLink);
        CliMenuItem? menuItem = menu.GetMenuItemWithName(menuItemName);
        Assert.True(menuItem is not null, $"{menuItemName} not found in the menu of {menuLink}");
        menuItem.CliMenuCommand.CountStatus();
        return menuItem.CliMenuCommand.StatusString;
    }
}
