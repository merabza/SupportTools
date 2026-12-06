using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using LibSupportToolsServerWork.Registry.Adapters;
using LibSupportToolsServerWork.Registry.Sync;
using Newtonsoft.Json;
using ParametersManagement.LibDatabaseParameters;
using SupportTools.Tests.Registry.Mappers;
using SupportToolsData.Models;
using SupportToolsServerApiContracts.Models;
using SystemTools.SharedKernel;
using Xunit;

namespace SupportTools.Tests.Registry.Adapters;

[Collection(ConsoleCaptureCollection.Name)]
public sealed class ProjectModelTemplatesRegistrySyncAdapterTests : IDisposable
{
    private const string Area = "projectmodeltemplates";
    private const string TemplateName = "Service Template";

    private readonly RegistryAdapterTestContext _context = new();
    private ProjectModelTemplatesRegistrySyncAdapter _sut;

    public ProjectModelTemplatesRegistrySyncAdapterTests()
    {
        _context.Parameters.ProjectModelTemplates[TemplateName] = ProjectTestData.NewProject();
        _sut = CreateSut();
    }

    private static string ValidContent =>
        JsonConvert.SerializeObject(new StsProjectDataModel { Name = TemplateName, ProjectType = "IsService" });

    public void Dispose()
    {
        _context.Dispose();
    }

    [Fact]
    public async Task Upsert_WhenTemplateIsNew_SendsTheWholeProjectAsContentAndReturnsItsVersion()
    {
        // Arrange
        object contract = _sut.GetLocalRecords()[TemplateName];

        // Act
        Result<int> result = await _sut.Upsert(TemplateName, contract, 0, default);

        // Assert
        Assert.Equal(1, result.Value);
        var stored = _context.Server.Get<StsProjectModelTemplateDataModel>(Area, TemplateName);
        var project = JsonConvert.DeserializeObject<StsProjectDataModel>(stored!.Content)!;
        Assert.Equal(TemplateName, project.Name);
        Assert.Equal(2, project.ServerInfos.Count);
        Assert.Equal("00000000-fake-key-guid-part", project.KeyGuidPart);
        Assert.Equal(ProjectTestData.Folder, project.ProjectFolderName);
        Assert.Empty(_context.Warnings.Items);
    }

    //the pushed template comes back equal, so the next plan finds both sides in sync
    [Fact]
    public async Task GetServerRecords_AfterUpsert_ReturnsAContractWithTheHashOfTheLocalOne()
    {
        // Arrange
        object local = _sut.Normalize(_sut.GetLocalRecords()[TemplateName]);
        await _sut.Upsert(TemplateName, local, 0, CancellationToken.None);

        // Act
        Result<IReadOnlyDictionary<string, RegistryServerRecord>> result =
            await _sut.GetServerRecords(CancellationToken.None);

        // Assert
        RegistryServerRecord record = Assert.Contains(TemplateName, result.Value);
        Assert.Equal(1, record.Version);
        Assert.Equal(MapperTestHelpers.HashOf(local), MapperTestHelpers.HashOf(_sut.Normalize(record.Contract)));
    }

    [Fact]
    public async Task Upsert_WhenVersionIsExpected_UpdatesTheTemplateAndReturnsTheNewVersion()
    {
        // Arrange
        await _sut.Upsert(TemplateName, _sut.GetLocalRecords()[TemplateName], 0, CancellationToken.None);
        var contract = (ProjectModelTemplateContract)_sut.GetLocalRecords()[TemplateName];
        contract.Project.ProjectDescription = "Changed";

        // Act
        Result<int> result = await _sut.Upsert(TemplateName, contract, 1, CancellationToken.None);
        Result<int> stale = await _sut.Upsert(TemplateName, contract, 1, CancellationToken.None);

        // Assert
        Assert.Equal(2, result.Value);
        Assert.Equal(RegistrySyncServerErrorCodes.ConcurrencyConflict, stale.Error.Code);
        Assert.Contains("Changed", _context.Server.Get<StsProjectModelTemplateDataModel>(Area, TemplateName)!.Content,
            StringComparison.Ordinal);
    }

    //placeholders stand where other records are named: they are neither checked nor warned about
    [Fact]
    public void GetLocalRecords_WhenTemplateHasPlaceholders_KeepsThemWithoutWarnings()
    {
        // Arrange
        _context.Parameters.ProjectModelTemplates[TemplateName] = new ProjectModel
        {
            ProjectFolderName = @"D:\1WorkDotnet\{ProjectName}",
            GitProjectNames = ["{ProjectName}"],
            DevDatabaseParameters = new DatabaseParameters { DbConnectionName = "{Connection}" },
            ServerInfos =
            {
                ["{Server}|Prod"] = new ServerInfoModel { ServerName = "{Server}", EnvironmentName = "Prod" }
            }
        };

        // Act
        var contract = (ProjectModelTemplateContract)_sut.GetLocalRecords()[TemplateName];

        // Assert
        Assert.Equal(@"D:\1WorkDotnet\{ProjectName}", contract.Project.ProjectFolderName);
        Assert.Equal(["{ProjectName}"], contract.Project.GitProjectNames);
        Assert.Equal("{Server}", Assert.Single(contract.Project.ServerInfos).ServerName);
        Assert.Empty(_context.Warnings.Items);
    }

    //a Linux computer takes the template with its own paths
    [Fact]
    public async Task ApplyLocal_OnLinux_CreatesTheTemplateWithLocalPaths()
    {
        // Arrange
        await _sut.Upsert(TemplateName, _sut.GetLocalRecords()[TemplateName], 0, CancellationToken.None);
        _context.Parameters.ProjectModelTemplates.Clear();
        _context.PathMapper = MapperTestHelpers.LinuxPathMapper();
        _sut = CreateSut();
        RegistryServerRecord record = (await _sut.GetServerRecords(CancellationToken.None)).Value[TemplateName];

        // Act
        _sut.ApplyLocal(TemplateName, _sut.Normalize(record.Contract));

        // Assert
        ProjectModel template = _context.Parameters.ProjectModelTemplates[TemplateName];
        Assert.Equal($"{MapperTestHelpers.LinuxWorkFolder}/AppFake", template.ProjectFolderName);
        Assert.Equal(2, template.ServerInfos.Count);
        Assert.Equal("00000000-fake-key-guid-part", template.KeyGuidPart);
    }

    [Fact]
    public void ApplyLocal_WhenTemplateExists_UpdatesTheSameObject()
    {
        // Arrange
        ProjectModel existing = _context.Parameters.ProjectModelTemplates[TemplateName];
        var contract = (ProjectModelTemplateContract)_sut.GetLocalRecords()[TemplateName];
        contract.Project.MinorVersion = 8;

        // Act
        _sut.ApplyLocal(TemplateName, contract);

        // Assert
        Assert.Same(existing, _context.Parameters.ProjectModelTemplates[TemplateName]);
        Assert.Equal(8, existing.MinorVersion);
    }

    //a content that is not a project cannot be taken, and uploading the local one would lose it
    [Theory]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    [InlineData(" ")]
    [InlineData(null)]
    public async Task GetRecords_WhenServerContentIsNotAProject_LeavesItOutOnBothSidesWithWarning(string? content)
    {
        // Arrange
        _context.Server.Store(Area, TemplateName, new { Name = TemplateName, Content = content }, 2);

        // Act
        Result<IReadOnlyDictionary<string, RegistryServerRecord>> serverRecords =
            await _sut.GetServerRecords(CancellationToken.None);
        IReadOnlyDictionary<string, object> localRecords = _sut.GetLocalRecords();

        // Assert
        Assert.Empty(serverRecords.Value);
        Assert.Empty(localRecords);
        RegistrySyncWarning warning = Assert.Single(_context.Warnings.Items);
        Assert.StartsWith("Content of the server record", warning.Message, StringComparison.Ordinal);
    }

    //the unreadable records of a read are forgotten by the next read
    [Fact]
    public async Task GetServerRecords_WhenContentIsFixedOnTheServer_TakesItAtTheNextRead()
    {
        // Arrange
        _context.Server.Store(Area, TemplateName,
            new StsProjectModelTemplateDataModel { Name = TemplateName, Content = "not json" }, 2);
        await _sut.GetServerRecords(CancellationToken.None);
        _context.Server.Store(Area, TemplateName,
            new StsProjectModelTemplateDataModel { Name = TemplateName, Content = ValidContent }, 3);

        // Act
        Result<IReadOnlyDictionary<string, RegistryServerRecord>> result =
            await _sut.GetServerRecords(CancellationToken.None);

        // Assert
        Assert.Equal(3, Assert.Contains(TemplateName, result.Value).Version);
        Assert.Contains(TemplateName, _sut.GetLocalRecords());
    }

    [Fact]
    public async Task GetServerRecords_WhenServerIsUnavailable_ReturnsItsError()
    {
        // Arrange
        _context.Server.IsUnavailable = true;

        // Act
        Result<IReadOnlyDictionary<string, RegistryServerRecord>> result =
            await _sut.GetServerRecords(CancellationToken.None);

        // Assert
        Assert.True(result.IsFailure);
        Assert.Equal(RegistrySyncServerErrorCodes.RequestFailed, result.Error.Code);
    }

    //the name and the version of the project are carried by the record, so they are not part of the hash
    [Fact]
    public void Normalize_ClearsTheNameAndTheVersionOfTheProject()
    {
        // Arrange
        var contract = (ProjectModelTemplateContract)_sut.GetLocalRecords()[TemplateName];
        contract.Project.Version = 5;

        // Act
        var result = (ProjectModelTemplateContract)_sut.Normalize(contract);

        // Assert
        Assert.Equal(string.Empty, result.Project.Name);
        Assert.Equal(0, result.Project.Version);
    }

    //a path outside every mapping rule of a Linux computer has no canonical form
    [Fact]
    public void GetLocalRecords_WhenPathHasNoCanonicalForm_WarnsAboutIt()
    {
        // Arrange
        _context.PathMapper = MapperTestHelpers.LinuxPathMapper();
        _sut = CreateSut();
        _context.Parameters.ProjectModelTemplates[TemplateName] = new ProjectModel
        {
            ProjectFolderName = $"{MapperTestHelpers.LinuxWorkFolder}/{{ProjectName}}",
            SolutionFileName = "/opt/fake/{ProjectName}.slnx"
        };

        // Act
        _sut.GetLocalRecords();

        // Assert
        RegistrySyncWarning warning = Assert.Single(_context.Warnings.Items);
        Assert.Equal("The path /opt/fake/{ProjectName}.slnx has no canonical form (no path mapping)", warning.Message);
    }

    [Fact]
    public async Task GetServerRecords_WhenContentHasUnknownEnumName_LeavesItOut()
    {
        // Arrange
        _context.Server.Store(Area, TemplateName,
            new StsProjectModelTemplateDataModel
            {
                Name = TemplateName, Content = """{"Name":"x","ProjectType":"IsSomethingNew"}"""
            }, 2);

        // Act
        Result<IReadOnlyDictionary<string, RegistryServerRecord>> result =
            await _sut.GetServerRecords(CancellationToken.None);

        // Assert
        Assert.Empty(result.Value);
        Assert.Contains("ProjectType", Assert.Single(_context.Warnings.Items).Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Upsert_WhenTemplateHasRepeatedValues_SendsNothingAndWarns()
    {
        // Arrange
        _context.Parameters.ProjectModelTemplates[TemplateName].GitProjectNames.Add("appfake");
        _context.Parameters.ProjectModelTemplates[TemplateName].RedundantFileNames.Add("class1.cs");
        object contract = _sut.GetLocalRecords()[TemplateName];

        // Act
        Result<int> result = await _sut.Upsert(TemplateName, contract, 0, CancellationToken.None);

        // Assert
        Assert.Equal(nameof(RegistrySyncErrors.LocalRecordIsInvalid), result.Error.Code);
        Assert.Contains("GitProjectNames: AppFake/appfake; RedundantFileNames: Class1.cs/class1.cs",
            result.Error.Description, StringComparison.Ordinal);
        Assert.Empty(_context.Server.Records(Area));
        Assert.Equal(
            "Repeated values (GitProjectNames: AppFake/appfake; RedundantFileNames: Class1.cs/class1.cs), " +
            "the template is not pushed until they are fixed", Assert.Single(_context.Warnings.Items).Message);
    }

    [Fact]
    public async Task GetRecords_WhenLocalKeysDifferOnlyByCase_LeavesThemOutOnBothSidesWithWarning()
    {
        // Arrange
        _context.Parameters.ProjectModelTemplates["service template"] = ProjectTestData.NewProject();
        _context.Server.Store(Area, TemplateName,
            new StsProjectModelTemplateDataModel { Name = TemplateName, Content = ValidContent }, 2);

        // Act
        Result<IReadOnlyDictionary<string, RegistryServerRecord>> serverRecords =
            await _sut.GetServerRecords(CancellationToken.None);
        IReadOnlyDictionary<string, object> localRecords = _sut.GetLocalRecords();

        // Assert
        Assert.Empty(serverRecords.Value);
        Assert.Empty(localRecords);
        Assert.Contains(_context.Warnings.Items,
            x => x.Message.Contains("Service Template/service template differ only by case", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Delete_WhenVersionIsExpected_RemovesTheTemplateOnServer()
    {
        // Arrange
        _context.Server.Store(Area, TemplateName,
            new StsProjectModelTemplateDataModel { Name = TemplateName, Content = "{}" }, 4);

        // Act
        Result result = await _sut.Delete(TemplateName, 4, CancellationToken.None);

        // Assert
        Assert.True(result.IsSuccess);
        Assert.Empty(_context.Server.Records(Area));
    }

    [Fact]
    public void RemoveLocal_RemovesTheTemplate()
    {
        // Act
        _sut.RemoveLocal(TemplateName);

        // Assert
        Assert.Empty(_context.Parameters.ProjectModelTemplates);
    }

    private ProjectModelTemplatesRegistrySyncAdapter CreateSut()
    {
        return new ProjectModelTemplatesRegistrySyncAdapter(_context.ApiClient, _context.Parameters,
            _context.PathMapper, _context.Warnings);
    }
}
