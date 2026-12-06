using System;
using System.Net.Http;
using AppCliTools.CliMenu;
using AppCliTools.CliParameters.CliMenuCommands;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;
using SupportTools.Cruders;
using SystemTools.SystemToolsShared;

namespace SupportTools.Menu.ProjectTemplates;

// ReSharper disable once ClassNeverInstantiated.Global
public sealed class ProjectTemplatesCliMenuCommandFactoryStrategy : IMenuCommandFactoryStrategy
{
    private readonly IApplication _application;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ProjectTemplatesCliMenuCommandFactoryStrategy> _logger;
    private readonly IParametersManager _parametersManager;
    private readonly IServiceProvider _serviceProvider;

    // ReSharper disable once ConvertToPrimaryConstructor
    public ProjectTemplatesCliMenuCommandFactoryStrategy(IApplication application, IServiceProvider serviceProvider,
        ILogger<ProjectTemplatesCliMenuCommandFactoryStrategy> logger, IHttpClientFactory httpClientFactory,
        IParametersManager parametersManager)
    {
        _application = application;
        _serviceProvider = serviceProvider;
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _parametersManager = parametersManager;
    }

    //"Project Templates": New Project Template და არსებული შაბლონების სია
    public CliMenuCommand CreateMenuCommand()
    {
        return new CruderListCliMenuCommand(ProjectTemplateCruder.Create(_application, _serviceProvider, _logger,
            _httpClientFactory, _parametersManager));
    }
}
