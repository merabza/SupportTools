using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LibDotnetWork;
using Microsoft.Extensions.Logging;
using SystemTools.SharedKernel;
using Xunit;

namespace SupportTools.Tests;

//the started process gets the environment variables (nuget push: NUGET_API_KEY), while the console, the log and the
//error get only the program and its arguments. The process is real (cmd or sh): it writes the variable it got into a
//file or ends with an exit code. StShared is the package that SupportTools runs on
[Collection(ConsoleCaptureCollection.Name)]
public sealed class EnvironmentProcessRunnerTests : IDisposable
{
    private const string VariableName = "SUPPORTTOOLS_TESTS_SECRET";
    private const string Secret = "fake-secret-of-EnvironmentProcessRunnerTests";

    private readonly StringWriter _console = new(CultureInfo.InvariantCulture);
    private readonly string _folder = Directory.CreateTempSubdirectory("SupportToolsTests_").FullName;
    private readonly RecordingLogger _logger = new();
    private readonly TextWriter _originalConsoleOut = Console.Out;

    public EnvironmentProcessRunnerTests()
    {
        Console.SetOut(_console);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOut);
        _console.Dispose();
        Directory.Delete(_folder, true);
    }

    //the variable reaches the started process, not this one, and nothing that is written
    [Fact]
    public void RunProcess_WhenTheProgramSucceeds_GivesTheVariablesOnlyToTheProcess()
    {
        // Arrange
        string variableFile = Path.Combine(_folder, "variable.txt");
        (string programFileName, string arguments) = OperatingSystem.IsWindows()
            ? ("cmd", $"/d /c echo %{VariableName}%>\"{variableFile}\"")
            : ("sh", $"-c \"printf %s \\\"${VariableName}\\\" > '{variableFile}'\"");

        // Act
        Result result = RunProcess(programFileName, arguments);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Equal(Secret, File.ReadAllText(variableFile).Trim());
        Assert.Null(Environment.GetEnvironmentVariable(VariableName));
        Assert.Contains($"Running {programFileName} {arguments}...", _console.ToString(), StringComparison.Ordinal);
        Assert.Contains(_logger.Messages,
            m => m.Level == LogLevel.Information && m.Message == $"Running {programFileName} {arguments}...");
        AssertSecretNotWritten();
    }

    //the error line and the error of the result repeat the command, as StShared.RunProcess does, without the variables
    [Fact]
    public void RunProcess_WhenTheProgramFails_ReturnsAndWritesTheCommandWithoutTheVariables()
    {
        // Arrange
        (string programFileName, string arguments) =
            OperatingSystem.IsWindows() ? ("cmd", "/d /c exit 3") : ("sh", "-c \"exit 3\"");
        string error = $"{programFileName} {arguments} process was finished with errors. ExitCode=3";

        // Act
        Result result = RunProcess(programFileName, arguments);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal($"RunProcessError: {error}", result.Error.Description);
        Assert.Contains($"[ERROR] {error}", _console.ToString(), StringComparison.Ordinal);
        Assert.Contains(_logger.Messages, m => m.Level == LogLevel.Error && m.Message == error);
        AssertSecretNotWritten();
    }

    private Result RunProcess(string programFileName, string arguments)
    {
        return EnvironmentProcessRunner.RunProcess(true, _logger, programFileName, arguments,
            new Dictionary<string, string> { [VariableName] = Secret });
    }

    private void AssertSecretNotWritten()
    {
        Assert.DoesNotContain(Secret, _console.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(_logger.Messages, m => m.Message.Contains(Secret, StringComparison.Ordinal));
    }

    //every level is on; the text of an exception is added to the message, as in the Serilog file
    private sealed class RecordingLogger : ILogger
    {
        public List<(LogLevel Level, string Message)> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            string message = formatter(state, exception);
            Messages.Add((logLevel, exception is null ? message : $"{message}{Environment.NewLine}{exception}"));
        }
    }
}
