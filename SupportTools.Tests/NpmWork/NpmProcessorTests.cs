using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using LibNpmWork;
using Xunit;

namespace SupportTools.Tests.NpmWork;

//the cmd command of the project creator's Vite front, over a recording runner instead of cmd and npm
[Collection(ConsoleCaptureCollection.Name)]
public sealed class NpmProcessorTests : IDisposable
{
    private readonly List<(string Command, string? Folder)> _commands = [];
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly TextWriter _originalConsoleOutput;

    public NpmProcessorTests()
    {
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
    }

    [Fact]
    public void CreatingReactAppUsingVite_WhenCommandRuns_CreatesTheReactTsProjectInTheFolder()
    {
        // Arrange
        var sut = new NpmProcessor(null, Run(true));

        // Act
        bool result = sut.CreatingReactAppUsingVite(@"C:\Projects\App\AppFront", "appfront");

        // Assert
        Assert.True(result);
        Assert.Equal([("npm init --yes vite@latest appfront -- --template=react-ts", @"C:\Projects\App\AppFront")],
            _commands);
        Assert.Equal(string.Empty, _consoleOutput.ToString());
    }

    [Fact]
    public void CreatingReactAppUsingVite_WhenCommandFails_ReportsTheErrorAndReturnsFalse()
    {
        // Arrange
        var sut = new NpmProcessor(null, Run(false));

        // Act
        bool result = sut.CreatingReactAppUsingVite(@"C:\Projects\App\AppFront", "appfront");

        // Assert
        Assert.False(result);
        Assert.Contains("[ERROR] Error When creating react app using npm", _consoleOutput.ToString(),
            StringComparison.Ordinal);
    }

    private Func<string, string?, bool> Run(bool succeeds)
    {
        return (command, folder) =>
        {
            _commands.Add((command, folder));
            return succeeds;
        };
    }
}
