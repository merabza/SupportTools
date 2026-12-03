using System.Collections.Generic;
using AppCliTools.CliParametersEdit;
using SupportToolsData;
using SupportToolsData.Models;

namespace SupportTools.Menu.SupportToolsParametersEdit;

//npm პაკეტის გამოყენების ადგილები: პროექტების Front Npm Package Names სიები ({group}/{project}/Front Npm Package Names).
//სახელი სიის მენიუს გზაა და ის ბმულიცაა. IsDbTools პროექტის მენიუში ეს სია არ ჩანს (ProjectCruder), ამიტომ მის ადგილს
//პროექტის ტიპი აწერია და ბმული პროექტის მენიუშია, სადაც ტიპი ჩანს. დამალული remote პროექტი, როგორც სხვა ადგილებში
public static class NpmPackageUsages
{
    public static List<ItemUsage> Find(SupportToolsParameters parameters, string npmPackageName)
    {
        List<ItemUsage> usages = [];
        string fieldName = UsagePlaces.FieldName(nameof(ProjectModel.FrontNpmPackageNames));

        foreach ((string projectName, ProjectModel project) in UsagePlaces.ProjectsInMenuOrder(parameters))
        {
            if (!project.FrontNpmPackageNames.Contains(npmPackageName))
            {
                continue;
            }

            string projectLink = UsagePlaces.ProjectLink(projectName, project);
            string path = $"{projectLink}/{fieldName}";
            usages.Add(UsagePlaces.HiddenRemoteProjectUsage(parameters, project, path) ??
                       (project.IsDbTools()
                           ? new ItemUsage(
                               $"{path} ({UsagePlaces.FieldName(nameof(ProjectModel.ProjectType))} is {project.ProjectType})",
                               projectLink)
                           : new ItemUsage(path, path)));
        }

        return usages;
    }
}
