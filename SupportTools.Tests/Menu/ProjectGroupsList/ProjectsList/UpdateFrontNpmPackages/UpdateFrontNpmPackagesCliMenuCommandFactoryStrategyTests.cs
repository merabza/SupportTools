using System;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using AppCliTools.CliMenu;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibParameters;
using SupportTools.Menu;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.UpdateFrontNpmPackages;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.Menu.ProjectGroupsList.ProjectsList.UpdateFrontNpmPackages;

[Collection(ConsoleCaptureCollection.Name)]
public sealed class UpdateFrontNpmPackagesCliMenuCommandFactoryStrategyTests : IDisposable
{
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly TextWriter _originalConsoleOutput;

    public UpdateFrontNpmPackagesCliMenuCommandFactoryStrategyTests()
    {
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
    }

    //the command works on the project that is current in the menu
    [Fact]
    public async Task CreateMenuCommand_WhenCalled_CreatesTheCommandForTheCurrentProject()
    {
        // Arrange
        var parametersManager = new Mock<IParametersManager>();
        parametersManager.SetupGet(x => x.Parameters).Returns(new SupportToolsParameters());
        var sut = new UpdateFrontNpmPackagesCliMenuCommandFactoryStrategy(
            new Mock<ILogger<UpdateFrontNpmPackagesCliMenuCommandFactoryStrategy>>().Object,
            new Mock<IHttpClientFactory>().Object, new SupportToolsMenuParameters { ProjectName = "App" },
            parametersManager.Object);

        // Act
        CliMenuCommand result = sut.CreateMenuCommand();
        await result.Run();

        // Assert
        Assert.IsType<UpdateFrontNpmPackagesCliMenuCommand>(result);
        Assert.Equal("Update Front Npm Packages", result.Name);
        Assert.Contains("Project App does not exist", _consoleOutput.ToString(), StringComparison.Ordinal);
    }
}
