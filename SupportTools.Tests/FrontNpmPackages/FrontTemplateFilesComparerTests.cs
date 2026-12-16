using System;
using System.IO;
using LibNpmWork.FrontPackages;
using Xunit;

namespace SupportTools.Tests.FrontNpmPackages;

public sealed class FrontTemplateFilesComparerTests : IDisposable
{
    private readonly string _frontFolder;

    private readonly string _tempFolder =
        Path.Combine(Path.GetTempPath(), $"FrontTemplateFilesTests_{Guid.NewGuid():N}");

    private readonly string _templateFolder;

    public FrontTemplateFilesComparerTests()
    {
        _templateFolder = Path.Combine(_tempFolder, "Template");
        _frontFolder = Path.Combine(_tempFolder, "Front");
        Directory.CreateDirectory(_templateFolder);
        Directory.CreateDirectory(_frontFolder);
    }

    public void Dispose()
    {
        Directory.Delete(_tempFolder, true);
    }

    //line endings are no difference; package.json, the lock file, README.md, .gitignore and folders are not compared
    [Fact]
    public void Compare_WhenCalled_ListsDifferentAndMissingTopLevelFilesByName()
    {
        // Arrange
        WriteBoth("eslint.config.js", "export default [];\n", "export default [];\r\n");
        WriteBoth("tsconfig.json", "{ \"files\": [] }\n", "{ \"files\": [\"src\"] }\n");
        WriteBoth("index.html", "<html></html>\n", "<html></html>\n");
        WriteBoth("package.json", "{}\n", "{ \"name\": \"x\" }\n");
        WriteBoth("README.md", "# template\n", "# front\n");
        File.WriteAllText(Path.Combine(_templateFolder, "vite.config.ts"), "export default {};\n");
        File.WriteAllText(Path.Combine(_templateFolder, "Another.config.js"), "x\n");
        File.WriteAllText(Path.Combine(_templateFolder, "package-lock.json"), "{}\n");
        File.WriteAllText(Path.Combine(_templateFolder, ".gitignore"), "node_modules\n");
        Directory.CreateDirectory(Path.Combine(_templateFolder, "src"));
        File.WriteAllText(Path.Combine(_templateFolder, "src", "App.tsx"), "x\n");

        // Act
        FrontTemplateFilesComparison result = FrontTemplateFilesComparer.Compare(_templateFolder, _frontFolder);

        // Assert
        Assert.Equal(["tsconfig.json"], result.DifferentFiles);
        Assert.Equal(["Another.config.js", "vite.config.ts"], result.MissingFiles);
    }

    //only the line endings are ignored: lines joined into one are a difference
    [Fact]
    public void Compare_WhenOnlyTheLineBreaksDiffer_ListsTheFile()
    {
        // Arrange
        WriteBoth("index.html", "<html>\n</html>\n", "<html></html>\n");

        // Act
        FrontTemplateFilesComparison result = FrontTemplateFilesComparer.Compare(_templateFolder, _frontFolder);

        // Assert
        Assert.Equal(["index.html"], result.DifferentFiles);
    }

    [Fact]
    public void Compare_WhenAllFilesAreEqual_ListsNothing()
    {
        // Arrange
        WriteBoth("vite.config.ts", "export default {};\n", "export default {};\n");

        // Act
        FrontTemplateFilesComparison result = FrontTemplateFilesComparer.Compare(_templateFolder, _frontFolder);

        // Assert
        Assert.Empty(result.DifferentFiles);
        Assert.Empty(result.MissingFiles);
    }

    private void WriteBoth(string fileName, string templateContent, string frontContent)
    {
        File.WriteAllText(Path.Combine(_templateFolder, fileName), templateContent);
        File.WriteAllText(Path.Combine(_frontFolder, fileName), frontContent);
    }
}
