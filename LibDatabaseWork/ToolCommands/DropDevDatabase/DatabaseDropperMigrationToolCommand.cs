using System.Threading;
using System.Threading.Tasks;
using LibDatabaseWork.ToolCommands.CreateDevDatabaseByMigration;
using LibDotnetWork;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;

namespace LibDatabaseWork.ToolCommands.DropDevDatabase;

public sealed class DatabaseDropperMigrationToolCommand : MigrationToolCommand
{
    private const string ActionName = "Drop Database";
    private const string ActionDescription = "Drop Database";
    private readonly DotnetProcessor _dotnetProcessor;

    //პარამეტრები მოეწოდება პირდაპირ კონსტრუქტორში
    public DatabaseDropperMigrationToolCommand(ILogger logger, DatabaseMigrationParameters databaseMigrationParameters,
        IParametersManager? parametersManager) : this(logger, databaseMigrationParameters, parametersManager,
        new DotnetProcessor(logger, true))
    {
    }

    //DotnetProcessor პარამეტრადაა გამოტანილი, რომ ტესტებმა dotnet არ გაუშვან
    // ReSharper disable once ConvertToPrimaryConstructor
    internal DatabaseDropperMigrationToolCommand(ILogger logger,
        DatabaseMigrationParameters databaseMigrationParameters, IParametersManager? parametersManager,
        DotnetProcessor dotnetProcessor) : base(logger, ActionName, databaseMigrationParameters, parametersManager,
        ActionDescription)
    {
        _dotnetProcessor = dotnetProcessor;
    }

    private DatabaseMigrationParameters DatabaseMigrationParameters => (DatabaseMigrationParameters)Par;

    protected override ValueTask<bool> RunAction(CancellationToken cancellationToken = default)
    {
        //ბაზის წაშლა
        return ValueTask.FromResult(_dotnetProcessor.EfDropDatabase(DatabaseMigrationParameters.DbContextName,
                DatabaseMigrationParameters.MigrationStartupProjectFilePath,
                DatabaseMigrationParameters.MigrationProjectFileName, DatabaseMigrationParameters.EfConnectionString)
            .IsSuccess);
    }
}
