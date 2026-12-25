using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using LibDatabaseWork.ToolCommands.CreateDevDatabaseByMigration;
using LibDatabaseWork.ToolCommands.DropDevDatabase;
using LibDotnetWork;
using SystemTools.SharedKernel;
using Xunit;

namespace SupportTools.Tests.DatabaseWork;

//Drop Dev Database and Create Dev Database By Migration over throwaway project files. No dotnet runs: FakeDotnetRunner
//records the commands, and the test writes the migration files that dotnet ef would
[Collection(ConsoleCaptureCollection.Name)]
public sealed class DatabaseMigrationToolCommandsTests : IDisposable
{
    private const string EfAdd = "ef migrations add";
    private const string EfUpdate = "ef database update";
    private readonly StringWriter _consoleOutput = new();
    private readonly DatabaseToolsTestContext _context = new();
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"SupportToolsTests-{Guid.NewGuid():N}");
    private readonly string _migrationProject;
    private readonly string _migrationsFolder;
    private readonly TextWriter _originalOut = Console.Out;
    private readonly FakeDotnetRunner _runner = new();
    private readonly string _startupProject;

    public DatabaseMigrationToolCommandsTests()
    {
        Console.SetOut(_consoleOutput);
        _migrationProject = Path.Combine(_folder, "App.DbMigration", "App.DbMigration.csproj");
        _migrationsFolder = Path.Combine(_folder, "App.DbMigration", "Migrations");
        _startupProject = Path.Combine(_folder, "App.FakeHost", "App.FakeHost.csproj");
        Directory.CreateDirectory(_migrationsFolder);
        Directory.CreateDirectory(Path.GetDirectoryName(_startupProject)!);
        File.WriteAllText(_migrationProject, "<Project />");
        WriteStartupProject(Path.Combine("..", "App.DbMigration", "App.DbMigration.csproj"));
        _context.SetProject(_startupProject, _migrationProject);
    }

    public void Dispose()
    {
        Console.SetOut(_originalOut);
        _consoleOutput.Dispose();
        Directory.Delete(_folder, true);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Drop_RunsEfOnTheDirectConnection(bool succeeds)
    {
        // Arrange
        if (!succeeds)
        {
            Fail();
        }

        DatabaseMigrationParameters parameters = CreateParameters();
        var sut = new DatabaseDropperMigrationToolCommand(_context, parameters, null, CreateProcessor());

        // Act
        bool result = await sut.Run(CancellationToken.None);

        // Assert
        Assert.Equal(succeeds, result);
        Assert.Equal("Drop Database", sut.Description);
        FakeDotnetEnvironmentRun run = Assert.Single(_runner.EnvironmentRuns);
        Assert.Equal(
            $"ef database drop --force --context AppDbContext --startup-project {_startupProject} --project {_migrationProject}",
            run.Arguments);
        AssertConnection(run);
    }

    [Fact]
    public async Task Create_ReplacesTheOldMigrationsAndUpdatesTheDatabase()
    {
        // Arrange
        string oldMigration = Path.Combine(_migrationsFolder, "20260101000000_Initial.cs");
        string otherFile = Path.Combine(_migrationsFolder, "readme.txt");
        await File.WriteAllTextAsync(oldMigration, "old");
        await File.WriteAllTextAsync(otherFile, "keep");
        bool oldMigrationExistedAtAdd = true;
        _runner.OnRun = arguments =>
        {
            if (arguments.StartsWith(EfAdd, StringComparison.Ordinal))
            {
                oldMigrationExistedAtAdd = File.Exists(oldMigration);
            }
        };
        DatabaseMigrationCreatorMigrationToolCommand sut = CreateCreator();

        // Act
        bool result = await sut.Run(CancellationToken.None);

        // Assert
        Assert.True(result);
        Assert.Equal("Database Migration Initial", sut.Description);
        Assert.False(oldMigrationExistedAtAdd);
        Assert.True(File.Exists(otherFile));
        Assert.Empty(_runner.Runs);
        Assert.Equal([Ef($"{EfAdd} \"Initial\""), Ef(EfUpdate)], _runner.EnvironmentRuns.Select(x => x.Arguments));
        Assert.All(_runner.EnvironmentRuns, AssertConnection);
        Assert.Empty(_context.Errors);
        Assert.Contains($"Delete Migrations{Path.DirectorySeparatorChar}*.cs files", _context.Information);
        Assert.Contains("Create Initial Migration", _context.Information);
        Assert.Contains("Update Database for Initial", _context.Information);
    }

    [Fact]
    public async Task Create_WhenThereIsNoMigrationsFolder_RunsEf()
    {
        // Arrange
        Directory.Delete(_migrationsFolder);

        // Act
        bool result = await CreateCreator().Run(CancellationToken.None);

        // Assert
        Assert.True(result);
        Assert.Equal(2, _runner.EnvironmentRuns.Count);
    }

    [Fact]
    public async Task Create_WhenTheStartupProjectDoesNotReferenceTheMigrationProject_AddsTheReference()
    {
        // Arrange
        WriteStartupProject(Path.Combine("..", "Other", "Other.csproj"));

        // Act
        bool result = await CreateCreator().Run(CancellationToken.None);

        // Assert
        Assert.True(result);
        Assert.Equal($"add {_startupProject} reference {_migrationProject}", Assert.Single(_runner.Runs).Arguments);
    }

    //a reference without Include names no project
    [Fact]
    public async Task Create_WhenTheReferenceHasNoInclude_AddsTheReference()
    {
        // Arrange
        await File.WriteAllTextAsync(_startupProject,
            """<Project><ItemGroup><ProjectReference Remove="Other.csproj" /></ItemGroup></Project>""");

        // Act
        bool result = await CreateCreator().Run(CancellationToken.None);

        // Assert
        Assert.True(result);
        Assert.Single(_runner.Runs);
    }

    //the commands of the menu show what dotnet writes
    [Fact]
    public void Constructors_WithoutAProcessor_WriteToTheConsole()
    {
        // Arrange
        DatabaseMigrationParameters parameters = CreateParameters();

        // Act
        object[] commands =
        [
            new DatabaseDropperMigrationToolCommand(_context, parameters, null),
            new DatabaseMigrationCreatorMigrationToolCommand(_context, parameters, null)
        ];

        // Assert
        Assert.All(commands,
            x => Assert.True((bool)GetPrivateField(GetPrivateField(x, "_dotnetProcessor"), "_useConsole")));
    }

    //dotnet ef writes both migrations; the Sql one is then replaced with the class that runs the scripts
    [Fact]
    public async Task Create_WhenThereAreSqlScripts_AddsTheSqlMigration()
    {
        // Arrange
        AddSqlFolder();
        _runner.OnRun = arguments =>
            WriteSqlMigration(arguments, "public partial class _20260102000000_Sql : Migration");

        // Act
        bool result = await CreateCreator().Run(CancellationToken.None);

        // Assert
        Assert.True(result);
        Assert.Equal([Ef($"{EfAdd} \"Initial\""), Ef(EfUpdate), Ef($"{EfAdd} \"Sql\""), Ef(EfUpdate)],
            _runner.EnvironmentRuns.Select(x => x.Arguments));
        Assert.All(_runner.EnvironmentRuns, AssertConnection);
        string code = await File.ReadAllTextAsync(Path.Combine(_migrationsFolder, "20260102000000_Sql.cs"));
        Assert.Contains("namespace App.DbMigration.Migrations", code, StringComparison.Ordinal);
        Assert.Contains("public sealed partial class _20260102000000_Sql : Migration", code, StringComparison.Ordinal);
        Assert.Contains("Create sql Migration", _context.Information);
        Assert.Contains("Update Database for sql Migration", _context.Information);
    }

    //the first run of a new project: dotnet ef creates the Migrations folder
    [Fact]
    public async Task Create_WhenEfCreatesTheMigrationsFolder_AddsTheSqlMigration()
    {
        // Arrange
        AddSqlFolder();
        Directory.Delete(_migrationsFolder);
        _runner.OnRun = arguments =>
        {
            Directory.CreateDirectory(_migrationsFolder);
            WriteSqlMigration(arguments, "public partial class Sql : Migration");
        };

        // Act
        bool result = await CreateCreator().Run(CancellationToken.None);

        // Assert
        Assert.True(result);
        Assert.Empty(_context.Errors);
        Assert.Equal(4, _runner.EnvironmentRuns.Count);
        string code = await File.ReadAllTextAsync(Path.Combine(_migrationsFolder, "20260102000000_Sql.cs"));
        Assert.Contains("public sealed partial class Sql : Migration", code, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Create_WhenThereIsNoMigrationsFolderAfterEf_Fails()
    {
        // Arrange
        AddSqlFolder();
        Directory.Delete(_migrationsFolder);

        // Act
        bool result = await CreateCreator().Run(CancellationToken.None);

        // Assert
        Assert.False(result);
        Assert.Equal(["Migrations Folder Not found"], _context.Errors);
        Assert.Equal(3, _runner.EnvironmentRuns.Count);
    }

    [Fact]
    public async Task Create_WhenEfWritesNoSqlMigration_Fails()
    {
        // Arrange
        AddSqlFolder();

        // Act
        bool result = await CreateCreator().Run(CancellationToken.None);

        // Assert
        Assert.False(result);
        Assert.Equal(["sql Migration File Not found"], _context.Errors);
        Assert.Equal(3, _runner.EnvironmentRuns.Count);
    }

    [Fact]
    public async Task Create_WhenTheSqlMigrationHasNoClass_Fails()
    {
        // Arrange
        AddSqlFolder();
        _runner.OnRun = arguments => WriteSqlMigration(arguments, "//nothing");

        // Act
        bool result = await CreateCreator().Run(CancellationToken.None);

        // Assert
        Assert.False(result);
        Assert.Equal(["sql Migration class name Not found in 20260102000000_Sql.cs"], _context.Errors);
        Assert.Equal(3, _runner.EnvironmentRuns.Count);
    }

    //a failed dotnet ef stops the rest
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public async Task Create_WhenAnEfCommandFails_Stops(int failedCommand)
    {
        // Arrange
        AddSqlFolder();
        _runner.OnRun = arguments =>
        {
            WriteSqlMigration(arguments, "public partial class Sql : Migration");
            if (_runner.EnvironmentRuns.Count == failedCommand)
            {
                Fail();
            }
        };

        // Act
        bool result = await CreateCreator().Run(CancellationToken.None);

        // Assert
        Assert.False(result);
        Assert.Equal(failedCommand, _runner.EnvironmentRuns.Count);
    }

    private static object GetPrivateField(object owner, string name)
    {
        return owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owner)!;
    }

    private static void AssertConnection(FakeDotnetEnvironmentRun run)
    {
        Assert.Contains("Data Source=dev-server;Initial Catalog=AppDev",
            run.EnvironmentVariables[DotnetProcessor.EfConnectionStringVariableName], StringComparison.Ordinal);
    }

    private string Ef(string command)
    {
        return $"{command} --context AppDbContext --startup-project {_startupProject} --project {_migrationProject}";
    }

    private void Fail()
    {
        _runner.Result = Result.Failure(Error.Failure("Fake", "ef"));
    }

    private void AddSqlFolder()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "App.DbMigration", "Sql"));
    }

    private void WriteSqlMigration(string arguments, string content)
    {
        if (arguments.StartsWith($"{EfAdd} \"Sql\"", StringComparison.Ordinal))
        {
            File.WriteAllText(Path.Combine(_migrationsFolder, "20260102000000_Sql.cs"), content);
            File.WriteAllText(Path.Combine(_migrationsFolder, "20260102000000_Sql.Designer.cs"), "//designer");
        }
    }

    private void WriteStartupProject(string reference)
    {
        File.WriteAllText(_startupProject,
            $"""<Project><ItemGroup><ProjectReference Include="{reference}" /></ItemGroup></Project>""");
    }

    private DatabaseMigrationParameters CreateParameters()
    {
        DatabaseMigrationParameters? parameters = _context.CreateMigrationParameters();
        Assert.NotNull(parameters);
        return parameters;
    }

    private DotnetProcessor CreateProcessor()
    {
        return new DotnetProcessor(_context, true, _runner.RunProcess, _runner.RunProcessWithOutput,
            _runner.RunProcessWithEnvironment);
    }

    private DatabaseMigrationCreatorMigrationToolCommand CreateCreator()
    {
        return new DatabaseMigrationCreatorMigrationToolCommand(_context, CreateParameters(), null, CreateProcessor());
    }
}
