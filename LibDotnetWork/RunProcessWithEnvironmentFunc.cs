using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using SystemTools.SharedKernel;

namespace LibDotnetWork;

//EnvironmentProcessRunner.RunProcess-ის სიგნატურა: DotnetProcessor-ის ტესტები ბრძანებას არ უშვებენ, მის არგუმენტებსა და
//გარემოს ცვლადებს იწერენ
internal delegate Result RunProcessWithEnvironmentFunc(bool useConsole, ILogger? logger, string programFileName,
    string arguments, IReadOnlyDictionary<string, string> environmentVariables);
