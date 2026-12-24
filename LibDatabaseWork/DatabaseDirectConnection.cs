using AppCliTools.CliParametersDataEdit;
using ParametersManagement.LibDatabaseParameters;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace LibDatabaseWork;

//Dev და ProdCopy ბაზებთან პირდაპირი კავშირი იმ ინსტრუმენტებისთვის, რომლებიც ბაზას თვითონ უკავშირდებიან. კავშირი
//...DatabaseDirectConnectionName-ით მოიძებნება, ცარიელის შემთხვევაში კი ...DatabaseParameters-ის კავშირით. ბაზის სახელი
//და დანარჩენი პარამეტრები ყოველთვის ...DatabaseParameters-ისაა. შეცდომისას ბრუნდება (null, null, -1), მიზეზი უკვე
//ნაჩვენებია
public static class DatabaseDirectConnection
{
    public static (EDatabaseProvider?, string?, int) GetForDev(ProjectModel project,
        DatabaseServerConnections databaseServerConnections)
    {
        return Get(project.DevDatabaseParameters, nameof(ProjectModel.DevDatabaseParameters),
            project.DevDatabaseDirectConnectionName, nameof(ProjectModel.DevDatabaseDirectConnectionName),
            databaseServerConnections);
    }

    public static (EDatabaseProvider?, string?, int) GetForProdCopy(ProjectModel project,
        DatabaseServerConnections databaseServerConnections)
    {
        return Get(project.ProdCopyDatabaseParameters, nameof(ProjectModel.ProdCopyDatabaseParameters),
            project.ProdCopyDatabaseDirectConnectionName, nameof(ProjectModel.ProdCopyDatabaseDirectConnectionName),
            databaseServerConnections);
    }

    private static (EDatabaseProvider?, string?, int) Get(DatabaseParameters? databaseParameters,
        string databaseParametersName, string? directConnectionName, string directConnectionParameterName,
        DatabaseServerConnections databaseServerConnections)
    {
        if (databaseParameters is null)
        {
            StShared.WriteErrorLine($"{databaseParametersName} is not specified", true);
            return (null, null, -1);
        }

        string? connectionName = string.IsNullOrWhiteSpace(directConnectionName)
            ? databaseParameters.DbConnectionName
            : directConnectionName;

        //WebAgent-ით ბაზასთან პირდაპირ დაკავშირება შეუძლებელია
        if (connectionName is not null &&
            databaseServerConnections.GetDatabaseServerConnectionByKey(connectionName)?.DatabaseServerProvider ==
            EDatabaseProvider.WebAgent)
        {
            StShared.WriteErrorLine(
                $"Database Server Connection {connectionName} works through a WebAgent, but this tool needs a direct connection to the database: choose one in the project parameter \"{directConnectionParameterName.SplitWithSpacesCamelParts()}\"",
                true);
            return (null, null, -1);
        }

        var directDatabaseParameters = new DatabaseParameters
        {
            DbConnectionName = connectionName,
            DatabaseName = databaseParameters.DatabaseName,
            DbServerFoldersSetName = databaseParameters.DbServerFoldersSetName,
            CommandTimeOut = databaseParameters.CommandTimeOut
        };

        return DbConnectionFactory.GetDataProviderConnectionStringCommandTimeOut(directDatabaseParameters,
            databaseServerConnections);
    }
}
