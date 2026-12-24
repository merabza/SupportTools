using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.Extensions.Logging;
using SystemTools.SharedKernel;
using SystemTools.SystemToolsShared;

namespace LibDotnetWork;

public sealed class DotnetProcessor
{
    private const string Dotnet = "dotnet";
    private const string NugetApiKeyVariableName = "NUGET_API_KEY";

    //იგივეა, რაც SystemTools-ის DesignTimeConnection.VariableName, რომელსაც SqlServerDesignTimeDbContextFactory კითხულობს
    internal const string EfConnectionStringVariableName = "DESIGN_TIME_CONNECTION_STRING";
    private const string WarningCountSuffix = " Warning(s)";
    private const string ErrorCountSuffix = " Error(s)";
    private readonly ILogger? _logger;
    private readonly RunProcessFunc _runProcess;
    private readonly RunProcessWithEnvironmentFunc _runProcessWithEnvironment;
    private readonly RunProcessWithOutputFunc _runProcessWithOutput;
    private readonly bool _useConsole;

    public DotnetProcessor(ILogger? logger, bool useConsole) : this(logger, useConsole, StShared.RunProcess,
        StShared.RunProcessWithOutput, EnvironmentProcessRunner.RunProcess)
    {
    }

    //პროცესების გაშვება პარამეტრადაა გამოტანილი, რომ ტესტებმა dotnet არ გაუშვან
    // ReSharper disable once ConvertToPrimaryConstructor
    internal DotnetProcessor(ILogger? logger, bool useConsole, RunProcessFunc runProcess,
        RunProcessWithOutputFunc runProcessWithOutput, RunProcessWithEnvironmentFunc runProcessWithEnvironment)
    {
        _logger = logger;
        _useConsole = useConsole;
        _runProcess = runProcess;
        _runProcessWithOutput = runProcessWithOutput;
        _runProcessWithEnvironment = runProcessWithEnvironment;
    }

    public Result PublishRelease(string runtime, string outputFolderPath, string mainProjectFileName,
        string assemblyVersion, string? spaMode = null)
    {
        return _runProcess(_useConsole, _logger, Dotnet,
            CreatePublishArguments(runtime, outputFolderPath, mainProjectFileName, assemblyVersion, spaMode));
    }

    //ვერსია Version-ით გადაეცემა: AssemblyVersion მისგან იგივე გამოდის, Version კი restore-საც სწვდება. ამიტომ
    //ProjectReference-ით აგებული პროექტის ვერსია იგივე სახელის ძველ პაკეტისაზე (მაგალითად, WebSystemTools-ის
    //PackageReference-ით მოსული SystemTools-ისაზე) მაღალია და NuGet პროექტს ირჩევს. მხოლოდ AssemblyVersion-ით publish-ში
    //პაკეტის 1.0.0.0 DLL ხვდებოდა, აპის DLL-ები კი პროექტის ახალ ვერსიას ითხოვდნენ (FileNotFoundException გაშვებისას)
    //spaMode (ServerInfo.SpaEnvMode) /p:SpaMode-ით მიდის: აპის csproj-ის PublishSpa target-ი მას Vite-ის --mode-ად
    //აძლევს npm run build-ს, რომ ფრონტმა შესაბამისი .env.{mode} ფაილი აიღოს. ცარიელი არ გადაეცემა
    internal static string CreatePublishArguments(string runtime, string outputFolderPath, string mainProjectFileName,
        string assemblyVersion, string? spaMode = null)
    {
        return
            $"publish --configuration Release --runtime {runtime} --self-contained --output {outputFolderPath} {mainProjectFileName} /p:Version={assemblyVersion}{(string.IsNullOrWhiteSpace(spaMode) ? string.Empty : $" /p:SpaMode={spaMode}")}";
    }

    public Result CreateNewSolution(string solutionPath, string solutionName)
    {
        return _runProcess(_useConsole, _logger, Dotnet, $"new sln --output {solutionPath} --name {solutionName}");
    }

    public Result CreateNewProject(EDotnetProjectType dotnetProjectType, string? projectCreateParameters,
        string projectFullPath, string projectName)
    {
        //dotnet new შაბლონის სახელის რეგისტრს არჩევს: CLASSLIB არ მუშაობს, classlib მუშაობს
#pragma warning disable CA1308
        return _runProcess(_useConsole, _logger, Dotnet,
            $"new {dotnetProjectType.ToString().ToLowerInvariant()}{(string.IsNullOrWhiteSpace(projectCreateParameters) ? string.Empty : $" {projectCreateParameters}")} --output {projectFullPath} --name {projectName}");
#pragma warning restore CA1308
    }

    public Result AddProjectToSolution(string solutionPath, string? solutionFolderName, string projectFileFullName)
    {
        return _runProcess(_useConsole, _logger, Dotnet,
            $"sln {solutionPath} add {(solutionFolderName is null ? string.Empty : $"--solution-folder {solutionFolderName} ")}{projectFileFullName}");
    }

    public Result AddReferenceToProject(string projectFilePath, string referenceProjectFilePath)
    {
        return _runProcess(_useConsole, _logger, Dotnet, $"add {projectFilePath} reference {referenceProjectFilePath}");
    }

    public Result AddPackageToProject(string projectFilePath, string packageName, string? packageVersion)
    {
        return _runProcess(_useConsole, _logger, Dotnet,
            CreateAddPackageArguments(projectFilePath, packageName, packageVersion, false));
    }

    //dotnet add package-ის restore NuGet-ის HTTP ქეშს (30 წუთი) ყოველთვის იყენებს და წამის წინ ატვირთულ
    //დამოკიდებულებას ვერ ხედავს, ამიტომ პაკეტი restore-ის გარეშე ჩაიწერება და restore-ს RestoreWithoutHttpCache უშვებს
    public Result AddPackageToProjectWithoutRestore(string projectFilePath, string packageName, string packageVersion)
    {
        return _runProcess(_useConsole, _logger, Dotnet,
            CreateAddPackageArguments(projectFilePath, packageName, packageVersion, true));
    }

    internal static string CreateAddPackageArguments(string projectFilePath, string packageName, string? packageVersion,
        bool noRestore)
    {
        return
            $"add {projectFilePath} package {packageName}{(string.IsNullOrWhiteSpace(packageVersion) ? string.Empty : $" --version {packageVersion}")}{(noRestore ? " --no-restore" : string.Empty)}";
    }

    public Result RemoveReferenceFromProject(string projectFilePath, string referenceProjectFilePath)
    {
        return _runProcess(_useConsole, _logger, Dotnet,
            $"remove {projectFilePath} reference {referenceProjectFilePath}");
    }

    public Result RemovePackageFromProject(string projectFilePath, string packageName)
    {
        return _runProcess(_useConsole, _logger, Dotnet, $"remove {projectFilePath} package {packageName}");
    }

    public Result InitUserSecrets(string projectFullPath)
    {
        return _runProcess(_useConsole, _logger, Dotnet, $"user-secrets init --project {projectFullPath}");
    }

    public Result EfDropDatabase(string dbContextName, string migrationStartupProjectFilePath,
        string migrationProjectFileName, string? connectionString)
    {
        return RunEf(
            $"ef database drop --force --context {dbContextName} --startup-project {migrationStartupProjectFilePath} --project {migrationProjectFileName}",
            connectionString);
    }

    public Result EfAddDatabaseMigration(string migrationName, string dbContextName,
        string migrationStartupProjectFilePath, string migrationProjectFileName, string? connectionString)
    {
        return RunEf(
            $"ef migrations add \"{migrationName}\" --context {dbContextName} --startup-project {migrationStartupProjectFilePath} --project {migrationProjectFileName}",
            connectionString);
    }

    public Result EfUpdateDatabaseByMigration(string dbContextName, string migrationStartupProjectFilePath,
        string migrationProjectFileName, string? connectionString)
    {
        return RunEf(
            $"ef database update --context {dbContextName} --startup-project {migrationStartupProjectFilePath} --project {migrationProjectFileName}",
            connectionString);
    }

    //სტრიქონში პაროლია, ამიტომ --connection არგუმენტით არ გადაეცემა (არგუმენტები კონსოლსა და ლოგში იწერება).
    //ცარიელისას ცვლადი არ ეძლევა და პროექტი თავის პარამეტრებს იყენებს
    private Result RunEf(string arguments, string? connectionString)
    {
        return _runProcessWithEnvironment(_useConsole, _logger, Dotnet, arguments,
            string.IsNullOrWhiteSpace(connectionString)
                ? new Dictionary<string, string>()
                : new Dictionary<string, string> { [EfConnectionStringVariableName] = connectionString });
    }

    public Result Restore(string projectFileFullName)
    {
        return _runProcess(_useConsole, _logger, Dotnet, $"restore {projectFileFullName}");
    }

    public Result RestoreWithoutHttpCache(string projectFileFullName)
    {
        return _runProcess(_useConsole, _logger, Dotnet, CreateRestoreWithoutHttpCacheArguments(projectFileFullName));
    }

    internal static string CreateRestoreWithoutHttpCacheArguments(string projectFileFullName)
    {
        return $"restore {projectFileFullName} --no-http-cache";
    }

    //useErrorLine=false, რათა მრავალ პროექტზე ციკლში გაშვებისას ყოველ წარუმატებელ build-ზე არ შეჩერდეს.
    //შეცდომებისა და გაფრთხილებების რაოდენობა იკითხება MSBuild-ის ფაილური ლოგერის (-flp) შეჯამებიდან და არა
    //კონსოლიდან, რათა კონსოლში build-ის გამოტანა უცვლელი დარჩეს. noIncremental (--no-incremental) ზუსტი დათვლისთვისაა -
    //მის გარეშე up-to-date პროექტებზე კომპილაცია არ ეშვება და გაფრთხილებები არ ითვლება. noHttpCache
    //(-p:RestoreNoHttpCache=true) restore-ს NuGet-ის HTTP ქეშის (30 წუთი) გარეშე უშვებს, რომ წამის წინ ატვირთული
    //პაკეტის ვერსია დაინახოს
    public DotnetBuildResult Build(string solutionFileName, bool noIncremental, bool noHttpCache)
    {
        string logFolderPath = Path.Combine(Path.GetTempPath(), "SupportTools", "BuildLogs");
        Directory.CreateDirectory(logFolderPath);
        string logFileName = Path.Combine(logFolderPath, "LastBuild.log");
        //წინა build-ის ლოგი არ უნდა წაიკითხოს, თუ MSBuild ამჯერად ფაილს ვერ შექმნის
        File.Delete(logFileName);

        Result runResult = _runProcess(_useConsole, _logger, Dotnet,
            CreateBuildArguments(solutionFileName, noIncremental, noHttpCache, logFileName), null, false);
        (int errorCount, int warningCount) = ReadBuildCounts(logFileName);
        return new DotnetBuildResult(runResult.IsSuccess, errorCount, warningCount);
    }

    internal static string CreateBuildArguments(string solutionFileName, bool noIncremental, bool noHttpCache,
        string logFileName)
    {
        return
            $"build {solutionFileName}{(noIncremental ? " --no-incremental" : string.Empty)}{(noHttpCache ? " -p:RestoreNoHttpCache=true" : string.Empty)} \"-flp:LogFile={logFileName};Verbosity=quiet;Summary\"";
    }

    //MSBuild-ის შეჯამების ხაზები: "    N Warning(s)" და "    N Error(s)". ბოლო შეხვედრა იგებს.
    //ლოგის არარსებობისას - ნულები
    private static (int ErrorCount, int WarningCount) ReadBuildCounts(string logFileName)
    {
        int errorCount = 0;
        int warningCount = 0;
        if (!File.Exists(logFileName))
        {
            return (errorCount, warningCount);
        }

        foreach (string line in File.ReadLines(logFileName))
        {
            string trimmedLine = line.Trim();
            warningCount = ParseCount(trimmedLine, WarningCountSuffix) ?? warningCount;
            errorCount = ParseCount(trimmedLine, ErrorCountSuffix) ?? errorCount;
        }

        return (errorCount, warningCount);
    }

    private static int? ParseCount(string line, string suffix)
    {
        return line.EndsWith(suffix, StringComparison.Ordinal) && int.TryParse(
            line.AsSpan(0, line.Length - suffix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int count)
            ? count
            : null;
    }

    public Result Pack(string projectFileName, string outputFolderPath, string packageVersion)
    {
        return _runProcess(_useConsole, _logger, Dotnet,
            $"pack {projectFileName} --configuration Release --output {outputFolderPath} -p:PackageVersion={packageVersion}");
    }

    //API key-ი არგუმენტად არ გადაეცემა: გაშვებული ბრძანება არგუმენტებით კონსოლსა და ლოგში იწერება და წარუმატებლობისას
    //შეცდომის ხაზშიც მეორდება, ამიტომ --api-key-ით key-ი ყოველი ატვირთვისას ლოგის ფაილებში ხვდებოდა. dotnet nuget push
    //მას NUGET_API_KEY გარემოს ცვლადიდან კითხულობს (NuGet 7.6-დან, .NET SDK 10.0.300; --api-key-ის შემდეგ და
    //NuGet.Config-ის apikeys-მდე), რომელსაც მხოლოდ გაშვებული პროცესი იღებს. ცარიელი key-ისას ცვლადი არ ეძლევა
    public Result NugetPush(string nupkgPath, string source, string? apiKey)
    {
        return _runProcessWithEnvironment(_useConsole, _logger, Dotnet,
            $"nuget push {nupkgPath} --source {source} --skip-duplicate",
            string.IsNullOrWhiteSpace(apiKey)
                ? new Dictionary<string, string>()
                : new Dictionary<string, string> { [NugetApiKeyVariableName] = apiKey });
    }

    public Result<(string, int)> SearchTool(string toolName)
    {
        return _runProcessWithOutput(_useConsole, _logger, Dotnet, $"tool search {toolName} --take 1");
    }

    public Result<IEnumerable<string>> GetToolsRawList()
    {
        Result<(string, int)> processResult = _runProcessWithOutput(_useConsole, _logger, Dotnet, "tool list --global");
        if (processResult.IsFailure)
        {
            return processResult.Error;
        }

        string outputResult = processResult.Value.Item1;
        return outputResult.Split(Environment.NewLine);
    }

    //სოლუშენში შემავალი პროექტების ჩამონათვალის მიღება dotnet sln list ბრძანებით.
    //აბრუნებს პროექტების გზებს სოლუშენის ფოლდერის მიმართ
    public Result<List<string>> GetSolutionProjectsList(string solutionFileName)
    {
        Result<(string, int)> processResult =
            _runProcessWithOutput(_useConsole, _logger, Dotnet, $"sln {solutionFileName} list");
        if (processResult.IsFailure)
        {
            return processResult.Error;
        }

        var projects = new List<string>();
        bool headerPassed = false;
        foreach (string outputLine in processResult.Value.Item1.Split(Environment.NewLine))
        {
            string trimmedLine = outputLine.Trim();
            if (trimmedLine.Length == 0)
            {
                continue;
            }

            //სათაურის ხაზები მთავრდება ტირეებისგან შემდგარი გამყოფი ხაზით
            if (!headerPassed)
            {
                headerPassed = trimmedLine.All(c => c == '-');
                continue;
            }

            projects.Add(trimmedLine);
        }

        return projects;
    }

    public Result InstallTool(string packageId, string? version = null)
    {
        return _runProcess(_useConsole, _logger, Dotnet,
            $"tool install --global {packageId}{(string.IsNullOrEmpty(version) ? "" : $" --version {version}")}");
    }

    public Result UpdateTool(string packageId, string? version = null)
    {
        return _runProcess(_useConsole, _logger, Dotnet,
            $"tool update --global {packageId}{(string.IsNullOrEmpty(version) ? "" : $" --version {version}")}");
    }

    /*
            var dotnetRun = StShared.RunProcess(false, null, "dotnet", $"tool {command} --global {tool.PackageId}");
     */
}
