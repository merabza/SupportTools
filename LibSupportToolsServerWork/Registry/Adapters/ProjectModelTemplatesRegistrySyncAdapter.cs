using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using LibSupportToolsServerWork.Registry.Mappers;
using LibSupportToolsServerWork.Registry.Paths;
using LibSupportToolsServerWork.Registry.Sync;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SupportToolsData.Models;
using SupportToolsServerApiContracts;
using SupportToolsServerApiContracts.Models;
using SystemTools.SharedKernel;

namespace LibSupportToolsServerWork.Registry.Adapters;

//პროექტების შაბლონები: SupportToolsParameters.ProjectModelTemplates ↔ StsProjectModelTemplateDataModel, თითო JSON
//დოკუმენტად. შაბლონი პროექტივით აისახება (ProjectMapper, გზების PathMapper-ით), მაგრამ:
//- სხვა ჩანაწერებზე მითითებები არ მოწმდება: შაბლონში {ProjectName}-ის მსგავსი კონსტრუქციები git-ის, სერვერის ან DB
//  კავშირის სახელის ადგილასაც შეიძლება იყოს, და სერვერიც შიგთავსს არ ამოწმებს;
//- სერვერის ჩანაწერი, რომლის შიგთავსიც პროექტად ვერ იკითხება ან ამ კლიენტისთვის უცნობ enum-ის სახელს შეიცავს, ორივე
//  მხარეს გამოირიცხება (FindUnsupportedField).
//განმეორებული მნიშვნელობების მქონე შაბლონს Upsert სერვერზე არ აგზავნის (LocalRecordIsInvalid), როგორც პროექტს.
//შიგთავსში KeyGuidPart-ია, ამიტომ ის არსად იბეჭდება
public sealed class ProjectModelTemplatesRegistrySyncAdapter : DictionaryRegistrySyncAdapter<ProjectModel,
    ProjectModelTemplateContract>
{
    private const string UnreadableContentField = nameof(StsProjectModelTemplateDataModel.Content);

    private readonly SupportToolsServerApiClient _apiClient;
    private readonly SupportToolsParameters _parameters;
    private readonly PathMapper _pathMapper;

    //სერვერის ჩანაწერები, რომელთა შიგთავსიც ბოლო წაკითხვისას პროექტად ვერ წაიკითხა
    private readonly HashSet<string> _unreadableServerKeys = [with(StringComparer.OrdinalIgnoreCase)];

    // ReSharper disable once ConvertToPrimaryConstructor
    public ProjectModelTemplatesRegistrySyncAdapter(SupportToolsServerApiClient apiClient,
        SupportToolsParameters parameters, PathMapper pathMapper, RegistrySyncWarnings warnings) : base(warnings)
    {
        _apiClient = apiClient;
        _parameters = parameters;
        _pathMapper = pathMapper;
    }

    public override string CollectionName => RegistryCollections.ProjectModelTemplates;
    public override int Order => RegistryCollections.ProjectModelTemplatesOrder;

    public override async Task<Result> Delete(string key, int expectedVersion, CancellationToken cancellationToken)
    {
        return await _apiClient.DeleteProjectModelTemplate(key, expectedVersion, cancellationToken);
    }

    protected override Dictionary<string, ProjectModel> GetLocalDictionary()
    {
        return _parameters.ProjectModelTemplates;
    }

    protected override ProjectModelTemplateContract ToContract(string key, ProjectModel local)
    {
        //ToContract მხოლოდ ToCanonical-ს იძახებს, ამიტომ ყველა ახალი issue ამ შაბლონის გზას ეკუთვნის
        int pathIssuesCount = _pathMapper.Issues.Count;
        StsProjectDataModel project = ProjectMapper.ToContract(key, local, _pathMapper);
        foreach (PathMappingIssue issue in _pathMapper.Issues.Skip(pathIssuesCount))
        {
            Warnings.Add(CollectionName, key, $"The path {issue.Path} has no canonical form (no path mapping)");
        }

        List<string> repeatedValues = ProjectMapper.FindRepeatedValues(project);
        if (repeatedValues.Count > 0)
        {
            Warnings.Add(CollectionName, key,
                $"Repeated values ({string.Join("; ", repeatedValues)}), the template is not pushed until they are " +
                "fixed");
        }

        return new ProjectModelTemplateContract { Project = project };
    }

    protected override ProjectModel ToLocal(ProjectModelTemplateContract contract, ProjectModel? existing)
    {
        return ProjectMapper.ToLocal(contract.Project, existing, _pathMapper);
    }

    protected override ProjectModelTemplateContract NormalizeContract(ProjectModelTemplateContract contract)
    {
        StsProjectDataModel project = ProjectMapper.Normalize(contract.Project);
        project.Name = string.Empty;
        project.Version = 0;
        return new ProjectModelTemplateContract { Project = project, Version = contract.Version };
    }

    protected override async Task<Result<List<ProjectModelTemplateContract>>> GetServerContracts(
        CancellationToken cancellationToken)
    {
        Result<List<StsProjectModelTemplateDataModel>> templates =
            await _apiClient.GetProjectModelTemplates(cancellationToken);
        if (templates.IsFailure)
        {
            return Result.Failure<List<ProjectModelTemplateContract>>(templates.Error);
        }

        _unreadableServerKeys.Clear();
        List<ProjectModelTemplateContract> contracts = [];
        foreach (StsProjectModelTemplateDataModel template in templates.Value)
        {
            StsProjectDataModel? project = ReadProject(template.Content);
            if (project is null)
            {
                _unreadableServerKeys.Add(template.Name);
                project = new StsProjectDataModel { Name = template.Name, ProjectType = string.Empty };
            }

            project.Name = template.Name;
            contracts.Add(new ProjectModelTemplateContract { Project = project, Version = template.Version });
        }

        return contracts;
    }

    protected override string GetKey(ProjectModelTemplateContract contract)
    {
        return contract.Project.Name;
    }

    protected override int GetVersion(ProjectModelTemplateContract contract)
    {
        return contract.Version;
    }

    //კონტრაქტის Version upsert-ის მოსალოდნელი ვერსიაა (B1). განმეორებული მნიშვნელობების მქონე შაბლონი სერვერზე არ
    //მიდის, რადგან მისი ჩამოტანა სხვა კომპიუტერზე ჩანაწერებს დაკარგავდა
    protected override Task<Result<int>> UpsertContract(string key, ProjectModelTemplateContract contract,
        int expectedVersion, CancellationToken cancellationToken)
    {
        List<string> repeatedValues = ProjectMapper.FindRepeatedValues(contract.Project);
        if (repeatedValues.Count > 0)
        {
            return Task.FromResult(Result.Failure<int>(
                RegistrySyncErrors.LocalRecordIsInvalid(CollectionName, key, string.Join("; ", repeatedValues))));
        }

        //შიგთავსში პროექტის სახელი ჩანაწერის სახელია. ძრავის კონტრაქტი არ იცვლება, ამიტომ ასლი იწერება
        JObject project = JObject.FromObject(contract.Project);
        project[nameof(StsProjectDataModel.Name)] = key;
        project[nameof(StsProjectDataModel.Version)] = 0;
        var template = new StsProjectModelTemplateDataModel
        {
            Name = key, Content = project.ToString(Formatting.None), Version = expectedVersion
        };
        return _apiClient.UpdateProjectModelTemplate(key, template, cancellationToken);
    }

    protected override string? FindUnsupportedField(ProjectModelTemplateContract contract)
    {
        return _unreadableServerKeys.Contains(contract.Project.Name)
            ? UnreadableContentField
            : ProjectMapper.FindUnknownEnumField(contract.Project);
    }

    //ლოკალური გასაღებები, რომლებიც მხოლოდ რეგისტრით განსხვავდება, ორივე მხარეს გამოირიცხება (როგორც Projects-ში)
    protected override bool IsSynced(string key)
    {
        List<string> sameKeys =
        [
            .. _parameters.ProjectModelTemplates.Keys.Where(x =>
                string.Equals(x, key, StringComparison.OrdinalIgnoreCase))
        ];
        if (sameKeys.Count < 2)
        {
            return true;
        }

        Warnings.Add(CollectionName, key,
            $"The local template keys {string.Join('/', sameKeys)} differ only by case, the template is not synced");
        return false;
    }

    //შიგთავსი პროექტად; null — ის JSON-ის პროექტი არ არის (ცარიელი ტექსტისთვის DeserializeObject თვითონ null-ს აბრუნებს,
    //null-ზე კი გამონაკლისს ისვრის)
    private static StsProjectDataModel? ReadProject(string? content)
    {
        if (content is null)
        {
            return null;
        }

        try
        {
            return JsonConvert.DeserializeObject<StsProjectDataModel>(content);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
