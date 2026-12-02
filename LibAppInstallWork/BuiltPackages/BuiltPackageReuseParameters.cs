using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using LibGitData.Models;
using SupportToolsData.Models;

namespace LibAppInstallWork.BuiltPackages;

//Program Updater-ისთვის: რომელი სერვერ-გარემოების პაკეტები გამოდგება ამ სერვერისთვის (იგივე runtime და იგივე
//SpaEnvMode, თვითონ ესეც შედის) და რომელი git ფოლდერების კოდისგან კეთდება პაკეტი. GitFoldersError შევსებულია, როცა
//ფოლდერების დადგენა ვერ მოხერხდა: მაშინ პაკეტი ყოველთვის თავიდან იბილდება
public sealed class BuiltPackageReuseParameters
{
    // ReSharper disable once ConvertToPrimaryConstructor
    public BuiltPackageReuseParameters(IReadOnlyList<string> serverEnvironmentPrefixes,
        IReadOnlyList<string> gitFolders, string? gitFoldersError, string? gitExecutablePath)
    {
        ServerEnvironmentPrefixes = serverEnvironmentPrefixes;
        GitFolders = gitFolders;
        GitFoldersError = gitFoldersError;
        GitExecutablePath = gitExecutablePath;
    }

    //"{ServerName}-{EnvironmentName}", როგორც პაკეტის სახელის დასაწყისში
    public IReadOnlyList<string> ServerEnvironmentPrefixes { get; }
    public IReadOnlyList<string> GitFolders { get; }
    public string? GitFoldersError { get; }
    public string? GitExecutablePath { get; }

    public static BuiltPackageReuseParameters Create(SupportToolsParameters supportToolsParameters, string projectName,
        ProjectModel project, ServerInfoModel serverInfo, string runtime, GitProjects gitProjects)
    {
        string? spaEnvMode = NormalizeSpaEnvMode(serverInfo.SpaEnvMode);
        List<string> prefixes =
        [
            .. project.ServerInfos.Values
                .Where(x => !string.IsNullOrWhiteSpace(x.ServerName) && !string.IsNullOrWhiteSpace(x.EnvironmentName))
                .Where(x => string.Equals(supportToolsParameters.GetServerData(x.ServerName!)?.Runtime, runtime,
                    StringComparison.OrdinalIgnoreCase))
                .Where(x => string.Equals(NormalizeSpaEnvMode(x.SpaEnvMode), spaEnvMode, StringComparison.Ordinal))
                .Select(x => $"{x.ServerName}-{x.EnvironmentName}").Distinct(StringComparer.OrdinalIgnoreCase)
        ];

        (List<string> gitFolders, string? error) =
            GetGitFolders(supportToolsParameters, projectName, project, gitProjects);
        return new BuiltPackageReuseParameters(prefixes, gitFolders, error, supportToolsParameters.GitExecutablePath);
    }

    private static string? NormalizeSpaEnvMode(string? spaEnvMode)
    {
        return string.IsNullOrWhiteSpace(spaEnvMode) ? null : spaEnvMode.Trim();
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
        foreach (string gitName in project.GitProjectNames)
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
