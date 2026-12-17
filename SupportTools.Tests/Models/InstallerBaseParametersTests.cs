using LibAppInstallWork.Models;
using Xunit;

namespace SupportTools.Tests.Models;

//the local installer looks for exchange files named after Environment.MachineName (case-sensitive on FTP), so a local
//server name that differs from it, even only in case, would install an old package
public sealed class InstallerBaseParametersTests
{
    [Theory]
    [InlineData("ELITE", "ELITE", true)]
    [InlineData("Elite", "ELITE", false)]
    [InlineData("PAZISI", "ELITE", false)]
    public void LocalServerNameMatchesMachineName_ComparesWithCase(string serverName, string machineName,
        bool expected)
    {
        Assert.Equal(expected, InstallerBaseParameters.LocalServerNameMatchesMachineName(serverName, machineName));
    }
}
