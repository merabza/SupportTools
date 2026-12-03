using System.Collections.Generic;
using AppCliTools.CliParametersEdit;
using SupportToolsData.Models;

namespace SupportTools.Menu.SupportToolsParametersEdit;

//.editorconfig შაბლონის გამოყენების ადგილები: პროექტების Editor Config Pattern Name ({group}/{project}). სახელი
//პროექტის მენიუს გზაა და ის ბმულიცაა. დამალული remote პროექტი, როგორც სხვა ადგილებში
public static class EditorConfigPatternUsages
{
    public static List<ItemUsage> Find(SupportToolsParameters parameters, string editorConfigPatternName)
    {
        List<ItemUsage> usages = [];
        foreach ((string projectName, ProjectModel project) in UsagePlaces.ProjectsInMenuOrder(parameters))
        {
            if (project.EditorConfigPatternName != editorConfigPatternName)
            {
                continue;
            }

            string projectLink = UsagePlaces.ProjectLink(projectName, project);
            usages.Add(UsagePlaces.HiddenRemoteProjectUsage(parameters, project, projectLink) ??
                       new ItemUsage(projectLink, projectLink));
        }

        return usages;
    }
}
