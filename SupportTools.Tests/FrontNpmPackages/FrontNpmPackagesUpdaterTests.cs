using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using LibNpmWork.FrontPackages;
using SystemTools.SharedKernel;
using Xunit;

namespace SupportTools.Tests.FrontNpmPackages;

//the front packages update over FakeFrontPackagesCommands. The front {temp}\Projects\App\AppFront\appfront uses ESLint,
//tests and the nested ReactAppCarcass clone; the template (the fake's create-vite) has react, react-dom, @eslint/js,
//eslint, typescript and vite in new versions and globals, which the front does not have; npm gives @reduxjs/toolkit
//2.16.0 and vitest 5.1.2
[Collection(ConsoleCaptureCollection.Name)]
public sealed class FrontNpmPackagesUpdaterTests : IDisposable
{
    private const string FrontPackageJson = """
                                            {
                                              "name": "appfront",
                                              "private": true,
                                              "version": "0.0.0",
                                              "type": "module",
                                              "scripts": {
                                                "dev": "vite",
                                                "build": "tsc -b && vite build",
                                                "lint": "eslint .",
                                                "preview": "vite preview",
                                                "test": "vitest run"
                                              },
                                              "dependencies": {
                                                "@reduxjs/toolkit": "^2.8.2",
                                                "react": "^19.1.0",
                                                "react-dom": "^19.1.0"
                                              },
                                              "devDependencies": {
                                                "@eslint/js": "^9.25.0",
                                                "eslint": "^9.25.0",
                                                "typescript": "~5.8.3",
                                                "vite": "^6.3.5",
                                                "vitest": "^4.1.12"
                                              }
                                            }

                                            """;

    private const string OldLockContent = "{ \"lockfileVersion\": 3, \"old\": true }\n";

    //written by FrontPackageJsonFile.Write, so with LF whatever the line endings of this file
    private static readonly string UpdatedPackageJson = """
                                                        {
                                                          "name": "appfront",
                                                          "private": true,
                                                          "version": "0.0.0",
                                                          "type": "module",
                                                          "scripts": {
                                                            "dev": "vite",
                                                            "build": "tsc -b && vite build",
                                                            "lint": "eslint .",
                                                            "preview": "vite preview",
                                                            "test": "vitest run"
                                                          },
                                                          "dependencies": {
                                                            "@reduxjs/toolkit": "^2.16.0",
                                                            "react": "^19.3.1",
                                                            "react-dom": "^19.3.1"
                                                          },
                                                          "devDependencies": {
                                                            "@eslint/js": "^10.0.1",
                                                            "eslint": "^10.17.0",
                                                            "typescript": "~6.0.3",
                                                            "vite": "^8.4.3",
                                                            "vitest": "^5.1.2"
                                                          }
                                                        }

                                                        """.ReplaceLineEndings("\n");

    private readonly FakeFrontPackagesCommands _commands = new();
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly string _frontFolder;
    private readonly TextWriter _originalConsoleOutput;
    private readonly List<(string Question, bool DefaultValue)> _questions = [];
    private readonly string _tempFolder = Path.Combine(Path.GetTempPath(), $"FrontUpdaterTests_{Guid.NewGuid():N}");
    private readonly string _workFolder;
    private readonly string _workRoot;
    private bool _answer = true;

    public FrontNpmPackagesUpdaterTests()
    {
        _frontFolder = Path.Combine(_tempFolder, "Projects", "App", "AppFront", "appfront");
        _workRoot = Path.Combine(_tempFolder, "Temp", "FrontNpmPackagesUpdate", "App");
        _workFolder = Path.Combine(_workRoot, "Work", "appfront");
        WriteFrontFile("package.json", FrontPackageJson);
        WriteFrontFile("package-lock.json", OldLockContent);
        WriteFrontFile("eslint.config.js", "export default [];\r\n");
        WriteFrontFile("tsconfig.json", "{ \"files\": [\"src\"] }\n");
        WriteFrontFile("appfront.esproj",
            "<Project Sdk=\"Microsoft.VisualStudio.JavaScript.SDK/1.0.3173152\"></Project>");
        WriteFrontFile(@"src\main.tsx", "main");
        WriteFrontFile(@"src\appcarcass\carcass.ts", "carcass");
        WriteFrontFile(@"src\appcarcass\.git\HEAD", "ref: refs/heads/master");
        WriteFrontFile(@"node_modules\react\index.js", "react");
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        GitTestRepositories.DeleteFolder(_tempFolder);
    }

    [Fact]
    public void Run_WhenEverythingPasses_AppliesTheNewVersionsAndDeletesTheWorkFolder()
    {
        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.True(result);
        Assert.Equal([
            "npm --version",
            $"git status package.json package-lock.json @ {_frontFolder}",
            $"create vite appfront --eslint @ {Path.Combine(_workRoot, "Template")}",
            $"npm install @ {_workFolder}",
            $"npm install @reduxjs/toolkit @ {_workFolder}",
            $"npm install --save-dev vitest @ {_workFolder}",
            $"npm run build @ {_workFolder}",
            $"npm run test @ {_workFolder}",
            $"npm run lint @ {_workFolder}",
            "sdk versions",
            $"npm ci @ {_frontFolder}",
            $"npm run build @ {_frontFolder}"
        ], _commands.Calls);
        Assert.Equal([($"Apply the new package versions to {_frontFolder}?", true)], _questions);
        Assert.Equal(UpdatedPackageJson, ReadFrontFile("package.json"));
        Assert.Equal(_commands.LastLockContent, ReadFrontFile("package-lock.json"));
        Assert.False(Directory.Exists(_workRoot));
        Assert.Contains("The npm packages of", _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    //every step is announced with its folder before it runs
    [Fact]
    public void Run_WhenEverythingPasses_AnnouncesEveryStep()
    {
        // Act
        CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        string[] lines = _consoleOutput.ToString().Split(Environment.NewLine);
        Assert.Equal([
            $"> npm create vite@latest appfront (react-ts, ESLint) ({Path.Combine(_workRoot, "Template")})",
            $"> npm install ({_workFolder})",
            $"> npm install @reduxjs/toolkit ({_workFolder})",
            $"> npm install --save-dev vitest ({_workFolder})",
            $"> npm run build ({_workFolder})",
            $"> npm run test ({_workFolder})",
            $"> npm run lint ({_workFolder})",
            $"> npm ci ({_frontFolder})",
            $"> npm run build ({_frontFolder})"
        ], lines.Where(x => x.StartsWith("> ", StringComparison.Ordinal)));
        Assert.Contains("npm 11.5.1", lines);
        Assert.Contains($"Copying {_frontFolder} to {_workFolder}", lines);
        Assert.Contains($"package.json and package-lock.json are copied to {_frontFolder}", lines);
    }

    //the report before the question: every version, the template packages and files that the front lacks or has
    //otherwise, the JavaScript SDK and the checks
    [Fact]
    public void Run_WhenEverythingPasses_ReportsBeforeTheQuestion()
    {
        // Arrange
        _answer = false;

        // Act
        CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        string output = _consoleOutput.ToString();
        Assert.Contains("Package versions: 8 changed (5 major), 0 unchanged", output, StringComparison.Ordinal);
        Assert.Contains("  @reduxjs/toolkit: ^2.8.2 -> ^2.16.0" + Environment.NewLine, output,
            StringComparison.Ordinal);
        Assert.Contains("  vitest: ^4.1.12 -> ^5.1.2 (major)", output, StringComparison.Ordinal);
        Assert.Contains("  typescript: ~5.8.3 -> ~6.0.3 (major)", output, StringComparison.Ordinal);
        Assert.Contains("Template packages that the front does not have (not added): globals ^17.15.0", output,
            StringComparison.Ordinal);
        Assert.Contains("Template files that differ in the front (not changed): tsconfig.json", output,
            StringComparison.Ordinal);
        Assert.Contains("Template files that the front does not have (not added): vite.config.ts", output,
            StringComparison.Ordinal);
        Assert.Contains(
            "JavaScript SDK of appfront.esproj: 1.0.3173152, latest 1.0.3600000 (the .esproj is not changed)", output,
            StringComparison.Ordinal);
        Assert.Contains("Checks of the work copy: build OK, tests OK, lint OK", output, StringComparison.Ordinal);
        Assert.DoesNotContain("Unchanged:", output, StringComparison.Ordinal);
    }

    //the work copy has the code (the nested clone too) without installed packages and .git, and the new versions
    [Fact]
    public void Run_WhenUserAnswersNo_ChangesNothingAndKeepsTheWorkCopy()
    {
        // Arrange
        _answer = false;

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.True(result);
        Assert.Equal(FrontPackageJson, ReadFrontFile("package.json"));
        Assert.Equal(OldLockContent, ReadFrontFile("package-lock.json"));
        Assert.DoesNotContain(_commands.Calls, x => x.StartsWith("npm ci", StringComparison.Ordinal));
        Assert.Equal(UpdatedPackageJson, File.ReadAllText(Path.Combine(_workFolder, "package.json")));
        Assert.Equal("main", File.ReadAllText(Path.Combine(_workFolder, "src", "main.tsx")));
        Assert.Equal("carcass", File.ReadAllText(Path.Combine(_workFolder, "src", "appcarcass", "carcass.ts")));
        Assert.False(Directory.Exists(Path.Combine(_workFolder, "src", "appcarcass", ".git")));
        Assert.False(Directory.Exists(Path.Combine(_workFolder, "node_modules")));
        Assert.Contains($"Nothing is changed in {_frontFolder}. The work folder stays for inspection: {_workRoot}",
            _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    //oxlint is the default of create-vite: the ESLint variant only for a front that uses ESLint
    [Fact]
    public void Run_WhenFrontDoesNotUseEslint_CreatesTheDefaultTemplate()
    {
        // Arrange
        WriteFrontFile("package.json", """
                                       {
                                         "scripts": { "build": "vite build" },
                                         "dependencies": { "react": "^19.1.0" }
                                       }
                                       """);
        _answer = false;

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.True(result);
        Assert.Contains($"create vite appfront @ {Path.Combine(_workRoot, "Template")}", _commands.Calls);
        Assert.Contains($"> npm create vite@latest appfront (react-ts) ({Path.Combine(_workRoot, "Template")})",
            _consoleOutput.ToString(), StringComparison.Ordinal);
        Assert.Contains("Checks of the work copy: build OK, no test script, no lint script", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    //a front with template packages only installs nothing without a version
    [Fact]
    public void Run_WhenFrontHasTemplatePackagesOnly_InstallsOnlyTheTemplateVersions()
    {
        // Arrange
        WriteFrontFile("package.json", """
                                       {
                                         "scripts": { "build": "vite build" },
                                         "dependencies": { "react": "^19.3.1" },
                                         "devDependencies": { "vite": "^7.0.4" }
                                       }
                                       """);
        _answer = false;

        // Act
        CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.DoesNotContain(_commands.Calls,
            x => x.StartsWith("npm install ", StringComparison.Ordinal) &&
                 !x.StartsWith("npm install @ ", StringComparison.Ordinal));
        string output = _consoleOutput.ToString();
        Assert.Contains("Package versions: 1 changed (1 major), 1 unchanged", output, StringComparison.Ordinal);
        Assert.Contains("Unchanged: react", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Run_WhenBuildFails_ChangesNothingAndAsksNothing()
    {
        // Arrange
        _commands.FailingCalls.Add($"npm run build @ {_workFolder}");

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.Empty(_questions);
        Assert.DoesNotContain($"npm run test @ {_workFolder}", _commands.Calls);
        Assert.Equal(FrontPackageJson, ReadFrontFile("package.json"));
        Assert.True(Directory.Exists(_workFolder));
        string output = _consoleOutput.ToString();
        Assert.Contains($"[ERROR] npm run build @ {_workFolder} failed", output, StringComparison.Ordinal);
        Assert.Contains($"Nothing is changed in {_frontFolder}", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Run_WhenTestsFail_ChangesNothingAndAsksNothing()
    {
        // Arrange
        _commands.FailingCalls.Add($"npm run test @ {_workFolder}");

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.Empty(_questions);
        Assert.DoesNotContain($"npm run lint @ {_workFolder}", _commands.Calls);
        Assert.Equal(FrontPackageJson, ReadFrontFile("package.json"));
    }

    //lint is only reported: the question is asked with "no" as the default
    [Fact]
    public void Run_WhenLintFails_AsksWithNoAsTheDefault()
    {
        // Arrange
        _commands.FailingCalls.Add($"npm run lint @ {_workFolder}");

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.True(result);
        Assert.Equal([($"Apply the new package versions to {_frontFolder}?", false)], _questions);
        Assert.Equal(UpdatedPackageJson, ReadFrontFile("package.json"));
        string output = _consoleOutput.ToString();
        Assert.Contains(
            $"[warning] npm run lint @ {_workFolder} failed: lint is only reported, the new versions can be applied",
            output, StringComparison.Ordinal);
        Assert.Contains("Checks of the work copy: build OK, tests OK, lint FAILED", output, StringComparison.Ordinal);
    }

    //npm stops on a peer conflict (ERESOLVE): the reason is on the screen, nothing is changed
    [Fact]
    public void Run_WhenInstallWithoutVersionsFails_ChangesNothingAndKeepsTheWorkFolder()
    {
        // Arrange
        _commands.FailingCalls.Add($"npm install --save-dev vitest @ {_workFolder}");

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.Empty(_questions);
        Assert.DoesNotContain(_commands.Calls, x => x.StartsWith("npm run", StringComparison.Ordinal));
        Assert.Equal(FrontPackageJson, ReadFrontFile("package.json"));
        Assert.True(Directory.Exists(_workFolder));
    }

    [Fact]
    public void Run_WhenCreateViteFails_StopsBeforeCopyingTheFront()
    {
        // Arrange
        _commands.FailingCalls.Add($"create vite appfront --eslint @ {Path.Combine(_workRoot, "Template")}");

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.False(Directory.Exists(_workFolder));
        Assert.DoesNotContain("create-vite did not create", _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Run_WhenTemplateHasNoPackageJson_Stops()
    {
        // Arrange
        _commands.TemplatePackageJson = null;

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.Contains($"create-vite did not create {Path.Combine(_workRoot, "Template", "appfront", "package.json")}",
            _consoleOutput.ToString(), StringComparison.Ordinal);
        Assert.False(Directory.Exists(_workFolder));
    }

    //the old versions are kept by git, so changed package files stop the update before anything is created
    [Fact]
    public void Run_WhenPackageFilesHaveUncommittedChanges_StopsBeforeCreatingAnything()
    {
        // Arrange
        _commands.GitStatus = " M AppFront/appfront/package.json\n";

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.Equal(["npm --version", $"git status package.json package-lock.json @ {_frontFolder}"], _commands.Calls);
        Assert.False(Directory.Exists(_workRoot));
        Assert.Contains("has uncommitted changes: commit or undo them first", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Run_WhenFrontIsNotInAGitWorkingTree_Stops()
    {
        // Arrange
        _commands.GitStatus = Error.Problem("FakeCallFailed", "not a git repository");

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.False(Directory.Exists(_workRoot));
        Assert.Contains("the front must be in a git working tree. not a git repository", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Run_WhenNpmDoesNotWork_StopsAtOnce()
    {
        // Arrange
        _commands.NpmVersion = Error.Problem("FakeCallFailed", "npm.cmd cannot be started");

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.Equal(["npm --version"], _commands.Calls);
        Assert.Contains("npm does not work (install Node.js): npm.cmd cannot be started", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Run_WhenPackageJsonDoesNotExist_StopsWithoutCommands()
    {
        // Arrange
        File.Delete(Path.Combine(_frontFolder, "package.json"));

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.Empty(_commands.Calls);
        Assert.Contains($"{Path.Combine(_frontFolder, "package.json")} does not exist", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Run_WhenPackageJsonHasNoBuildScript_StopsWithoutCommands()
    {
        // Arrange
        WriteFrontFile("package.json", """{ "scripts": { "dev": "vite" } }""");

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.Empty(_commands.Calls);
        Assert.Contains("has no build script", _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Run_WhenPackageJsonIsNotJson_ReportsTheError()
    {
        // Arrange
        WriteFrontFile("package.json", "not json");

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.Contains($"The npm packages of {_frontFolder} are not updated: ", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    //a name that could change the command line of npm.cmd never reaches it
    [Fact]
    public void Run_WhenPackageNameIsInvalid_StopsBeforeCreatingAnything()
    {
        // Arrange
        WriteFrontFile("package.json", """
                                       {
                                         "scripts": { "build": "vite build" },
                                         "dependencies": { "bad&name": "^1.0.0", "react": "^19.1.0" },
                                         "devDependencies": { "worse name": "^1.0.0" }
                                       }
                                       """);

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.False(Directory.Exists(_workRoot));
        Assert.Contains("package.json has invalid npm package names: bad&name, worse name", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    //a file in place of the work folder: the folders cannot be created
    [Fact]
    public void Run_WhenWorkFolderCannotBeCreated_ReportsTheError()
    {
        // Arrange
        Directory.CreateDirectory(Path.GetDirectoryName(_workRoot)!);
        File.WriteAllText(_workRoot, "a file");

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.Contains($"The npm packages of {_frontFolder} are not updated: ", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    //a read-only package.json cannot be replaced
    [Fact]
    public void Run_WhenPackageJsonOfTheFrontIsReadOnly_ReportsTheError()
    {
        // Arrange
        File.SetAttributes(Path.Combine(_frontFolder, "package.json"), FileAttributes.ReadOnly);

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.Equal(FrontPackageJson, ReadFrontFile("package.json"));
        Assert.DoesNotContain($"npm ci @ {_frontFolder}", _commands.Calls);
        Assert.Contains($"The npm packages of {_frontFolder} are not updated: ", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    //npm ci fails when a running program holds node_modules: the files are copied, the way back is told
    [Fact]
    public void Run_WhenCleanInstallFails_TellsHowToGoBack()
    {
        // Arrange
        _commands.FailingCalls.Add($"npm ci @ {_frontFolder}");

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.Equal(UpdatedPackageJson, ReadFrontFile("package.json"));
        Assert.DoesNotContain($"npm run build @ {_frontFolder}", _commands.Calls);
        Assert.True(Directory.Exists(_workRoot));
        Assert.Contains("git checkout -- package.json package-lock.json, then npm ci", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Run_WhenBuildOfTheFrontFails_KeepsTheWorkFolder()
    {
        // Arrange
        _commands.FailingCalls.Add($"npm run build @ {_frontFolder}");

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.False(result);
        Assert.True(Directory.Exists(_workRoot));
    }

    //every run starts from an empty work folder
    [Fact]
    public void Run_WhenWorkFolderIsLeftFromAnEarlierRun_StartsFromAnEmptyOne()
    {
        // Arrange
        string oldFile = Path.Combine(_workRoot, "Work", "appfront", "old.txt");
        Directory.CreateDirectory(Path.GetDirectoryName(oldFile)!);
        File.WriteAllText(oldFile, "old");
        File.SetAttributes(oldFile, FileAttributes.ReadOnly);
        _answer = false;

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.True(result);
        Assert.False(File.Exists(oldFile));
    }

    [Fact]
    public void Run_WhenNuGetDoesNotAnswer_ReportsTheSdkWithoutTheLatestVersion()
    {
        // Arrange
        _commands.SdkVersionsJson = Error.Problem("FakeCallFailed", "NuGet is not reachable");
        _answer = false;

        // Act
        CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.Contains(
            "JavaScript SDK of appfront.esproj: 1.0.3173152, the latest version is unknown (NuGet is not reachable)",
            _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"versions":["1.0.3173152"]}""", "JavaScript SDK of appfront.esproj: 1.0.3173152 (the latest)")]
    [InlineData("""{"versions":[]}""",
        "JavaScript SDK of appfront.esproj: 1.0.3173152, the latest version is unknown (NuGet returned no version)")]
    [InlineData("not json", "JavaScript SDK of appfront.esproj: 1.0.3173152, the latest version is unknown (")]
    public void Run_WhenNuGetAnswers_ComparesTheSdkWithTheLatestVersion(string versionsJson, string expected)
    {
        // Arrange
        _commands.SdkVersionsJson = versionsJson;
        _answer = false;

        // Act
        CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.Contains(expected, _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Run_WhenSdkOfTheEsprojHasNoVersion_ReportsIt()
    {
        // Arrange
        WriteFrontFile("appfront.esproj", "<Project Sdk=\"Microsoft.VisualStudio.JavaScript.SDK\"></Project>");
        _answer = false;

        // Act
        CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.Contains(
            "JavaScript SDK of appfront.esproj: no version, latest 1.0.3600000 (the .esproj is not changed)",
            _consoleOutput.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Run_WhenFrontHasNoEsproj_ReportsIt()
    {
        // Arrange
        File.Delete(Path.Combine(_frontFolder, "appfront.esproj"));
        _answer = false;

        // Act
        CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.Contains("JavaScript SDK: the front has no .esproj file", _consoleOutput.ToString(),
            StringComparison.Ordinal);
        Assert.DoesNotContain("sdk versions", _commands.Calls);
    }

    [Fact]
    public void Run_WhenEsprojIsNotXml_ReportsItAndGoesOn()
    {
        // Arrange
        WriteFrontFile("appfront.esproj", "not xml");
        _answer = false;

        // Act
        bool result = CreateSut().Run(_frontFolder, "appfront", _workRoot);

        // Assert
        Assert.True(result);
        Assert.Contains("JavaScript SDK: the .esproj cannot be read: ", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    private FrontNpmPackagesUpdater CreateSut()
    {
        return new FrontNpmPackagesUpdater(null, _commands, (question, defaultValue) =>
        {
            _questions.Add((question, defaultValue));
            return _answer;
        });
    }

    private void WriteFrontFile(string relativePath, string content)
    {
        string filePath = Path.Combine(_frontFolder, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        File.WriteAllText(filePath, content);
    }

    private string ReadFrontFile(string relativePath)
    {
        return File.ReadAllText(Path.Combine(_frontFolder, relativePath));
    }
}
