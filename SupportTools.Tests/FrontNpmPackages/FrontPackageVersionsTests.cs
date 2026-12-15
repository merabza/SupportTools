using LibNpmWork.FrontPackages;
using Xunit;

namespace SupportTools.Tests.FrontNpmPackages;

public sealed class FrontPackageVersionsTests
{
    //the names reach the command line through npm.cmd, that is cmd.exe, so only the characters of npm names pass
    [Theory]
    [InlineData("react", true)]
    [InlineData("@types/react-dom", true)]
    [InlineData("@fortawesome/fontawesome-svg-core", true)]
    [InlineData("lodash.merge", true)]
    [InlineData("JSONStream", true)]
    [InlineData("", false)]
    [InlineData(".hidden", false)]
    [InlineData("_private", false)]
    [InlineData("a&calc", false)]
    [InlineData("a b", false)]
    [InlineData("a\"b", false)]
    [InlineData("@scope/", false)]
    [InlineData("@/name", false)]
    [InlineData("name\n", false)]
    public void IsValidPackageName_WhenCalled_AcceptsOnlyNpmNames(string name, bool expected)
    {
        // Act
        bool result = FrontPackageVersions.IsValidPackageName(name);

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public void IsValidPackageName_WhenNameIsLongerThanNpmAllows_ReturnsFalse()
    {
        // Act
        bool atLimit = FrontPackageVersions.IsValidPackageName(new string('a', 214));
        bool overLimit = FrontPackageVersions.IsValidPackageName(new string('a', 215));

        // Assert
        Assert.True(atLimit);
        Assert.False(overLimit);
    }

    [Theory]
    [InlineData("^1.2.3", true)]
    [InlineData("~5.8.3", true)]
    [InlineData(">=4.8.4 <6.1.0", true)]
    [InlineData("latest", true)]
    [InlineData("*", true)]
    [InlineData("file:../lib", false)]
    [InlineData("github:user/repo", false)]
    [InlineData("user/repo", false)]
    [InlineData("npm:other@^1.0.0", false)]
    [InlineData("workspace:*", false)]
    [InlineData("git+https://example.com/x.git", false)]
    [InlineData(null, false)]
    public void IsRegistrySpec_WhenCalled_RecognizesRegistryVersions(string? spec, bool expected)
    {
        // Act
        bool result = FrontPackageVersions.IsRegistrySpec(spec);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("^6.7.2", "^7.3.1", true)]
    [InlineData("^19.1.0", "^19.3.1", false)]
    [InlineData("~5.8.3", "~6.0.3", true)]
    [InlineData("^0.4.19", "^0.5.8", true)]
    [InlineData("^0.4.19", "^0.4.26", false)]
    [InlineData("^0.2.2", "^3.5.0", true)]
    [InlineData("0.0.3", "0.0.4", true)]
    [InlineData("^4.1.12", "^4.1.12", false)]
    [InlineData("latest", "^5.1.2", false)]
    [InlineData("^5.1.2", "*", false)]
    [InlineData("^1.0.0-beta.2", "^1.0.0", false)]
    [InlineData(">=4.8.4 <6.1.0", "^6.0.3", true)]
    public void IsMajorChange_WhenCalled_ComparesTheFirstNonZeroPart(string oldSpec, string newSpec, bool expected)
    {
        // Act
        bool result = FrontPackageVersions.IsMajorChange(oldSpec, newSpec);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("^6.7.2", "6")]
    [InlineData("~0.4.19", "0.4")]
    [InlineData("0.0.3", "0.0.3")]
    [InlineData("0.0.3-beta", "0.0.3")]
    [InlineData("0.5", "0.5")]
    [InlineData("~0.4", "0.4")]
    [InlineData("v2.1.0", "2")]
    [InlineData("=3.0.0", "3")]
    [InlineData(">=4.8.4 <6.1.0", "4")]
    [InlineData("1.2.3 || 2.0.0", "1")]
    [InlineData("1.2.3+build", "1")]
    [InlineData("1.x", "1")]
    [InlineData("0.x", null)]
    [InlineData("0.0", null)]
    [InlineData("0.0.x", null)]
    [InlineData("*", null)]
    [InlineData("latest", null)]
    [InlineData("", null)]
    public void GetCompatibilityKey_WhenCalled_ReturnsTheFirstNonZeroPart(string spec, string? expected)
    {
        // Act
        string? result = FrontPackageVersions.GetCompatibilityKey(spec);

        // Assert
        Assert.Equal(expected, result);
    }
}
