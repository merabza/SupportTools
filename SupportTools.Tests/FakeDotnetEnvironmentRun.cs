using System.Collections.Generic;
using Microsoft.Extensions.Logging;

namespace SupportTools.Tests;

//one command of DotnetProcessor that gets environment variables (EnvironmentProcessRunner.RunProcess), as
//FakeDotnetRunner saw it
internal sealed record FakeDotnetEnvironmentRun(
    bool UseConsole,
    ILogger? Logger,
    string ProgramFileName,
    string Arguments,
    IReadOnlyDictionary<string, string> EnvironmentVariables);
