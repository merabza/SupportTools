using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LibGitData.Models;
using SupportToolsData.Models;

namespace LibAppInstallWork.BuiltPackages;

//Program Updater-ისთვის: რომელი git ფოლდერების კოდისგან კეთდება პაკეტი. GitFoldersError შევსებულია, როცა
//ფოლდერების დადგენა ვერ მოხერხდა: მაშინ პაკეტი ყოველთვის თავიდან იბილდება
public sealed class BuiltPackageReuseParameters
{
    // ReSharper disable once ConvertToPrimaryConstructor
    public BuiltPackageReuseParameters(IReadOnlyList<string> gitFolders, string? gitFoldersError,
        string? gitExecutablePath)
    {
        GitFolders = gitFolders;
        GitFoldersError = gitFoldersError;
        GitExecutablePath = gitExecutablePath;
    }

    public IReadOnlyList<string> GitFolders { get; }
    public string? GitFoldersError { get; }
    public string? GitExecutablePath { get; }

    public static BuiltPackageReuseParameters Create(SupportToolsParameters supportToolsParameters, string projectName,
        ProjectModel project, GitProjects gitProjects)
    {
        (List<string> gitFolders, string? error) =
            GetGitFolders(supportToolsParameters, projectName, project, gitProjects);
        return new BuiltPackageReuseParameters(gitFolders, error, supportToolsParameters.GitExecutablePath);
    }

    private static (List<string>, string?) GetGitFolders(SupportToolsParameters supportToolsParameters,
        string projectName, ProjectModel project, GitProjects gitProjects)
    {
        string? gitsFolder = supportToolsParameters.GetGitsFolder(projectName);
        if (string.IsNullOrWhiteSpace(gitsFolder))
        {
            return ([], "the gits folder of the project is not known");
        }

        if (project.GitProjectNames.Count == 0)
        {
            return ([], "the project has no gits");
        }

        List<string> folders = [];
        //დროებითი გვერდის git-ი პაკეტში არ შედის, ამიტომ მისი ცვლილება თავიდან აბილდვას არ იწვევს
        foreach (string gitName in project.GitProjectNames.Where(x =>
                     !string.Equals(x, project.MaintenanceGitName, StringComparison.OrdinalIgnoreCase)))
        {
            string? folderName = supportToolsParameters.Gits.GetValueOrDefault(gitName)?.GitProjectFolderName;
            if (string.IsNullOrWhiteSpace(folderName))
            {
                return ([], $"git {gitName} has no folder name");
            }

            if (folderName.StartsWith(GitDataModel.SpaProjectFolderRelativePathName, StringComparison.Ordinal))
            {
                if (project.IsSpaProjectMissing(gitProjects))
                {
                    return ([],
                        $"GitProjects has no {project.SpaProjectName}, the folder of git {gitName} is not known");
                }

                //GitProjects ჩანაწერს ცარიელი ProjectRelativePath-ით არ იღებს, ამიტომ არსებული ჩანაწერის გზა null არ არის
                string spaFolder = project.SpaProjectFolderRelativePath(gitProjects)!;
                folderName = Path.Combine(spaFolder,
                    folderName[GitDataModel.SpaProjectFolderRelativePathName.Length..].TrimStart('\\', '/'));
            }

            folders.Add(Path.Combine(gitsFolder, folderName));
        }

        return ([.. folders.Distinct(StringComparer.OrdinalIgnoreCase)], null);
    }
}
