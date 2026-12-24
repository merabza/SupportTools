using System;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using LibDatabaseWork.ToolCommands.RecreateDevDatabase;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ParametersManagement.LibParameters;
using SupportToolsData;
using SystemTools.SystemToolsShared;
using Xunit;

namespace SupportTools.Tests.DatabaseWork;

[Collection(ConsoleCaptureCollection.Name)]
public sealed class DatabaseReCreatorMigrationToolCommandFactoryStrategyTests : IDisposable
{
    private readonly StringWriter _consoleOutput = new();
    private readonly DatabaseToolsTestContext _context = new();
    private readonly TextWriter _originalOut = Console.Out;

    private readonly DatabaseReCreatorMigrationToolCommandFactoryStrategy _sut = new(Mock.Of<IApplication>(),
        NullLogger<DatabaseReCreatorMigrationToolCommandFactoryStrategy>.Instance, Mock.Of<IHttpClientFactory>());

    public DatabaseReCreatorMigrationToolCommandFactoryStrategyTests()
    {
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalOut);
        _consoleOutput.Dispose();
    }

    [Fact]
    public void ToolCommandName_IsTheNameOfTheTool()
    {
        // Assert
        Assert.Equal(nameof(EProjectTools.RecreateDevDatabase), _sut.ToolCommandName);
    }

    [Fact]
    public async Task CreateToolCommand_WhenTheProjectIsComplete_CreatesTheCommand()
    {
        // Act
        IToolCommand? result = await CreateToolCommand();

        // Assert
        Assert.IsType<DatabaseReCreatorMigrationToolCommand>(result);
        Assert.Empty(_consoleOutput.ToString());
    }

    //the reason is written once, although two parts of the tool need the direct connection
    [Fact]
    public async Task CreateToolCommand_WhenThereIsNoDirectConnection_ReturnsNullAndSaysItOnce()
    {
        // Arrange
        _context.SetProject(devConnectionName: DatabaseToolsTestContext.AgentConnectionName);

        // Act
        IToolCommand? result = await CreateToolCommand();

        // Assert
        Assert.Null(result);
        string output = _consoleOutput.ToString();
        Assert.Equal(2, output.Split("works through a WebAgent").Length);
        Assert.Contains("dmpForReCreator is null", output, StringComparison.Ordinal);
    }

    private ValueTask<IToolCommand?> CreateToolCommand()
    {
        var parametersManager = new Mock<IParametersManager>();
        parametersManager.Setup(x => x.Parameters).Returns(_context.Parameters);
        return _sut.CreateToolCommand(parametersManager.Object,
            new ProjectToolsFactoryStrategyParameters { ProjectName = DatabaseToolsTestContext.ProjectName },
            CancellationToken.None);
    }
}
