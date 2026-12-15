using System;
using System.IO;
using System.Linq;

namespace LibNpmWork.FrontPackages;

//ფრონტის ფოლდერის ასლი სამუშაო ფოლდერში build-ის შესამოწმებლად. არ კოპირდება: node_modules და .git ნებისმიერ
//სიღრმეზე (მაგალითად ReactAppCarcass-ის კლონის src\appcarcass\.git), ზედა დონის build-ის შედეგები და Visual Studio-ს
//ფოლდერი (dist, obj, bin, .vs), ზედა დონის package-lock.json (სამუშაო ასლში თავიდან იქმნება) და *.tsbuildinfo
//(tsc -b-ის ქეში)
internal static class FrontFolderCopier
{
    private const string TsBuildInfoExtension = ".tsbuildinfo";
    private const string GitName = ".git";

    private static readonly string[] ExcludedFolderNamesAtAnyDepth = ["node_modules", GitName];
    private static readonly string[] ExcludedTopFolderNames = ["dist", "obj", "bin", ".vs"];

    public static void Copy(string sourceFolder, string targetFolder)
    {
        CopyFolder(sourceFolder, targetFolder, true);
    }

    internal static bool IsExcludedFolder(string folderName, bool isTopLevel)
    {
        return ExcludedFolderNamesAtAnyDepth.Contains(folderName, StringComparer.OrdinalIgnoreCase) ||
               isTopLevel && ExcludedTopFolderNames.Contains(folderName, StringComparer.OrdinalIgnoreCase);
    }

    //.git ფაილი git worktree-ს ან submodule-ს მიუთითებს
    internal static bool IsExcludedFile(string fileName, bool isTopLevel)
    {
        return string.Equals(fileName, GitName, StringComparison.OrdinalIgnoreCase) ||
               fileName.EndsWith(TsBuildInfoExtension, StringComparison.OrdinalIgnoreCase) || isTopLevel &&
               string.Equals(fileName, FrontPackageJsonFile.LockFileName, StringComparison.OrdinalIgnoreCase);
    }

    private static void CopyFolder(string sourceFolder, string targetFolder, bool isTopLevel)
    {
        Directory.CreateDirectory(targetFolder);
        foreach (string filePath in Directory.EnumerateFiles(sourceFolder))
        {
            string fileName = Path.GetFileName(filePath);
            if (!IsExcludedFile(fileName, isTopLevel))
            {
                File.Copy(filePath, Path.Combine(targetFolder, fileName), true);
            }
        }

        foreach (string folderPath in Directory.EnumerateDirectories(sourceFolder))
        {
            string folderName = Path.GetFileName(folderPath);
            if (!IsExcludedFolder(folderName, isTopLevel))
            {
                CopyFolder(folderPath, Path.Combine(targetFolder, folderName), false);
            }
        }
    }
}
