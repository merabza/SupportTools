using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text;
using SystemTools.SharedKernel;

namespace LibNpmWork.FrontPackages;

//Update Front Npm Packages-ის გარე ბრძანებები. npm-ისა და create-vite-ის გამოტანა (install, build, test, lint) კონსოლზე
//პირდაპირ, ხაზ-ხაზ გადის, რომ წუთობით მიმდინარე install-ის მსვლელობა და build-ის შეცდომები ჩანდეს; npm --version-ისა
//და git status-ის გამოტანა კი შედეგში ბრუნდება. არგუმენტები ArgumentList-ით გადაეცემა და სტანდარტული შესასვლელი
//დახურულია, ამიტომ არც npm და არც create-vite არაფერს ეკითხება. Windows-ზე npm.cmd-ის არგუმენტები cmd.exe-ზე გადის,
//ამიტომ პაკეტის სახელებს FrontNpmPackagesUpdater წინასწარ ამოწმებს
public sealed class FrontPackagesCommands : IFrontPackagesCommands
{
    private const string Git = "git";

    private const string JavaScriptSdkVersionsAddress =
        "https://api.nuget.org/v3-flatcontainer/microsoft.visualstudio.javascript.sdk/index.json";

    private static readonly string[] VersionArguments = ["--version"];
    private static readonly string[] InstallArguments = ["install", "--no-audit", "--no-fund"];
    private static readonly string[] CleanInstallArguments = ["ci", "--no-audit", "--no-fund"];

    private readonly Func<HttpClient> _createHttpClient;
    private readonly string _npm;

    //HttpClient-ს გამომძახებელი ქმნის (SupportTools-ში IHttpClientFactory), რომ ამ ბიბლიოთეკას Microsoft.Extensions.Http
    //არ დასჭირდეს
    public FrontPackagesCommands(Func<HttpClient> createHttpClient) : this(createHttpClient,
        OperatingSystem.IsWindows())
    {
    }

    //isWindows ტესტებისთვისაა პარამეტრად გამოტანილი
    // ReSharper disable once ConvertToPrimaryConstructor
    internal FrontPackagesCommands(Func<HttpClient> createHttpClient, bool isWindows)
    {
        _createHttpClient = createHttpClient;
        _npm = FindInPath(GetNpmFileName(isWindows), Environment.GetEnvironmentVariable("PATH"));
    }

    public Result<string> GetNpmVersion()
    {
        Result<string> result = RunCaptured(_npm, VersionArguments);
        return result.IsFailure ? result.Error : result.Value.Trim();
    }

    public Result<string> GetGitStatus(string folder, IReadOnlyList<string> fileNames)
    {
        return RunCaptured(Git, CreateGitStatusArguments(folder, fileNames));
    }

    public Result CreateViteProject(string parentFolder, string projectName, bool useEslint)
    {
        return RunShown(parentFolder, CreateViteArguments(projectName, useEslint));
    }

    public Result Install(string folder)
    {
        return RunShown(folder, InstallArguments);
    }

    public Result InstallPackages(string folder, IReadOnlyList<string> packageNames, bool saveDev)
    {
        return RunShown(folder, CreateInstallPackagesArguments(packageNames, saveDev));
    }

    public Result CleanInstall(string folder)
    {
        return RunShown(folder, CleanInstallArguments);
    }

    public Result RunScript(string folder, string scriptName)
    {
        return RunShown(folder, ["run", scriptName]);
    }

    public Result<string> GetJavaScriptSdkVersionsJson()
    {
        try
        {
            using HttpClient client = _createHttpClient();
            client.Timeout = TimeSpan.FromSeconds(30);
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(JavaScriptSdkVersionsAddress));
            using HttpResponseMessage response = client.Send(request);
            if (!response.IsSuccessStatusCode)
            {
                return Error.Problem("JavaScriptSdkVersionsNotRead",
                    $"{JavaScriptSdkVersionsAddress} answered {response.StatusCode}");
            }

            using var reader = new StreamReader(response.Content.ReadAsStream(), Encoding.UTF8);
            return reader.ReadToEnd();
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException
                                      or InvalidOperationException or NotSupportedException)
        {
            return Error.Problem("JavaScriptSdkVersionsNotRead", $"{JavaScriptSdkVersionsAddress}: {e.Message}");
        }
    }

    internal static string GetNpmFileName(bool isWindows)
    {
        return isWindows ? "npm.cmd" : "npm";
    }

    //npm.cmd სრული გზით უნდა გაეშვას: მხოლოდ სახელით გაშვებისას cmd.exe-ში %~dp0 მიმდინარე ფოლდერია და npm.cmd თავის
    //npm-cli.js-ს იქ ეძებს (Cannot find module ...\node_modules\npm\bin\npm-cli.js). PATH-ში ვერ მოძებნილი სახელი
    //უცვლელად ბრუნდება და მისი გაშვების შეცდომა შედეგში ჩანს
    internal static string FindInPath(string fileName, string? pathVariable)
    {
        if (string.IsNullOrEmpty(pathVariable))
        {
            return fileName;
        }

        foreach (string folder in pathVariable.Split(Path.PathSeparator,
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string candidate = Path.Combine(folder.Trim('"'), fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return fileName;
    }

    //npm create = npm init <initializer>: "--"-ის შემდეგ არგუმენტები create-vite-ს გადაეცემა. --yes create-vite-ის
    //ჩამოტვირთვის კითხვას აცილებს, --no-interactive და --no-immediate კი create-vite-ის კითხვებსა და პროექტის
    //დაყენება-გაშვებას. --eslint oxlint-ის ნაცვლად ESLint-ის ვარიანტს ქმნის
    internal static string[] CreateViteArguments(string projectName, bool useEslint)
    {
        return useEslint
            ?
            [
                "create", "--yes", "vite@latest", projectName, "--", "--template", "react-ts", "--eslint",
                "--no-interactive", "--no-immediate"
            ]
            :
            [
                "create", "--yes", "vite@latest", projectName, "--", "--template", "react-ts", "--no-interactive",
                "--no-immediate"
            ];
    }

    internal static string[] CreateInstallPackagesArguments(IReadOnlyList<string> packageNames, bool saveDev)
    {
        return saveDev
            ? ["install", "--save-dev", "--no-audit", "--no-fund", .. packageNames]
            : ["install", "--no-audit", "--no-fund", .. packageNames];
    }

    internal static string[] CreateGitStatusArguments(string folder, IReadOnlyList<string> fileNames)
    {
        return ["-C", folder, "status", "--porcelain", "--", .. fileNames];
    }

    internal static ProcessStartInfo CreateStartInfo(string fileName, string? folder, IReadOnlyList<string> arguments)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            CreateNoWindow = true
        };
        if (folder is not null)
        {
            startInfo.WorkingDirectory = folder;
        }

        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        //npm-ის ახალი ვერსიის შეტყობინება აქ ზედმეტია
        startInfo.Environment["npm_config_update_notifier"] = "false";
        return startInfo;
    }

    //გამოტანა კონსოლზე ჩნდება; შედეგი მხოლოდ exit code-ს ასახავს (მიზეზი უკვე ეკრანზეა)
    private Result RunShown(string folder, IReadOnlyList<string> arguments)
    {
        string commandText = $"npm {string.Join(' ', arguments)}";
        try
        {
            using var process = new Process();
            process.StartInfo = CreateStartInfo(_npm, folder, arguments);
            process.OutputDataReceived += (_, e) => WriteLine(e.Data);
            process.ErrorDataReceived += (_, e) => WriteLine(e.Data);
            process.Start();
            process.StandardInput.Close();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            //უპარამეტრო WaitForExit გამოტანის ასინქრონული კითხვის დასრულებასაც ელოდება
            process.WaitForExit();
            return process.ExitCode == 0
                ? Result.Success()
                : Error.Problem("FrontCommandFailed", $"{commandText} failed (ExitCode={process.ExitCode})");
        }
        catch (Win32Exception e)
        {
            return Error.Problem("FrontCommandNotStarted", $"{commandText} cannot be started: {e.Message}");
        }
    }

    private static Result<string> RunCaptured(string fileName, IReadOnlyList<string> arguments)
    {
        string commandText = $"{fileName} {string.Join(' ', arguments)}";
        try
        {
            using var process = new Process();
            process.StartInfo = CreateStartInfo(fileName, null, arguments);
            var errorOutput = new StringBuilder();
            //stderr ასინქრონულად იკითხება, რომ სავსე pipe-ზე პროცესი არ გაიჭედოს
            process.ErrorDataReceived += (_, e) =>
            {
                if (e.Data is not null)
                {
                    errorOutput.AppendLine(e.Data);
                }
            };
            process.Start();
            process.StandardInput.Close();
            process.BeginErrorReadLine();
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode == 0)
            {
                return output;
            }

            return Error.Problem("FrontCommandFailed",
                $"{commandText} failed (ExitCode={process.ExitCode}): {errorOutput.ToString().Trim()}");
        }
        catch (Win32Exception e)
        {
            return Error.Problem("FrontCommandNotStarted", $"{commandText} cannot be started: {e.Message}");
        }
    }

    //null ნაკადის ბოლოა
    private static void WriteLine(string? line)
    {
        if (line is not null)
        {
            Console.WriteLine(line);
        }
    }
}
