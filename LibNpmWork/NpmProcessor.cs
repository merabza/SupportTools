using System;
using Microsoft.Extensions.Logging;
using SystemTools.SystemToolsShared;

namespace LibNpmWork;

public sealed class NpmProcessor
{
    private readonly ILogger? _logger;
    private readonly Func<string, string?, bool> _runCmdProcess;

    public NpmProcessor(ILogger? logger) : this(logger, StShared.RunCmdProcess)
    {
    }

    //cmd-ის ბრძანების გაშვება პარამეტრადაა გამოტანილი, რომ ტესტებმა npm არ გაუშვან
    // ReSharper disable once ConvertToPrimaryConstructor
    internal NpmProcessor(ILogger? logger, Func<string, string?, bool> runCmdProcess)
    {
        _logger = logger;
        _runCmdProcess = runCmdProcess;
    }

    public bool CreatingReactAppUsingVite(string createInPath, string projectName)
    {
        if (_runCmdProcess($"npm init --yes vite@latest {projectName} -- --template=react-ts", createInPath))
        {
            return true;
        }

        StShared.WriteErrorLine("Error When creating react app using npm", true, _logger);
        return false;
    }
}
