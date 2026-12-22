using System.Threading.Tasks;
using AppCliTools.LibDataInput;
using SupportTools.FieldEditors;
using SupportToolsData.Models;
using Xunit;

namespace SupportTools.Tests.FieldEditors;

public sealed class MaintenanceGitNameFieldEditorTests
{
    private readonly ProjectModel _project = new() { GitProjectNames = ["b", "A"], MaintenanceGitName = "b" };

    [Theory]
    [InlineData(-1, null)]
    [InlineData(0, "A")]
    [InlineData(1, "b")]
    public async Task UpdateField_SetsTheChosenGitOrNone(int answer, string? expected)
    {
        await CreateSut(answer).UpdateField(null, _project);

        Assert.Equal(expected, _project.MaintenanceGitName);
    }

    [Theory]
    [InlineData(-2)]
    [InlineData(2)]
    public async Task UpdateField_InvalidAnswer_ThrowsAndKeepsTheValue(int answer)
    {
        await Assert.ThrowsAsync<DataInputException>(async () => await CreateSut(answer).UpdateField(null, _project));

        Assert.Equal("b", _project.MaintenanceGitName);
    }

    private static MaintenanceGitNameFieldEditor CreateSut(int answer)
    {
        return new MaintenanceGitNameFieldEditor(nameof(ProjectModel.MaintenanceGitName), (_, _, _) => answer);
    }
}
