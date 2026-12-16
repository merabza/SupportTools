using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using LibNpmWork.FrontPackages;
using SystemTools.SharedKernel;

namespace SupportTools.Tests.FrontNpmPackages;

//npm, git and NuGet of the front packages update without running them. Every call is recorded as text
//("npm run build @ {folder}") and fails when that text is in FailingCalls. create-vite fails, as the real one, when its
//working folder does not exist; otherwise it writes TemplatePackageJson and
//TemplateFiles; "npm install <packages>" adds each package to its section of package.json with "^" + its
//LatestVersions entry, sorted by name as npm does; every install writes a new lock file (LastLockContent)
internal sealed class FakeFrontPackagesCommands : IFrontPackagesCommands
{
    private const string DefaultTemplatePackageJson = """
                                                      {
                                                        "name": "appfront",
                                                        "private": true,
                                                        "version": "0.0.0",
                                                        "type": "module",
                                                        "scripts": {
                                                          "dev": "vite",
                                                          "build": "tsc -b && vite build",
                                                          "lint": "eslint .",
                                                          "preview": "vite preview"
                                                        },
                                                        "dependencies": {
                                                          "react": "^19.3.1",
                                                          "react-dom": "^19.3.1"
                                                        },
                                                        "devDependencies": {
                                                          "@eslint/js": "^10.0.1",
                                                          "eslint": "^10.17.0",
                                                          "globals": "^17.15.0",
                                                          "typescript": "~6.0.3",
                                                          "vite": "^8.4.3"
                                                        }
                                                      }

                                                      """;

    private int _installCount;

    public List<string> Calls { get; } = [];

    public HashSet<string> FailingCalls { get; } = [with(StringComparer.Ordinal)];

    public Result<string> NpmVersion { get; set; } = "11.5.1";

    public Result<string> GitStatus { get; set; } = string.Empty;

    public Result<string> SdkVersionsJson { get; set; } =
        """{"versions":["1.0.3173152","1.0.3600000","1.0.3700000-preview"]}""";

    //null: create-vite succeeds but writes no package.json
    public string? TemplatePackageJson { get; set; } = DefaultTemplatePackageJson;

    private Dictionary<string, string> TemplateFiles { get; } = new(StringComparer.Ordinal)
    {
        ["eslint.config.js"] = "export default [];\n",
        ["tsconfig.json"] = "{ \"files\": [] }\n",
        ["vite.config.ts"] = "export default {};\n",
        ["README.md"] = "# template\n"
    };

    private Dictionary<string, string> LatestVersions { get; } = new(StringComparer.Ordinal)
    {
        ["@reduxjs/toolkit"] = "2.16.0", ["vitest"] = "5.1.2"
    };

    public string? LastLockContent { get; private set; }

    public Result<string> GetNpmVersion()
    {
        Calls.Add("npm --version");
        return NpmVersion;
    }

    public Result<string> GetGitStatus(string folder, IReadOnlyList<string> fileNames)
    {
        Calls.Add($"git status {string.Join(' ', fileNames)} @ {folder}");
        return GitStatus;
    }

    public Result CreateViteProject(string parentFolder, string projectName, bool useEslint)
    {
        string call = $"create vite {projectName}{(useEslint ? " --eslint" : string.Empty)} @ {parentFolder}";
        Result result = Record(call);
        if (result.IsFailure)
        {
            return result;
        }

        if (!Directory.Exists(parentFolder))
        {
            return Error.Problem("FakeCallFailed", $"{call} cannot be started: the folder does not exist");
        }

        string templateFolder = Path.Combine(parentFolder, projectName);
        Directory.CreateDirectory(templateFolder);
        if (TemplatePackageJson is not null)
        {
            File.WriteAllText(Path.Combine(templateFolder, FrontPackageJsonFile.FileName), TemplatePackageJson);
        }

        foreach ((string fileName, string content) in TemplateFiles)
        {
            File.WriteAllText(Path.Combine(templateFolder, fileName), content);
        }

        return result;
    }

    public Result Install(string folder)
    {
        Result result = Record($"npm install @ {folder}");
        if (result.IsSuccess)
        {
            WriteLock(folder);
        }

        return result;
    }

    public Result InstallPackages(string folder, IReadOnlyList<string> packageNames, bool saveDev)
    {
        Result result = Record(
            $"npm install{(saveDev ? " --save-dev" : string.Empty)} {string.Join(' ', packageNames)} @ {folder}");
        if (result.IsFailure)
        {
            return result;
        }

        string packageJsonFileName = Path.Combine(folder, FrontPackageJsonFile.FileName);
        var root = (JsonObject)JsonNode.Parse(File.ReadAllText(packageJsonFileName))!;
        string sectionName = saveDev ? FrontPackageJsonFile.DevDependencies : FrontPackageJsonFile.Dependencies;
        JsonObject section = root[sectionName] as JsonObject ?? [];
        List<KeyValuePair<string, string>> packages =
        [
            .. section.Select(x => new KeyValuePair<string, string>(x.Key, x.Value!.GetValue<string>())),
            .. packageNames.Select(x =>
                new KeyValuePair<string, string>(x, $"^{LatestVersions.GetValueOrDefault(x, "1.0.0")}"))
        ];
        var sortedSection = new JsonObject();
        foreach ((string name, string spec) in packages.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            sortedSection[name] = spec;
        }

        root[sectionName] = sortedSection;
        File.WriteAllText(packageJsonFileName, FrontPackageJsonFile.Write(root));
        WriteLock(folder);
        return result;
    }

    public Result CleanInstall(string folder)
    {
        return Record($"npm ci @ {folder}");
    }

    public Result RunScript(string folder, string scriptName)
    {
        return Record($"npm run {scriptName} @ {folder}");
    }

    public Result<string> GetJavaScriptSdkVersionsJson()
    {
        Calls.Add("sdk versions");
        return SdkVersionsJson;
    }

    private Result Record(string call)
    {
        Calls.Add(call);
        return FailingCalls.Contains(call) ? Error.Problem("FakeCallFailed", $"{call} failed") : Result.Success();
    }

    private void WriteLock(string folder)
    {
        _installCount++;
        LastLockContent = string.Create(CultureInfo.InvariantCulture,
            $"{{ \"lockfileVersion\": 3, \"install\": {_installCount} }}\n");
        File.WriteAllText(Path.Combine(folder, FrontPackageJsonFile.LockFileName), LastLockContent);
    }
}
