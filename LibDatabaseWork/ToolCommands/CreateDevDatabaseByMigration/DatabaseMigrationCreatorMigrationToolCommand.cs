using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using LibDatabaseWork.CodeCreators;
using LibDotnetWork;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibParameters;

namespace LibDatabaseWork.ToolCommands.CreateDevDatabaseByMigration;

public sealed partial class DatabaseMigrationCreatorMigrationToolCommand : MigrationToolCommand
{
    private const string ActionName = "Database Migration Initial";
    private const string ActionDescription = "Database Migration Initial";
    private readonly DotnetProcessor _dotnetProcessor;
    private readonly ILogger _logger;

    //პარამეტრები მოეწოდება პირდაპირ კონსტრუქტორში
    public DatabaseMigrationCreatorMigrationToolCommand(ILogger logger,
        DatabaseMigrationParameters databaseMigrationParameters, IParametersManager? parametersManager) : this(logger,
        databaseMigrationParameters, parametersManager, new DotnetProcessor(logger, true))
    {
    }

    //DotnetProcessor პარამეტრადაა გამოტანილი, რომ ტესტებმა dotnet არ გაუშვან
    // ReSharper disable once ConvertToPrimaryConstructor
    internal DatabaseMigrationCreatorMigrationToolCommand(ILogger logger,
        DatabaseMigrationParameters databaseMigrationParameters, IParametersManager? parametersManager,
        DotnetProcessor dotnetProcessor) : base(logger, ActionName, databaseMigrationParameters, parametersManager,
        ActionDescription)
    {
        _logger = logger;
        _dotnetProcessor = dotnetProcessor;
    }

    private DatabaseMigrationParameters DatabaseMigrationParameters => (DatabaseMigrationParameters)Par;

    protected override async ValueTask<bool> RunAction(CancellationToken cancellationToken = default)
    {
        //მიგრაციის პროექტის ფაილი რომელ ფოლდერშიც არის, იმავეში უნდა იყოს Migrations ფოლდერი.
        //თუ ეს ფოლდერი აღმოჩენილი არ იქნება, გამოვიდეს შენიშვნა ამის შესახებ
        //თუ Migrations ფოლდერი არის, მაშინ უნდა მოხდეს მისი შიგთავსის გასუფთავება *.cs ფაილებისაგან

        string migrationProjectFileName = DatabaseMigrationParameters.MigrationProjectFileName;

        var migrationProjectFile = new FileInfo(migrationProjectFileName);
        if (!migrationProjectFile.Exists)
        {
            _logger.LogError("Object for Migration project file {MigrationProjectFileName} does not exists",
                migrationProjectFileName);
            return false;
        }

        DirectoryInfo? migrationsFolder =
            migrationProjectFile.Directory?.GetDirectories("Migrations").SingleOrDefault();
        if (migrationsFolder is not null && migrationsFolder.Exists)
        {
            char directorySeparatorChar = Path.DirectorySeparatorChar;
            if (_logger.IsEnabled(LogLevel.Information))
            {
                _logger.LogInformation("Delete Migrations{DirectorySeparatorChar}*.cs files", directorySeparatorChar);
            }

            foreach (FileInfo csFile in migrationsFolder.GetFiles("*.cs"))
            {
                csFile.Delete();
            }
        }

        string migrationStartupProjectFilePath = DatabaseMigrationParameters.MigrationStartupProjectFilePath;
        var migrationStartupProjectFile = new FileInfo(migrationStartupProjectFilePath);
        if (!migrationStartupProjectFile.Exists)
        {
            _logger.LogError("Object for Migration startup project file {MigrationStartupProjectFile} does not exists",
                migrationStartupProjectFile);
            return false;
        }

        //var solutionFileNameWithMigrationProject = DatabaseMigrationParameters.SolutionFileNameWithMigrationProject;
        //var solutionFileName = new FileInfo(solutionFileNameWithMigrationProject);
        //if (!solutionFileName.Exists)
        //{
        //    _logger.LogError(
        //        "Object for Migration startup project file {solutionFileNameWithMigrationProject} does not exists",
        //        solutionFileNameWithMigrationProject);
        //    return false;
        //}

        XElement projectXml = XElement.Load(migrationStartupProjectFilePath);
        IEnumerable<XElement> projectReferences = projectXml.Descendants("ItemGroup").Descendants("ProjectReference");

        string? migrationStartupProjectDirectoryName = migrationStartupProjectFile.DirectoryName;
        if (string.IsNullOrWhiteSpace(migrationStartupProjectDirectoryName))
        {
            _logger.LogError(
                "migrationStartupProjectFile.DirectoryName for Migration project file {MigrationProjectFileName} does not exists",
                migrationProjectFileName);
            return false;
        }

        bool migrationProjectFileExistsInStartupProjectReferences = false;
        foreach (XElement projectReference in projectReferences)
        {
            if (projectReference.Attributes().Where(w => w.Name == "Include").Any(w => migrationProjectFileName ==
                    Path.GetFullPath(Path.Combine(migrationStartupProjectDirectoryName, w.Value))))
            {
                migrationProjectFileExistsInStartupProjectReferences = true;
            }
        }

        if (!migrationProjectFileExistsInStartupProjectReferences)
        {
            _dotnetProcessor.AddReferenceToProject(migrationStartupProjectFilePath, migrationProjectFileName);
        }

        _logger.LogInformation("Create Initial Migration");
        string dbContextName = DatabaseMigrationParameters.DbContextName;
        string? efConnectionString = DatabaseMigrationParameters.EfConnectionString;

        //ბაზის მიგრაციის დაწყება
        if (_dotnetProcessor.EfAddDatabaseMigration("Initial", dbContextName, migrationStartupProjectFilePath,
                migrationProjectFileName, efConnectionString).IsFailure)
        {
            return false;
        }

        _logger.LogInformation("Update Database for Initial");
        //ბაზის განახლება
        if (_dotnetProcessor.EfUpdateDatabaseByMigration(dbContextName,
                migrationStartupProjectFilePath, migrationProjectFileName, efConnectionString).IsFailure)
        {
            return false;
        }

        //იმისათვის, რომ ამ კოდმა იმუშავოს, საჭიროა შემდეგი:
        //1. მიგრაციის პროექტში უნდა დაემატოს ფოლდერი Sql
        //2. Sql ფოლდერში უნდა დაემატოს *.sql ფაილები, რომლებშიც იქნება სკრიპტები პროცედურების ფუნქციების და ასე შემდეგ ბაზის სერვერის მხარეს შესაქმნელად
        //3. მიგრაციის პროექტის ფაილში <ItemGroup>-ის შიგნით თითოეული *.sql ფაილისთვის უნდა გაკეთდეს ასეთი ჩანაწერი
        //  <ItemGroup>
        //    <EmbeddedResource Include="Sql\Sp_GetAllbatchesByStatus.sql" />
        //  </ItemGroup>
        //აქ ყურადღება უნდა მიექცეს იმას, რომ ფაილის სახელის წინ უნდა იყოს Sql\ 
        //რაც საჭიროა იმისათვის, რომ მიგრაციის კოდმა ფაილები ამოიღოს Sql ფოლდერიდან
        //4. სასურველია თითოული ფაილი თითო სტორედ პროცედურას, ან ფუნქციას ემსახურებოდეს. რომ მომავალში ადვილი გახდეს მათი რედაქტირება, დამატება ან წაშლა.
        //5. შექმნის ბრძანება სასურველია იყოს CREATE OR ALTER 

        DirectoryInfo? sqlFolder = migrationProjectFile.Directory?.GetDirectories("Sql").SingleOrDefault();
        if (sqlFolder == null)
        {
            return true;
        }

        _logger.LogInformation("Create sql Migration");
        //ბაზის sql მიგრაციის დაწყება
        if (_dotnetProcessor
            .EfAddDatabaseMigration("Sql", dbContextName, migrationStartupProjectFilePath, migrationProjectFileName,
                efConnectionString)
            .IsFailure)
        {
            return false;
        }

        //Migrations ფოლდერი შეიძლება დასაწყისში არ არსებობდა და EF-მა შექმნა, ამიტომ თავიდან ვეძებთ
        migrationsFolder = migrationProjectFile.Directory?.GetDirectories("Migrations").SingleOrDefault();
        if (migrationsFolder is null)
        {
            _logger.LogError("Migrations Folder Not found");
            return false;
        }

        FileInfo? sqlMigrationFile = migrationsFolder.GetFiles("??????????????_Sql.cs").SingleOrDefault();
        if (sqlMigrationFile == null)
        {
            _logger.LogError("sql Migration File Not found");
            return false;
        }

        //კლასის სახელი ისეთივე უნდა იყოს, როგორიც EF-მა Designer ფაილში დაწერა
        //(EF Core 11-მდე Sql, 11-დან _<დრო>_Sql), ამიტომ მას EF-ის მიერ შექმნილი ფაილიდან ვიღებთ
        Match classMatch = MigrationClassRegex()
            .Match(await File.ReadAllTextAsync(sqlMigrationFile.FullName, cancellationToken));
        if (!classMatch.Success)
        {
            _logger.LogError("sql Migration class name Not found in {FileName}", sqlMigrationFile.Name);
            return false;
        }

        var sqlMigrationCreator = new SqlMigrationCreator(_logger, migrationsFolder.FullName,
            Path.GetFileNameWithoutExtension(migrationProjectFileName), classMatch.Groups[1].Value,
            sqlMigrationFile.Name);

        sqlMigrationCreator.CreateFileStructure();

        _logger.LogInformation("Update Database for sql Migration");
        //ბაზის განახლება
        return _dotnetProcessor
            .EfUpdateDatabaseByMigration(dbContextName, migrationStartupProjectFilePath, migrationProjectFileName,
                efConnectionString)
            .IsSuccess;
    }

    [GeneratedRegex(@"partial class (\w+) : Migration")]
    private static partial Regex MigrationClassRegex();
}
