using System.Net.Http;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibApiClientParameters;
using ParametersManagement.LibDatabaseParameters;
using ParametersManagement.LibParameters;
using SupportToolsData.Models;
using SystemTools.SharedKernel;
using SystemTools.SystemToolsShared;
using ToolsManagement.DatabasesManagement;
using ToolsManagement.DatabasesManagement.Errors;

namespace LibDatabaseWork.ToolCommands.CreateDevDatabaseByMigration;

public sealed class DatabaseMigrationParameters : IParameters
{
    // ReSharper disable once ConvertToPrimaryConstructor
    private DatabaseMigrationParameters(string migrationStartupProjectFilePath, string migrationProjectFileName,
        string dbContextName, IDatabaseManager databaseManager, string databaseName, string? efConnectionString)
    {
        MigrationStartupProjectFilePath = migrationStartupProjectFilePath;
        MigrationProjectFileName = migrationProjectFileName;
        DbContextName = dbContextName;
        //SolutionFileNameWithMigrationProject = solutionFileNameWithMigrationProject;
        DatabaseManager = databaseManager;
        DatabaseName = databaseName;
        EfConnectionString = efConnectionString;
    }

    public string MigrationStartupProjectFilePath { get; set; }
    public string MigrationProjectFileName { get; set; }

    public string DbContextName { get; set; }

    //public string SolutionFileNameWithMigrationProject { get; }
    public IDatabaseManager DatabaseManager { get; }
    public string DatabaseName { get; }

    //dotnet ef-ისთვის გადასაცემი კავშირი. null ნიშნავს, რომ პროექტი თავის პარამეტრებს იყენებს
    public string? EfConnectionString { get; }

    public bool CheckBeforeSave()
    {
        return true;
    }

    public static DatabaseMigrationParameters? Create(string appName, ILogger logger,
        IHttpClientFactory httpClientFactory, SupportToolsParameters supportToolsParameters, string projectName)
    {
        ProjectModel? project = supportToolsParameters.GetProject(projectName);

        //პროექტების მიხედვით სწორი პროექტის ფაილის დადგენა მომავლისთვის გადავდე
        //GitProjects gitProjects = new GitProjects(supportToolsParameters.GitProjects);
        //GitProjectDataModel gitProject = gitProjects.GetGitProjectByKey(projectName);

        if (project is null)
        {
            logger.LogError("Project with name {ProjectName} not found", projectName);
            return null;
        }

        //var solutionFileNameWithMigrationProject = project.SolutionFileNameWithMigrationProject;
        //if (string.IsNullOrWhiteSpace(solutionFileNameWithMigrationProject))
        //    solutionFileNameWithMigrationProject = project.SolutionFileName;

        //if (solutionFileNameWithMigrationProject is null)
        //{
        //    logger.LogError(
        //        "Project with name {projectName} does not contains SolutionFileNameWithMigrationProject and SolutionFileName",
        //        projectName);
        //    return null;
        //}

        if (project.MigrationStartupProjectFilePath is null)
        {
            logger.LogError("Project with name {ProjectName} does not contains MigrationStartupProjectFilePath",
                projectName);
            return null;
        }

        if (project.MigrationProjectFilePath is null)
        {
            logger.LogError("Project with name {ProjectName} does not contains MigrationProjectFilePath", projectName);
            return null;
        }

        if (project.DbContextName is null)
        {
            logger.LogError("Project with name {ProjectName} does not contains DbContextName", projectName);
            return null;
        }

        DatabaseParameters? devDatabaseParameters = project.DevDatabaseParameters;

        if (devDatabaseParameters is null)
        {
            logger.LogError("DevDatabaseParameters is not specified for Project {ProjectName}", projectName);
            return null;
        }

        if (string.IsNullOrWhiteSpace(devDatabaseParameters.DatabaseName))
        {
            logger.LogError("DatabaseName is not specified for Project {ProjectName}", projectName);
            return null;
        }

        var databaseServerConnections = new DatabaseServerConnections(supportToolsParameters.DatabaseServerConnections);

        if (!TryGetEfConnectionString(project, databaseServerConnections, out string? efConnectionString))
        {
            logger.LogError("Direct connection to the Dev database is not found for Project {ProjectName}",
                projectName);
            return null;
        }

        var apiClients = new ApiClients(supportToolsParameters.ApiClients);

        Result<IDatabaseManager> createDatabaseManagerResult = DatabaseManagersFactory.CreateDatabaseManager(appName,
            logger, true, devDatabaseParameters.DbConnectionName, databaseServerConnections, apiClients,
            httpClientFactory, null, null).Result;
        if (createDatabaseManagerResult.IsFailure)
        {
#pragma warning disable CA2254
            logger.LogError(DatabaseManagerErrors.CanNotCreateDatabaseServerClient.Description);
#pragma warning restore CA2254
            return null;
        }

        var databaseMigrationParameters = new DatabaseMigrationParameters(project.MigrationStartupProjectFilePath,
            project.MigrationProjectFilePath, project.DbContextName, createDatabaseManagerResult.Value,
            devDatabaseParameters.DatabaseName, efConnectionString);

        return databaseMigrationParameters;
    }

    //dotnet ef იმავე ბაზას უნდა დაუკავშირდეს, რომელსაც დანარჩენი ნაბიჯები. ცვლადს მხოლოდ
    //SqlServerDesignTimeDbContextFactory კითხულობს, ამიტომ სხვა ტიპის ბაზის პროექტი თავის პარამეტრებზე რჩება
    internal static bool TryGetEfConnectionString(ProjectModel project,
        DatabaseServerConnections databaseServerConnections, out string? efConnectionString)
    {
        (EDatabaseProvider? dataProvider, string? connectionString, _) =
            DatabaseDirectConnection.GetForDev(project, databaseServerConnections);

        efConnectionString = dataProvider == EDatabaseProvider.SqlServer ? connectionString : null;
        return dataProvider is not null && connectionString is not null;
    }
}
