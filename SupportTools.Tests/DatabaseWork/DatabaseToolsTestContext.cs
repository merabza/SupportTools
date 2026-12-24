using System;
using System.Collections.Generic;
using System.Net.Http;
using LibDatabaseWork.ToolCommands.CreateDevDatabaseByMigration;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibDatabaseParameters;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.Tests.DatabaseWork;

//a project with everything the database tools need, on made-up servers that nothing connects to. The tests take away
//what they check. The logger keeps the formatted errors
internal sealed class DatabaseToolsTestContext : ILogger
{
    public const string ProjectName = "App";
    public const string AgentConnectionName = "Agent";
    public const string DevConnectionName = "DevSql";
    public const string ProdCopyConnectionName = "ProdCopySql";

    public DatabaseToolsTestContext()
    {
        Parameters.DatabaseServerConnections[AgentConnectionName] =
            new DatabaseServerConnectionData { DatabaseServerProvider = EDatabaseProvider.WebAgent };
        Parameters.DatabaseServerConnections[DevConnectionName] = NewSqlServer("dev-server");
        Parameters.DatabaseServerConnections[ProdCopyConnectionName] = NewSqlServer("prod-copy-server");
        SetProject();
    }

    public SupportToolsParameters Parameters { get; } = new();
    public List<string> Errors { get; } = [];
    public List<string> Information { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull
    {
        return null;
    }

    public bool IsEnabled(LogLevel logLevel)
    {
        return true;
    }

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        (logLevel == LogLevel.Error ? Errors : Information).Add(formatter(state, exception));
    }

    public void SetProject(string? startupProject = "Start.csproj", string? migrationProject = "Db.csproj",
        string? dbContextName = "AppDbContext", bool hasDev = true, bool hasProdCopy = true,
        string? devDatabaseName = "AppDev", string devConnectionName = DevConnectionName,
        string prodCopyConnectionName = ProdCopyConnectionName, string? pairsFileName = "Pairs.json",
        int devTimeOut = 100, int prodCopyTimeOut = 200)
    {
        Parameters.Projects[ProjectName] = new ProjectModel
        {
            MigrationStartupProjectFilePath = startupProject,
            MigrationProjectFilePath = migrationProject,
            DbContextName = dbContextName,
            DevDatabaseParameters =
                hasDev
                    ? new DatabaseParameters
                    {
                        DbConnectionName = devConnectionName,
                        DatabaseName = devDatabaseName,
                        CommandTimeOut = devTimeOut
                    }
                    : null,
            ProdCopyDatabaseParameters =
                hasProdCopy
                    ? new DatabaseParameters
                    {
                        DbConnectionName = prodCopyConnectionName,
                        DatabaseName = "AppProdCopy",
                        CommandTimeOut = prodCopyTimeOut
                    }
                    : null,
            PairedDbObjectsResultFileName = pairsFileName,
            DataSeederRulesByTableStartupProjectFilePath = "Rules.csproj",
            OldDataConvertorForDataSeeder = "Convertor.csproj"
        };
    }

    public DatabaseMigrationParameters? CreateMigrationParameters(string projectName = ProjectName)
    {
        return DatabaseMigrationParameters.Create("SupportTools", this, Mock.Of<IHttpClientFactory>(), Parameters,
            projectName);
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
}
