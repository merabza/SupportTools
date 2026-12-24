using System;
using System.IO;
using LibDatabaseWork;
using LibDatabaseWork.ToolCommands.CorrectNewDatabase;
using LibDatabaseWork.ToolCommands.CreateDevDatabaseByMigration;
using LibDatabaseWork.ToolCommands.PairProdCopyAndDevDbObjects;
using LibDatabaseWork.ToolCommands.TransferProdCopyToDevByPairs;
using ParametersManagement.LibDatabaseParameters;
using ParametersManagement.LibParameters;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;
using Xunit;

namespace SupportTools.Tests.DatabaseWork;

//what the Create methods of the database tools' parameters refuse, and with which message
[Collection(ConsoleCaptureCollection.Name)]
public sealed class DatabaseToolParametersTests : IDisposable
{
    private const string NoProject = "Project with name Missing not found";
    private const string NoProdCopy = "Project with name App does not contains ProdCopyDatabaseParameters";
    private const string NoDev = "Project with name App does not contains DevDatabaseParameters";
    private const string NoPairs = "Project with name App does not contains PairedDbObjectsResultFileName";
    private const string BadProdCopy = "could not Create ProdCopy Connection String for Project with name App";
    private const string BadDev = "could not Create Dev Connection String for Project with name App";
    private readonly StringWriter _consoleOutput = new();
    private readonly DatabaseToolsTestContext _context = new();
    private readonly TextWriter _originalOut = Console.Out;

    public DatabaseToolParametersTests()
    {
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalOut);
        _consoleOutput.Dispose();
    }

    [Fact]
    public void Migration_WhenTheProjectIsComplete_TakesItsValues()
    {
        // Act
        DatabaseMigrationParameters? result = _context.CreateMigrationParameters();

        // Assert
        Assert.NotNull(result);
        Assert.Equal(("Start.csproj", "Db.csproj", "AppDbContext", "AppDev"),
            (result.MigrationStartupProjectFilePath, result.MigrationProjectFileName, result.DbContextName,
                result.DatabaseName));
        Assert.NotNull(result.DatabaseManager);
        Assert.Contains("Data Source=dev-server;Initial Catalog=AppDev", result.EfConnectionString,
            StringComparison.Ordinal);
        Assert.True(result.CheckBeforeSave());
        Assert.Empty(_context.Errors);
    }

    [Theory]
    [InlineData("startup", "Project with name App does not contains MigrationStartupProjectFilePath")]
    [InlineData("migration", "Project with name App does not contains MigrationProjectFilePath")]
    [InlineData("context", "Project with name App does not contains DbContextName")]
    [InlineData("dev", "DevDatabaseParameters is not specified for Project App")]
    [InlineData("database", "DatabaseName is not specified for Project App")]
    [InlineData("direct", "Direct connection to the Dev database is not found for Project App")]
    public void Migration_WhenSomethingIsMissing_ReturnsNullAndNamesIt(string missing, string expectedError)
    {
        // Arrange
        _context.SetProject(missing == "startup" ? null : "Start.csproj", missing == "migration" ? null : "Db.csproj",
            missing == "context" ? null : "AppDbContext", missing != "dev",
            devDatabaseName: missing == "database" ? " " : "AppDev",
            devConnectionName: missing == "direct"
                ? DatabaseToolsTestContext.AgentConnectionName
                : DatabaseToolsTestContext.DevConnectionName);

        // Act
        DatabaseMigrationParameters? result = _context.CreateMigrationParameters();

        // Assert
        Assert.Null(result);
        Assert.Equal([expectedError], _context.Errors);
    }

    [Fact]
    public void Migration_WhenTheProjectIsNotFound_ReturnsNull()
    {
        // Act
        DatabaseMigrationParameters? result = _context.CreateMigrationParameters("Missing");

        // Assert
        Assert.Null(result);
        Assert.Equal([NoProject], _context.Errors);
    }

    //the direct connection is there, but the agent of Dev Database Parameters names no API client
    [Fact]
    public void Migration_WhenTheDatabaseManagerIsNotCreated_ReturnsNull()
    {
        // Arrange
        _context.SetProject(devConnectionName: DatabaseToolsTestContext.AgentConnectionName);
        _context.Parameters.Projects[DatabaseToolsTestContext.ProjectName].DevDatabaseDirectConnectionName =
            DatabaseToolsTestContext.DevConnectionName;

        // Act
        DatabaseMigrationParameters? result = _context.CreateMigrationParameters();

        // Assert
        Assert.Null(result);
        Assert.Equal(2, _context.Errors.Count);
        Assert.False(string.IsNullOrWhiteSpace(_context.Errors[1]));
    }

    [Theory]
    [InlineData("Missing", true, false, NoProject)]
    [InlineData("App", false, false, "Project with name App does not contains DevDatabaseConnectionParameters")]
    [InlineData("App", true, true, "could not Created Connection String form Project with name App")]
    public void CorrectNewDb_WhenSomethingIsMissing_ReturnsNullAndNamesIt(string projectName, bool hasDev,
        bool onlyAgent, string expectedError)
    {
        // Arrange
        _context.SetProject(hasDev: hasDev,
            devConnectionName: onlyAgent
                ? DatabaseToolsTestContext.AgentConnectionName
                : DatabaseToolsTestContext.DevConnectionName);

        // Act
        var result = CorrectNewDbParameters.Create(_context, _context.Parameters, projectName);

        // Assert
        Assert.Null(result);
        Assert.Equal([expectedError], _context.Errors);
    }

    [Fact]
    public void CorrectNewDb_CanBeSaved()
    {
        // Act
        var result = CorrectNewDbParameters.Create(_context, _context.Parameters, DatabaseToolsTestContext.ProjectName);

        // Assert
        Assert.NotNull(result);
        Assert.True(result.CheckBeforeSave());
    }

    [Theory]
    [InlineData(false, "Missing", "", NoProject)]
    [InlineData(false, "App", "prodCopy", NoProdCopy)]
    [InlineData(false, "App", "dev", NoDev)]
    [InlineData(false, "App", "pairs", NoPairs)]
    [InlineData(false, "App", "prodCopyDirect", BadProdCopy)]
    [InlineData(false, "App", "devDirect", BadDev)]
    [InlineData(true, "Missing", "", NoProject)]
    [InlineData(true, "App", "prodCopy", NoProdCopy)]
    [InlineData(true, "App", "dev", NoDev)]
    [InlineData(true, "App", "pairs", NoPairs)]
    [InlineData(true, "App", "prodCopyDirect", BadProdCopy)]
    [InlineData(true, "App", "devDirect", BadDev)]
    public void PairTools_WhenSomethingIsMissing_ReturnNullAndNameIt(bool transfer, string projectName, string missing,
        string expectedError)
    {
        // Arrange
        TakeAway(missing);

        // Act
        IParameters? result = transfer
            ? TransferProdCopyToDevByPairsParameters.Create(_context, _context.Parameters, projectName)
            : PairDbObjectsParameters.Create(_context, _context.Parameters, projectName);

        // Assert
        Assert.Null(result);
        Assert.Equal([expectedError], _context.Errors);
    }

    //the longer of the two timeouts
    [Theory]
    [InlineData(100, 200)]
    [InlineData(200, 100)]
    public void PairTools_WhenTheProjectIsComplete_TakeItsValues(int devTimeOut, int prodCopyTimeOut)
    {
        // Arrange
        _context.SetProject(devTimeOut: devTimeOut, prodCopyTimeOut: prodCopyTimeOut);

        // Act
        var pair = PairDbObjectsParameters.Create(_context, _context.Parameters, DatabaseToolsTestContext.ProjectName);
        var transfer = TransferProdCopyToDevByPairsParameters.Create(_context, _context.Parameters,
            DatabaseToolsTestContext.ProjectName);

        // Assert
        Assert.NotNull(pair);
        Assert.NotNull(transfer);
        Assert.Equal((200, "Pairs.json"), (pair.CommandTimeOut, pair.ResultFileName));
        Assert.Equal((200, "Pairs.json", "Rules.csproj", "Convertor.csproj"),
            (transfer.CommandTimeOut, transfer.PairedDbObjectsResultFileName,
                transfer.DataSeederRulesByTableStartupProjectFilePath, transfer.OldDataConvertorForDataSeeder));
        Assert.True(pair.CheckBeforeSave());
        Assert.True(transfer.CheckBeforeSave());
    }

    [Theory]
    [InlineData("prodCopy", "Project does not contain ProdCopyDatabaseParameters")]
    [InlineData("dev", "Project does not contain DevDatabaseParameters")]
    [InlineData("prodCopyDirect", "Could not create ProdCopy connection string")]
    [InlineData("devDirect", "Could not create Dev connection string")]
    public void Resolver_WhenSomethingIsMissing_ReturnsNullAndNamesIt(string missing, string expectedError)
    {
        // Arrange
        TakeAway(missing);

        // Act
        var result = PairedDbObjectsConnectionResolver.Create(_context.Parameters,
            _context.Parameters.Projects[DatabaseToolsTestContext.ProjectName], _context);

        // Assert
        Assert.Null(result);
        Assert.Equal([expectedError], _context.Errors);
        Assert.Contains(expectedError, _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    //the message names the project parameter as the menu shows it
    [Theory]
    [InlineData("devDirect", "Dev Database Direct Connection Name")]
    [InlineData("prodCopyDirect", "Prod Copy Database Direct Connection Name")]
    public void PairTools_WhenOnlyAWebAgentIsGiven_NameTheParameterToFill(string missing, string parameterName)
    {
        // Arrange
        TakeAway(missing);

        // Act
        PairDbObjectsParameters.Create(_context, _context.Parameters, DatabaseToolsTestContext.ProjectName);

        // Assert
        Assert.Contains(
            $"Database Server Connection Agent works through a WebAgent, but this tool needs a direct connection to the database: choose one in the project parameter \"{parameterName}\"",
            _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("dev", "DevDatabaseParameters is not specified")]
    [InlineData("devDirect", "works through a WebAgent")]
    public void GetForDev_WhenThereIsNoDirectConnection_ReturnsNothingAndSaysWhy(string missing, string expectedError)
    {
        // Arrange
        TakeAway(missing);
        ProjectModel project = _context.Parameters.Projects[DatabaseToolsTestContext.ProjectName];

        // Act
        (EDatabaseProvider?, string?, int) result = DatabaseDirectConnection.GetForDev(project,
            new DatabaseServerConnections(_context.Parameters.DatabaseServerConnections));

        // Assert
        Assert.Equal((null, null, -1), result);
        Assert.Contains(expectedError, _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    private void TakeAway(string missing)
    {
        _context.SetProject(hasDev: missing != "dev", hasProdCopy: missing != "prodCopy",
            pairsFileName: missing == "pairs" ? " " : "Pairs.json",
            devConnectionName: missing == "devDirect"
                ? DatabaseToolsTestContext.AgentConnectionName
                : DatabaseToolsTestContext.DevConnectionName,
            prodCopyConnectionName: missing == "prodCopyDirect"
                ? DatabaseToolsTestContext.AgentConnectionName
                : DatabaseToolsTestContext.ProdCopyConnectionName);
    }
}
