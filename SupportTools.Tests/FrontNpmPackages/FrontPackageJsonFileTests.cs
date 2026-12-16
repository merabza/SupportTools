using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
using LibNpmWork.FrontPackages;
using Xunit;

namespace SupportTools.Tests.FrontNpmPackages;

public sealed class FrontPackageJsonFileTests
{
    //a package.json as npm writes it: two spaces, LF (whatever the line endings of this file), a final new line, && and
    //non-ASCII text as they are
    private static readonly string ProjectPackageJson = """
                                                        {
                                                          "name": "appfront",
                                                          "private": true,
                                                          "version": "0.0.0",
                                                          "description": "ფრონტი",
                                                          "type": "module",
                                                          "scripts": {
                                                            "dev": "vite",
                                                            "build": "tsc -b && vite build",
                                                            "test": "vitest run"
                                                          },
                                                          "dependencies": {
                                                            "@reduxjs/toolkit": "^2.8.2",
                                                            "local-lib": "file:../local-lib",
                                                            "react": "^19.1.0"
                                                          },
                                                          "devDependencies": {
                                                            "eslint": "^9.25.0",
                                                            "typescript": "~5.8.3",
                                                            "vitest": "^4.1.12"
                                                          },
                                                          "browserslist": [
                                                            "defaults"
                                                          ],
                                                          "overrides": {}
                                                        }

                                                        """.ReplaceLineEndings("\n");

    private readonly Dictionary<string, string> _templateSpecs = new()
    {
        ["react"] = "^19.3.1", ["eslint"] = "^10.17.0", ["typescript"] = "~6.0.3", ["vite"] = "^8.4.3"
    };

    [Fact]
    public void Write_WhenPackageJsonIsNotChanged_GivesBackTheSameText()
    {
        // Act
        string result = FrontPackageJsonFile.Write(JsonNode.Parse(ProjectPackageJson)!);

        // Assert
        Assert.Equal(ProjectPackageJson, result);
    }

    [Fact]
    public void ReadDependencies_WhenCalled_ReturnsBothSectionsInFileOrder()
    {
        // Act
        List<FrontPackageDependency> result = FrontPackageJsonFile.ReadDependencies(ProjectPackageJson);

        // Assert
        Assert.Equal([
            new FrontPackageDependency("dependencies", "@reduxjs/toolkit", "^2.8.2"),
            new FrontPackageDependency("dependencies", "local-lib", "file:../local-lib"),
            new FrontPackageDependency("dependencies", "react", "^19.1.0"),
            new FrontPackageDependency("devDependencies", "eslint", "^9.25.0"),
            new FrontPackageDependency("devDependencies", "typescript", "~5.8.3"),
            new FrontPackageDependency("devDependencies", "vitest", "^4.1.12")
        ], result);
    }

    [Fact]
    public void ReadDependencies_WhenSpecIsNotText_ReturnsNullSpec()
    {
        // Act
        List<FrontPackageDependency> result =
            FrontPackageJsonFile.ReadDependencies("""{ "dependencies": { "odd": 1 } }""");

        // Assert
        Assert.Equal([new FrontPackageDependency("dependencies", "odd", null)], result);
    }

    [Fact]
    public void ReadDependencies_WhenFileHasNoSections_ReturnsNothing()
    {
        // Act
        List<FrontPackageDependency> result = FrontPackageJsonFile.ReadDependencies("""{ "name": "x" }""");

        // Assert
        Assert.Empty(result);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"text\"")]
    public void ReadDependencies_WhenJsonIsNotAnObject_Throws(string json)
    {
        // Act
        var result = Assert.Throws<JsonException>(() => FrontPackageJsonFile.ReadDependencies(json));

        // Assert
        Assert.Equal("package.json is not a JSON object", result.Message);
    }

    //a package in both sections keeps the version of dependencies
    [Fact]
    public void ReadSpecs_WhenCalled_ReturnsTheVersionOfEveryTextSpec()
    {
        // Act
        Dictionary<string, string> result = FrontPackageJsonFile.ReadSpecs("""
                                                                           {
                                                                             "dependencies": { "react": "^19.3.1", "both": "^1.0.0" },
                                                                             "devDependencies": { "vite": "^8.4.3", "both": "^2.0.0", "odd": 1 }
                                                                           }
                                                                           """);

        // Assert
        Assert.Equal(new Dictionary<string, string> { ["react"] = "^19.3.1", ["both"] = "^1.0.0", ["vite"] = "^8.4.3" },
            result);
    }

    [Theory]
    [InlineData("build", true)]
    [InlineData("test", true)]
    [InlineData("lint", false)]
    public void HasScript_WhenCalled_LooksForTheScriptByName(string scriptName, bool expected)
    {
        // Act
        bool result = FrontPackageJsonFile.HasScript(ProjectPackageJson, scriptName);

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public void HasScript_WhenFileHasNoScripts_ReturnsFalse()
    {
        // Act
        bool result = FrontPackageJsonFile.HasScript("""{ "name": "x" }""", "build");

        // Assert
        Assert.False(result);
    }

    //template packages take the template version, the other registry packages leave the file to be installed without
    //a version, a file: package and every other field stay as they are
    [Fact]
    public void CreateWorkPackageJson_WhenCalled_TakesTemplateVersionsAndRemovesTheRest()
    {
        // Act
        FrontWorkPackageJson result = FrontPackageJsonFile.CreateWorkPackageJson(ProjectPackageJson, _templateSpecs);

        // Assert
        Assert.Equal("""
                     {
                       "name": "appfront",
                       "private": true,
                       "version": "0.0.0",
                       "description": "ფრონტი",
                       "type": "module",
                       "scripts": {
                         "dev": "vite",
                         "build": "tsc -b && vite build",
                         "test": "vitest run"
                       },
                       "dependencies": {
                         "local-lib": "file:../local-lib",
                         "react": "^19.3.1"
                       },
                       "devDependencies": {
                         "eslint": "^10.17.0",
                         "typescript": "~6.0.3"
                       },
                       "browserslist": [
                         "defaults"
                       ],
                       "overrides": {}
                     }

                     """.ReplaceLineEndings("\n"), result.Json);
        Assert.Equal(["@reduxjs/toolkit"], result.Dependencies);
        Assert.Equal(["vitest"], result.DevDependencies);
    }

    [Fact]
    public void CreateWorkPackageJson_WhenSpecIsNotText_KeepsThePackage()
    {
        // Act
        FrontWorkPackageJson result =
            FrontPackageJsonFile.CreateWorkPackageJson("""{ "dependencies": { "odd": 1 } }""", _templateSpecs);

        // Assert
        Assert.Contains("\"odd\": 1", result.Json, StringComparison.Ordinal);
        Assert.Empty(result.Dependencies);
        Assert.Empty(result.DevDependencies);
    }
}
