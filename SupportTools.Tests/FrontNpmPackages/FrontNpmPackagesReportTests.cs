using System;
using System.Globalization;
using System.IO;
using LibNpmWork.FrontPackages;
using Xunit;

namespace SupportTools.Tests.FrontNpmPackages;

[Collection(ConsoleCaptureCollection.Name)]
public sealed class FrontNpmPackagesReportTests : IDisposable
{
    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly TextWriter _originalConsoleOutput;

    public FrontNpmPackagesReportTests()
    {
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
    }

    //the counts, one line per changed package (a package that disappeared is shown as removed) and the lists
    [Fact]
    public void Write_WhenCalled_WritesTheVersionsListsSdkAndChecks()
    {
        // Act
        FrontNpmPackagesReport.Write([
                new FrontPackageVersionChange("dependencies", "react", "^19.1.0", "^19.3.1"),
                new FrontPackageVersionChange("devDependencies", "vite", "^6.3.5", "^8.4.3"),
                new FrontPackageVersionChange("devDependencies", "gone", "^1.0.0", null),
                new FrontPackageVersionChange("dependencies", "moment", "^2.30.1", "^2.30.1"),
                new FrontPackageVersionChange("dependencies", "local-lib", "file:../lib", "file:../lib")
            ], ["globals ^17.15.0", "@types/node ^26.6.12"],
            new FrontTemplateFilesComparison(["tsconfig.json"], ["vite.config.ts"]), "JavaScript SDK line",
            "Checks line");

        // Assert
        string[] expected =
        [
            string.Empty,
            "Package versions: 3 changed (1 major), 2 unchanged",
            "  react: ^19.1.0 -> ^19.3.1",
            "  vite: ^6.3.5 -> ^8.4.3 (major)",
            "  gone: ^1.0.0 -> (removed)",
            "Unchanged: moment, local-lib",
            "Template packages that the front does not have (not added): globals ^17.15.0, @types/node ^26.6.12",
            "Template files that differ in the front (not changed): tsconfig.json",
            "Template files that the front does not have (not added): vite.config.ts",
            "JavaScript SDK line",
            "Checks line",
            string.Empty
        ];
        Assert.Equal(string.Join(Environment.NewLine, expected), _consoleOutput.ToString());
    }

    //empty lists leave their lines out
    [Fact]
    public void Write_WhenNothingChangedAndTheTemplateMatches_WritesOnlyTheCountsSdkAndChecks()
    {
        // Act
        FrontNpmPackagesReport.Write([new FrontPackageVersionChange("dependencies", "react", "^19.3.1", "^19.3.1")], [],
            new FrontTemplateFilesComparison([], []), "JavaScript SDK line", "Checks line");

        // Assert
        string[] expected =
        [
            string.Empty,
            "Package versions: 0 changed (0 major), 1 unchanged",
            "Unchanged: react",
            "JavaScript SDK line",
            "Checks line",
            string.Empty
        ];
        Assert.Equal(string.Join(Environment.NewLine, expected), _consoleOutput.ToString());
    }
}
