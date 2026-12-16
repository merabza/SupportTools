using System;
using System.IO;
using LibNpmWork.FrontPackages;
using Xunit;

namespace SupportTools.Tests.FrontNpmPackages;

public sealed class FrontFolderCopierTests : IDisposable
{
    private readonly string _source;
    private readonly string _target;

    private readonly string _tempFolder =
        Path.Combine(Path.GetTempPath(), $"FrontFolderCopierTests_{Guid.NewGuid():N}");

    public FrontFolderCopierTests()
    {
        _source = Path.Combine(_tempFolder, "appfront");
        _target = Path.Combine(_tempFolder, "Work", "appfront");
    }

    public void Dispose()
    {
        GitTestRepositories.DeleteFolder(_tempFolder);
    }

    //the source code is copied, the nested clone of ReactAppCarcass too, but without its .git
    [Fact]
    public void Copy_WhenCalled_CopiesTheCodeAndTheConfigurationFiles()
    {
        // Arrange
        CreateFiles("package.json", ".env.production", "eslint.config.js", "appfront.esproj", @"src\main.tsx",
            @"src\appcarcass\carcass.ts", @"public\favicon.svg", @"src\dist\keep.ts", @"src\bin\keep.ts",
            @"src\obj\keep.ts", @"src\types\package-lock.json");

        // Act
        FrontFolderCopier.Copy(_source, _target);

        // Assert
        foreach (string relativePath in new[]
                 {
                     "package.json", ".env.production", "eslint.config.js", "appfront.esproj", @"src\main.tsx",
                     @"src\appcarcass\carcass.ts", @"public\favicon.svg", @"src\dist\keep.ts", @"src\bin\keep.ts",
                     @"src\obj\keep.ts", @"src\types\package-lock.json"
                 })
        {
            Assert.True(File.Exists(Path.Combine(_target, relativePath)), relativePath);
            Assert.Equal(relativePath, File.ReadAllText(Path.Combine(_target, relativePath)));
        }
    }

    [Fact]
    public void Copy_WhenCalled_LeavesOutInstalledPackagesGitBuildOutputAndTheLockFile()
    {
        // Arrange
        CreateFiles("package-lock.json", "tsconfig.app.tsbuildinfo", ".git", @"node_modules\react\index.js",
            @"src\appcarcass\.git\HEAD", @"src\appcarcass\node_modules\x\index.js", @"src\app.tsbuildinfo",
            @"dist\index.html", @"obj\project.assets.json", @"bin\x.dll", @".vs\x.json", @"src\main.tsx");

        // Act
        FrontFolderCopier.Copy(_source, _target);

        // Assert
        Assert.Equal([Path.Combine(_target, "src")], Directory.GetDirectories(_target));
        Assert.Empty(Directory.GetFiles(_target));
        Assert.Equal([Path.Combine(_target, "src", "appcarcass")],
            Directory.GetDirectories(Path.Combine(_target, "src")));
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(_target, "src", "appcarcass")));
        Assert.Equal([Path.Combine(_target, "src", "main.tsx")], Directory.GetFiles(Path.Combine(_target, "src")));
    }

    [Fact]
    public void Copy_WhenTargetFileExists_ReplacesIt()
    {
        // Arrange
        CreateFiles(@"src\main.tsx");
        Directory.CreateDirectory(Path.Combine(_target, "src"));
        File.WriteAllText(Path.Combine(_target, "src", "main.tsx"), "old");

        // Act
        FrontFolderCopier.Copy(_source, _target);

        // Assert
        Assert.Equal(@"src\main.tsx", File.ReadAllText(Path.Combine(_target, "src", "main.tsx")));
    }

    [Theory]
    [InlineData("node_modules", false, true)]
    [InlineData("NODE_MODULES", false, true)]
    [InlineData(".git", false, true)]
    [InlineData("dist", true, true)]
    [InlineData("obj", true, true)]
    [InlineData("bin", true, true)]
    [InlineData(".vs", true, true)]
    [InlineData("dist", false, false)]
    [InlineData("src", true, false)]
    public void IsExcludedFolder_WhenCalled_ExcludesTheExpectedFolders(string folderName, bool isTopLevel,
        bool expected)
    {
        // Act
        bool result = FrontFolderCopier.IsExcludedFolder(folderName, isTopLevel);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(".git", false, true)]
    [InlineData("tsconfig.app.tsbuildinfo", false, true)]
    [InlineData("package-lock.json", true, true)]
    [InlineData("package-lock.json", false, false)]
    [InlineData("package.json", true, false)]
    public void IsExcludedFile_WhenCalled_ExcludesTheExpectedFiles(string fileName, bool isTopLevel, bool expected)
    {
        // Act
        bool result = FrontFolderCopier.IsExcludedFile(fileName, isTopLevel);

        // Assert
        Assert.Equal(expected, result);
    }

    //each file holds its own relative path, so a test can check what was copied where
    private void CreateFiles(params string[] relativePaths)
    {
        foreach (string relativePath in relativePaths)
        {
            string filePath = Path.Combine(_source, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
            File.WriteAllText(filePath, relativePath);
        }
    }
}
