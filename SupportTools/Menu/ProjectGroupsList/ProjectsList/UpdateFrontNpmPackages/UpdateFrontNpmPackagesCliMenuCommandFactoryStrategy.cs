using System.Net.Http;
using AppCliTools.CliMenu;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;

namespace SupportTools.Menu.ProjectGroupsList.ProjectsList.UpdateFrontNpmPackages;

// ReSharper disable once ClassNeverInstantiated.Global
public class UpdateFrontNpmPackagesCliMenuCommandFactoryStrategy(
    ILogger<UpdateFrontNpmPackagesCliMenuCommandFactoryStrategy> logger,
    IHttpClientFactory httpClientFactory,
    SupportToolsMenuParameters menuParameters,
    IParametersManager parametersManager) : IMenuCommandFactoryStrategy
{
    public CliMenuCommand CreateMenuCommand()
    {
        return new UpdateFrontNpmPackagesCliMenuCommand(logger, httpClientFactory, parametersManager,
            menuParameters.ProjectName);
    }
}
