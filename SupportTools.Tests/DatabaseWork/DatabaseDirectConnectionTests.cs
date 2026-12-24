using LibDatabaseWork.ToolCommands.CorrectNewDatabase;
using LibDatabaseWork.ToolCommands.CreateDevDatabaseByMigration;
using LibDatabaseWork.ToolCommands.PairProdCopyAndDevDbObjects;
using LibDatabaseWork.ToolCommands.TransferProdCopyToDevByPairs;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;
using ParametersManagement.LibDatabaseParameters;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;
using Xunit;

namespace SupportTools.Tests.DatabaseWork;

//the tools that connect to the Dev and ProdCopy databases themselves take the direct connection names, or the connections
//of DevDatabaseParameters and ProdCopyDatabaseParameters when they are empty
[Collection(ConsoleCaptureCollection.Name)]
public sealed class DatabaseDirectConnectionTests
{
    private const string ProjectName = "App";
    private const string WebAgentConnectionName = "DevWa";
    private const string DirectConnectionName = "DevSql";
    private const string OtherConnectionName = "OtherSql";
    private readonly SupportToolsParameters _parameters = new();

    public DatabaseDirectConnectionTests()
    {
        _parameters.DatabaseServerConnections[WebAgentConnectionName] = new DatabaseServerConnectionData
        {
            DatabaseServerProvider = EDatabaseProvider.WebAgent, DbWebAgentName = "Agent"
        };
        _parameters.DatabaseServerConnections[DirectConnectionName] = NewSqlServer("direct-server");
        _parameters.DatabaseServerConnections[OtherConnectionName] = NewSqlServer("other-server");
    }

    [Theory]
    [InlineData(WebAgentConnectionName, DirectConnectionName, "direct-server")]
    [InlineData(OtherConnectionName, DirectConnectionName, "direct-server")]
    [InlineData(OtherConnectionName, null, "other-server")]
    [InlineData(OtherConnectionName, " ", "other-server")]
    public void CorrectNewDb_UsesTheDirectConnectionOrTheOneOfDev(string devConnectionName,
        string? directConnectionName, string expectedServer)
    {
        // Arrange
        AddProject(devConnectionName, directConnectionName);

        // Act
        var result = CorrectNewDbParameters.Create(NullLogger.Instance, _parameters, ProjectName);

        // Assert
        Assert.NotNull(result);
        Assert.Equal(EDatabaseProvider.SqlServer, result.DataProvider);
        Assert.Equal(120, result.CommandTimeOut);
        AssertDevConnection(expectedServer, result.ConnectionString);
    }

    //no exception and no parameters: neither without a direct connection nor with one that is a WebAgent too
    [Theory]
    [InlineData(null)]
    [InlineData(WebAgentConnectionName)]
    public void CorrectNewDb_WhenOnlyAWebAgentIsGiven_ReturnsNull(string? directConnectionName)
    {
        // Arrange
        AddProject(WebAgentConnectionName, directConnectionName);

        // Act
        var result = CorrectNewDbParameters.Create(NullLogger.Instance, _parameters, ProjectName);

        // Assert
        Assert.Null(result);
    }

    [Theory]
    [InlineData(WebAgentConnectionName, DirectConnectionName, "direct-server")]
    [InlineData(OtherConnectionName, null, "other-server")]
    public void PairTools_UseTheDirectConnections(string prodCopyConnectionName, string? prodCopyDirectConnectionName,
        string expectedProdCopyServer)
    {
        // Arrange
        AddProject(WebAgentConnectionName, DirectConnectionName, prodCopyConnectionName, prodCopyDirectConnectionName);

        // Act
        var pair = PairDbObjectsParameters.Create(NullLogger.Instance, _parameters, ProjectName);
        var resolver = PairedDbObjectsConnectionResolver.Create(_parameters, _parameters.Projects[ProjectName],
            NullLogger.Instance);
        var transfer = TransferProdCopyToDevByPairsParameters.Create(NullLogger.Instance, _parameters, ProjectName);

        // Assert
        Assert.NotNull(pair);
        Assert.NotNull(resolver);
        Assert.NotNull(transfer);
        AssertDevConnection("direct-server", pair.DevConnectionString);
        AssertDevConnection("direct-server", resolver.DevConnectionString);
        AssertDevConnection("direct-server", transfer.DevConnectionString);
        AssertConnection(expectedProdCopyServer, "AppProdCopy", pair.ProdCopyConnectionString);
        AssertConnection(expectedProdCopyServer, "AppProdCopy", resolver.ProdCopyConnectionString);
        AssertConnection(expectedProdCopyServer, "AppProdCopy", transfer.ProdCopyConnectionString);
    }

    //the tools stop without an exception
    [Fact]
    public void PairTools_WhenProdCopyHasOnlyAWebAgent_ReturnNull()
    {
        // Arrange
        AddProject(OtherConnectionName, null, WebAgentConnectionName);

        // Act
        var pair = PairDbObjectsParameters.Create(NullLogger.Instance, _parameters, ProjectName);
        var resolver = PairedDbObjectsConnectionResolver.Create(_parameters, _parameters.Projects[ProjectName],
            NullLogger.Instance);
        var transfer = TransferProdCopyToDevByPairsParameters.Create(NullLogger.Instance, _parameters, ProjectName);

        // Assert
        Assert.Null(pair);
        Assert.Null(resolver);
        Assert.Null(transfer);
    }

    [Theory]
    [InlineData(WebAgentConnectionName, DirectConnectionName, "direct-server")]
    [InlineData(OtherConnectionName, null, "other-server")]
    public void Ef_GetsTheDirectConnectionOrTheOneOfDev(string devConnectionName, string? directConnectionName,
        string expectedServer)
    {
        // Arrange
        AddProject(devConnectionName, directConnectionName);

        // Act
        bool result = TryGetEfConnectionString(out string? connectionString);

        // Assert
        Assert.True(result);
        Assert.NotNull(connectionString);
        AssertDevConnection(expectedServer, connectionString);
    }

    //dotnet ef must not drop a database that SupportTools does not know
    [Fact]
    public void Ef_WhenOnlyAWebAgentIsGiven_Fails()
    {
        // Arrange
        AddProject(WebAgentConnectionName, null);

        // Act
        bool result = TryGetEfConnectionString(out string? connectionString);

        // Assert
        Assert.False(result);
        Assert.Null(connectionString);
    }

    //only the SQL Server factory reads the variable, so another project keeps its own settings
    [Fact]
    public void Ef_WhenTheDatabaseIsNotSqlServer_GetsNoConnectionString()
    {
        // Arrange
        _parameters.DatabaseServerConnections["Maria"] = new DatabaseServerConnectionData
        {
            DatabaseServerProvider = EDatabaseProvider.MariaDb,
            ServerAddress = "maria-server",
            ServerUser = "user",
            ServerPass = "fake"
        };
        AddProject("Maria", null);

        // Act
        bool result = TryGetEfConnectionString(out string? connectionString);

        // Assert
        Assert.True(result);
        Assert.Null(connectionString);
    }

    private bool TryGetEfConnectionString(out string? connectionString)
    {
        return DatabaseMigrationParameters.TryGetEfConnectionString(_parameters.Projects[ProjectName],
            new DatabaseServerConnections(_parameters.DatabaseServerConnections), out connectionString);
    }

    private static void AssertDevConnection(string expectedServer, string connectionString)
    {
        AssertConnection(expectedServer, "AppDev", connectionString);
    }

    //the database is always the one of the database parameters
    private static void AssertConnection(string expectedServer, string expectedDatabase, string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        Assert.Equal((expectedServer, expectedDatabase), (builder.DataSource, builder.InitialCatalog));
    }

    private static DatabaseServerConnectionData NewSqlServer(string serverAddress)
    {
        return new DatabaseServerConnectionData
        {
            DatabaseServerProvider = EDatabaseProvider.SqlServer,
            ServerAddress = serverAddress,
            WindowsNtIntegratedSecurity = true
        };
    }

    private void AddProject(string devConnectionName, string? directConnectionName,
        string prodCopyConnectionName = OtherConnectionName, string? prodCopyDirectConnectionName = null)
    {
        _parameters.Projects[ProjectName] = new ProjectModel
        {
            DevDatabaseParameters =
                new DatabaseParameters
                {
                    DbConnectionName = devConnectionName, DatabaseName = "AppDev", CommandTimeOut = 120
                },
            DevDatabaseDirectConnectionName = directConnectionName,
            ProdCopyDatabaseParameters =
                new DatabaseParameters { DbConnectionName = prodCopyConnectionName, DatabaseName = "AppProdCopy" },
            ProdCopyDatabaseDirectConnectionName = prodCopyDirectConnectionName,
            PairedDbObjectsResultFileName = @"D:\Fake\PairedDbObjects.json"
        };
    }
}
