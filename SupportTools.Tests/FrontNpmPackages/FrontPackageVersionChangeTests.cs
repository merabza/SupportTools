using System.Collections.Generic;
using LibNpmWork.FrontPackages;
using Xunit;

namespace SupportTools.Tests.FrontNpmPackages;

public sealed class FrontPackageVersionChangeTests
{
    //the new version is found by the name: npm may have moved the package to the other section
    [Fact]
    public void Compare_WhenCalled_PairsEveryOldPackageWithItsNewVersionByName()
    {
        // Arrange
        List<FrontPackageDependency> oldDependencies =
        [
            new("dependencies", "react", "^19.1.0"),
            new("dependencies", "@types/node", "^24.0.1"),
            new("devDependencies", "vitest", "^4.1.12"),
            new("devDependencies", "gone", "^1.0.0")
        ];
        List<FrontPackageDependency> newDependencies =
        [
            new("dependencies", "react", "^19.3.1"),
            new("devDependencies", "@types/node", "^26.6.12"),
            new("devDependencies", "vitest", "^4.1.12")
        ];

        // Act
        List<FrontPackageVersionChange> result = FrontPackageVersionChange.Compare(oldDependencies, newDependencies);

        // Assert
        Assert.Equal(
        [
            new FrontPackageVersionChange("dependencies", "react", "^19.1.0", "^19.3.1"),
            new FrontPackageVersionChange("dependencies", "@types/node", "^24.0.1", "^26.6.12"),
            new FrontPackageVersionChange("devDependencies", "vitest", "^4.1.12", "^4.1.12"),
            new FrontPackageVersionChange("devDependencies", "gone", "^1.0.0", null)
        ], result);
    }

    [Theory]
    [InlineData("^19.1.0", "^19.3.1", true, false)]
    [InlineData("^24.0.1", "^26.6.12", true, true)]
    [InlineData("^4.1.12", "^4.1.12", false, false)]
    [InlineData("^1.0.0", null, true, false)]
    [InlineData(null, "^1.0.0", true, false)]
    [InlineData(null, null, false, false)]
    public void IsChangedAndIsMajor_WhenCalled_CompareTheVersions(string? oldSpec, string? newSpec,
        bool expectedChanged, bool expectedMajor)
    {
        // Arrange
        var sut = new FrontPackageVersionChange("dependencies", "x", oldSpec, newSpec);

        // Act
        bool changed = sut.IsChanged;
        bool major = sut.IsMajor;

        // Assert
        Assert.Equal(expectedChanged, changed);
        Assert.Equal(expectedMajor, major);
    }
}
