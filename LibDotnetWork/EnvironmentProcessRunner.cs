using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using SystemTools.SharedKernel;
using SystemTools.SystemToolsShared;
using SystemTools.SystemToolsShared.Errors;

namespace LibDotnetWork;

//StShared.RunProcess-ის მსგავსი გაშვება (გამოტანა პირდაპირ კონსოლზე მიდის, კონსოლსა და ლოგში იგივე ხაზები იწერება),
//ოღონდ პროცესი გარემოს ცვლადებსაც იღებს. ცვლადები მხოლოდ ამ პროცესს ეძლევა და მათი მნიშვნელობები (nuget push-ის
//NUGET_API_KEY) არსად იწერება: კონსოლში, ლოგსა და შეცდომაში მხოლოდ პროგრამა და არგუმენტებია
internal static class EnvironmentProcessRunner
{
    public static Result RunProcess(bool useConsole, ILogger? logger, string programFileName, string arguments,
        IReadOnlyDictionary<string, string> environmentVariables)
    {
        StShared.ConsoleWriteInformationLine(logger, useConsole, "Running {0} {1}...", programFileName, arguments);

        var startInfo = new ProcessStartInfo(programFileName, arguments) { UseShellExecute = false };
        foreach ((string name, string value) in environmentVariables)
        {
            startInfo.Environment[name] = value;
        }

        using var process = new Process();
        process.StartInfo = startInfo;
        process.Start();

        StShared.ConsoleWriteInformationLine(logger, useConsole, "Wait For Exit {0}", programFileName);
        process.WaitForExit();
        StShared.ConsoleWriteInformationLine(logger, useConsole, "{0} finished", programFileName);

        if (process.ExitCode == 0)
        {
            return Result.Success();
        }

        string errorMessage =
            $"{programFileName} {arguments} process was finished with errors. ExitCode={process.ExitCode}";
        StShared.WriteErrorLine(errorMessage, useConsole, logger);
        return Result.Failure(SystemToolsErrors.RunProcessError(errorMessage));
    }
}
