using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Xml;
using Microsoft.Extensions.Logging;
using SystemTools.SharedKernel;
using SystemTools.SystemToolsShared;

namespace LibNpmWork.FrontPackages;

//ფრონტის npm პაკეტების განახლება (SupportTools#26). დროებით ფოლდერში იქმნება create-vite-ის ახალი react-ts პროექტი
//(შაბლონი; ESLint-ის ვარიანტი, თუ ფრონტი ESLint-ს იყენებს) და ფრონტის ასლი, რომლის package.json-ში შაბლონის პაკეტებს
//შაბლონის ვერსია ეწერება, დანარჩენი პაკეტები კი ვერსიის გარეშე ყენდება. შაბლონის ვერსიები თავსებადობას იცავს: მაგალითად
//create-vite --eslint TypeScript-ს 6-ზე ტოვებს, რადგან typescript-eslint TypeScript 7-ს ჯერ არ უჭერს მხარს. მერე ასლში
//მოწმდება build და ტესტები (lint მხოლოდ ანგარიშშია). წარმატებისა და მომხმარებლის დასტურის შემდეგ ფრონტში მხოლოდ
//package.json და package-lock.json იცვლება (npm ci და build); კონფიგურაციის ფაილები და JavaScript SDK მხოლოდ ანგარიშში
//ჩანს. ძველი ვერსიები git-შია, ამიტომ ფრონტი, რომლის package-ფაილებიც დაუკომიტებლად შეცვლილია, არ ახლდება
public sealed class FrontNpmPackagesUpdater
{
    public const string TemplateFolderName = "Template";
    public const string WorkFolderName = "Work";
    private const string BuildScript = "build";
    private const string TestScript = "test";
    private const string LintScript = "lint";
    private const string Eslint = "eslint";

    private static readonly string[] PackageFileNames =
        [FrontPackageJsonFile.FileName, FrontPackageJsonFile.LockFileName];

    private readonly IFrontPackagesCommands _commands;
    private readonly Func<string, bool, bool> _inputBool;
    private readonly ILogger? _logger;

    // ReSharper disable once ConvertToPrimaryConstructor
    public FrontNpmPackagesUpdater(ILogger? logger, IFrontPackagesCommands commands,
        Func<string, bool, bool> inputBool)
    {
        _logger = logger;
        _commands = commands;
        _inputBool = inputBool;
    }

    //frontFolder - ფრონტის პროექტის ფოლდერი (package.json-ით), templateProjectName - შაბლონის პროექტის სახელი
    //(SpaProjectName), workRoot - ამ ფრონტის დროებითი ფოლდერი, რომელიც ყოველ გაშვებაზე თავიდან იქმნება
    public bool Run(string frontFolder, string templateProjectName, string workRoot)
    {
        try
        {
            return RunSteps(frontFolder, templateProjectName, workRoot);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            WriteError($"The npm packages of {frontFolder} are not updated: {e.Message}");
            return false;
        }
    }

    //node_modules-ში ათასობით ფოლდერია: FileStat.DeleteDirectoryWithNormaliseAttributes თითოეულზე ხაზს წერს, ამიტომ
    //ფოლდერი აქ ჩუმად იშლება. read-only ფაილები ჯერ ჩვეულებრივი ხდება, რომ Directory.Delete-მა წაშალოს
    internal static void DeleteFolder(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        foreach (string filePath in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(filePath, FileAttributes.Normal);
        }

        Directory.Delete(folder, true);
    }

    private bool RunSteps(string frontFolder, string templateProjectName, string workRoot)
    {
        string? projectJson = ReadFrontPackageJson(frontFolder);
        if (projectJson is null || !CheckNpm() || !CheckPackageFilesAreCommitted(frontFolder))
        {
            return false;
        }

        List<FrontPackageDependency> projectDependencies = FrontPackageJsonFile.ReadDependencies(projectJson);
        if (!CheckPackageNames(projectDependencies))
        {
            return false;
        }

        DeleteFolder(workRoot);
        string templateParentFolder = Path.Combine(workRoot, TemplateFolderName);
        bool useEslint = projectDependencies.Any(x => x.Name == Eslint);
        Dictionary<string, string>? templateSpecs =
            CreateTemplate(templateParentFolder, templateProjectName, useEslint);
        if (templateSpecs is null)
        {
            return false;
        }

        string workFolder = Path.Combine(workRoot, WorkFolderName,
            Path.GetFileName(Path.TrimEndingDirectorySeparator(frontFolder)));
        FrontWorkPackageJson workPackageJson = CreateWorkCopy(frontFolder, workFolder, projectJson, templateSpecs);
        List<string> checks = [];
        EFrontChecksResult checksResult = InstallPackages(workFolder, workPackageJson)
            ? RunChecks(workFolder, projectJson, checks)
            : EFrontChecksResult.Failed;
        if (checksResult == EFrontChecksResult.Failed)
        {
            WriteNothingChanged(frontFolder, workRoot);
            return false;
        }

        WriteReport(frontFolder, Path.Combine(templateParentFolder, templateProjectName), workFolder,
            projectDependencies, templateSpecs, checks);
        if (_inputBool($"Apply the new package versions to {frontFolder}?",
                checksResult == EFrontChecksResult.Passed))
        {
            return Apply(workFolder, frontFolder, workRoot);
        }

        WriteNothingChanged(frontFolder, workRoot);
        return true;
    }

    private string? ReadFrontPackageJson(string frontFolder)
    {
        string fileName = Path.Combine(frontFolder, FrontPackageJsonFile.FileName);
        if (!File.Exists(fileName))
        {
            WriteError($"{fileName} does not exist");
            return null;
        }

        string json = File.ReadAllText(fileName);
        if (FrontPackageJsonFile.HasScript(json, BuildScript))
        {
            return json;
        }

        WriteError($"{fileName} has no build script, so the new versions cannot be checked");
        return null;
    }

    private bool CheckNpm()
    {
        Result<string> version = _commands.GetNpmVersion();
        if (version.IsSuccess)
        {
            Console.WriteLine($"npm {version.Value}");
            return true;
        }

        WriteError($"npm does not work (install Node.js): {version.Error.Description}");
        return false;
    }

    //ძველი ვერსიები git-დან აღდგება, ამიტომ package-ფაილები დაკომიტებული უნდა იყოს
    private bool CheckPackageFilesAreCommitted(string frontFolder)
    {
        Result<string> status = _commands.GetGitStatus(frontFolder, PackageFileNames);
        if (status.IsFailure)
        {
            WriteError(
                $"git status of {frontFolder} failed: the old package files are kept by git, so the front must be in a git working tree. {status.Error.Description}");
            return false;
        }

        if (string.IsNullOrWhiteSpace(status.Value))
        {
            return true;
        }

        WriteError(
            $"package.json or package-lock.json of {frontFolder} has uncommitted changes: commit or undo them first{Environment.NewLine}{status.Value.TrimEnd()}");
        return false;
    }

    private bool CheckPackageNames(List<FrontPackageDependency> dependencies)
    {
        List<string> invalidNames =
            [.. dependencies.Where(x => !FrontPackageVersions.IsValidPackageName(x.Name)).Select(x => x.Name)];
        if (invalidNames.Count == 0)
        {
            return true;
        }

        WriteError($"package.json has invalid npm package names: {string.Join(", ", invalidNames)}");
        return false;
    }

    //შაბლონის პაკეტების ვერსიები (სახელი → ვერსიის აღწერა); შეცდომაზე null
    private Dictionary<string, string>? CreateTemplate(string templateParentFolder, string templateProjectName,
        bool useEslint)
    {
        Directory.CreateDirectory(templateParentFolder);
        if (!RunStep($"npm create vite@latest {templateProjectName} ({(useEslint ? "react-ts, ESLint" : "react-ts")})",
                templateParentFolder,
                () => _commands.CreateViteProject(templateParentFolder, templateProjectName, useEslint)))
        {
            return null;
        }

        string fileName = Path.Combine(templateParentFolder, templateProjectName, FrontPackageJsonFile.FileName);
        if (File.Exists(fileName))
        {
            return FrontPackageJsonFile.ReadSpecs(File.ReadAllText(fileName));
        }

        WriteError($"create-vite did not create {fileName}");
        return null;
    }

    private static FrontWorkPackageJson CreateWorkCopy(string frontFolder, string workFolder, string projectJson,
        Dictionary<string, string> templateSpecs)
    {
        Console.WriteLine($"Copying {frontFolder} to {workFolder}");
        FrontFolderCopier.Copy(frontFolder, workFolder);
        FrontWorkPackageJson workPackageJson = FrontPackageJsonFile.CreateWorkPackageJson(projectJson, templateSpecs);
        File.WriteAllText(Path.Combine(workFolder, FrontPackageJsonFile.FileName), workPackageJson.Json);
        return workPackageJson;
    }

    //ჯერ შაბლონის ვერსიები, მერე დანარჩენი პაკეტები ვერსიის გარეშე: npm მათთვის ბოლო ვერსიას იღებს და peer-
    //დამოკიდებულებებს უკვე დაყენებულ პაკეტებთან ამოწმებს (კონფლიქტზე ERESOLVE-ით ჩერდება)
    private bool InstallPackages(string workFolder, FrontWorkPackageJson workPackageJson)
    {
        return RunStep("npm install", workFolder, () => _commands.Install(workFolder)) &&
               InstallWithoutVersions(workFolder, workPackageJson.Dependencies, false) &&
               InstallWithoutVersions(workFolder, workPackageJson.DevDependencies, true);
    }

    private bool InstallWithoutVersions(string workFolder, List<string> packageNames, bool saveDev)
    {
        return packageNames.Count == 0 ||
               RunStep($"npm install{(saveDev ? " --save-dev" : string.Empty)} {string.Join(' ', packageNames)}",
                   workFolder, () => _commands.InstallPackages(workFolder, packageNames, saveDev));
    }

    //build და ტესტები (თუ test სკრიპტი არის) სავალდებულოა
    private EFrontChecksResult RunChecks(string workFolder, string projectJson, List<string> checks)
    {
        if (!RunStep("npm run build", workFolder, () => _commands.RunScript(workFolder, BuildScript)))
        {
            return EFrontChecksResult.Failed;
        }

        checks.Add("build OK");
        if (!FrontPackageJsonFile.HasScript(projectJson, TestScript))
        {
            checks.Add("no test script");
        }
        else if (RunStep("npm run test", workFolder, () => _commands.RunScript(workFolder, TestScript)))
        {
            checks.Add("tests OK");
        }
        else
        {
            return EFrontChecksResult.Failed;
        }

        return RunLint(workFolder, projectJson, checks);
    }

    //lint-ის ჩავარდნა გადატანას არ აჩერებს: ახალი წესები (მაგალითად eslint-plugin-react-hooks-ის) ძველ კოდზე შეცდომებს
    //პოულობს, ეს კი აპის გაფუჭება არ არის. გადატანის კითხვის ნაგულისხმევი პასუხი მაშინ "არა"-ა
    private EFrontChecksResult RunLint(string workFolder, string projectJson, List<string> checks)
    {
        if (!FrontPackageJsonFile.HasScript(projectJson, LintScript))
        {
            checks.Add("no lint script");
            return EFrontChecksResult.Passed;
        }

        Console.WriteLine($"> npm run lint ({workFolder})");
        Result result = _commands.RunScript(workFolder, LintScript);
        if (result.IsSuccess)
        {
            checks.Add("lint OK");
            return EFrontChecksResult.Passed;
        }

        StShared.WriteWarningLine($"{result.Error.Description}: lint is only reported, the new versions can be applied",
            true, _logger);
        checks.Add("lint FAILED");
        return EFrontChecksResult.PassedLintFailed;
    }

    private void WriteReport(string frontFolder, string templateFolder, string workFolder,
        List<FrontPackageDependency> projectDependencies, Dictionary<string, string> templateSpecs, List<string> checks)
    {
        List<FrontPackageDependency> newDependencies =
            FrontPackageJsonFile.ReadDependencies(
                File.ReadAllText(Path.Combine(workFolder, FrontPackageJsonFile.FileName)));
        HashSet<string> projectPackageNames = [.. projectDependencies.Select(x => x.Name)];
        List<string> templateOnlyPackages =
        [
            .. templateSpecs.Where(x => !projectPackageNames.Contains(x.Key)).Select(x => $"{x.Key} {x.Value}")
        ];
        FrontNpmPackagesReport.Write(FrontPackageVersionChange.Compare(projectDependencies, newDependencies),
            templateOnlyPackages, FrontTemplateFilesComparer.Compare(templateFolder, frontFolder),
            GetJavaScriptSdkLine(frontFolder), $"Checks of the work copy: {string.Join(", ", checks)}");
    }

    //SDK მხოლოდ ანგარიშშია: მისი შეცვლა publish-ს ეხება (esproj-ის BuildCommand), რომელსაც ინსტრუმენტი ვერ ამოწმებს
    private string GetJavaScriptSdkLine(string frontFolder)
    {
        (string EsprojFileName, string? Version)? current;
        try
        {
            current = JavaScriptSdkVersions.ReadCurrentVersion(frontFolder);
        }
        catch (XmlException e)
        {
            return $"JavaScript SDK: the .esproj cannot be read: {e.Message}";
        }

        if (current is null)
        {
            return "JavaScript SDK: the front has no .esproj file";
        }

        return
            $"JavaScript SDK of {current.Value.EsprojFileName}: {current.Value.Version ?? "no version"}{GetLatestJavaScriptSdkText(current.Value.Version)}";
    }

    //მიმდინარე ვერსიის შემდეგ დასაწერი ტექსტი: ბოლო ვერსია, ან რატომ არ ჩანს ის
    private string GetLatestJavaScriptSdkText(string? currentVersion)
    {
        Result<string> versionsJson = _commands.GetJavaScriptSdkVersionsJson();
        if (versionsJson.IsFailure)
        {
            return $", the latest version is unknown ({versionsJson.Error.Description})";
        }

        string? latestVersion;
        try
        {
            latestVersion = JavaScriptSdkVersions.SelectLatestStableVersion(versionsJson.Value);
        }
        catch (JsonException e)
        {
            return $", the latest version is unknown ({e.Message})";
        }

        if (latestVersion is null)
        {
            return ", the latest version is unknown (NuGet returned no version)";
        }

        return string.Equals(latestVersion, currentVersion, StringComparison.OrdinalIgnoreCase)
            ? " (the latest)"
            : $", latest {latestVersion} (the .esproj is not changed)";
    }

    private bool Apply(string workFolder, string frontFolder, string workRoot)
    {
        foreach (string fileName in PackageFileNames)
        {
            File.Copy(Path.Combine(workFolder, fileName), Path.Combine(frontFolder, fileName), true);
        }

        Console.WriteLine($"package.json and package-lock.json are copied to {frontFolder}");
        if (!RunStep("npm ci", frontFolder, () => _commands.CleanInstall(frontFolder)))
        {
            WriteError(
                $"node_modules of {frontFolder} is not updated: stop the programs that use it (Visual Studio, the dev server) and run npm ci there. To go back to the old versions: git checkout -- package.json package-lock.json, then npm ci");
            return false;
        }

        if (!RunStep("npm run build", frontFolder, () => _commands.RunScript(frontFolder, BuildScript)))
        {
            return false;
        }

        DeleteFolder(workRoot);
        StShared.WriteSuccessMessage(
            $"The npm packages of {frontFolder} are updated: commit package.json and package-lock.json with the git sync of the front");
        return true;
    }

    private bool RunStep(string description, string folder, Func<Result> step)
    {
        Console.WriteLine($"> {description} ({folder})");
        Result result = step();
        if (result.IsSuccess)
        {
            return true;
        }

        WriteError(result.Error.Description);
        return false;
    }

    //შეცდომა ერთი ადგილიდან იწერება. პაუზა აქ არ სჭირდება: მენიუ ბრძანების შემდეგ თვითონ აჩერებს
    private void WriteError(string message)
    {
        StShared.WriteErrorLine(message, true, _logger, false);
    }

    private static void WriteNothingChanged(string frontFolder, string workRoot)
    {
        Console.WriteLine($"Nothing is changed in {frontFolder}. The work folder stays for inspection: {workRoot}");
    }
}
