using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LibNpmWork.FrontPackages;

//შაბლონის ზედა დონის ფაილების (eslint.config.js, tsconfig*.json, vite.config.ts, index.html, ...) შედარება ფრონტის
//იმავე სახელის ფაილებთან, ხაზის ბოლოების გარეშე. package.json-ს ინსტრუმენტი თვითონ ამუშავებს, README.md და .gitignore
//კი პროექტის საკუთარი ფაილებია
internal static class FrontTemplateFilesComparer
{
    private static readonly string[] IgnoredFileNames =
        [FrontPackageJsonFile.FileName, FrontPackageJsonFile.LockFileName, "README.md", ".gitignore"];

    public static FrontTemplateFilesComparison Compare(string templateFolder, string frontFolder)
    {
        List<string> differentFiles = [];
        List<string> missingFiles = [];
        foreach (string fileName in Directory.EnumerateFiles(templateFolder).Select(Path.GetFileName).OfType<string>()
                     .Where(x => !IgnoredFileNames.Contains(x, StringComparer.OrdinalIgnoreCase))
                     .Order(StringComparer.OrdinalIgnoreCase))
        {
            string frontFileName = Path.Combine(frontFolder, fileName);
            if (!File.Exists(frontFileName))
            {
                missingFiles.Add(fileName);
            }
            else if (!string.Equals(ReadNormalized(Path.Combine(templateFolder, fileName)),
                         ReadNormalized(frontFileName), StringComparison.Ordinal))
            {
                differentFiles.Add(fileName);
            }
        }

        return new FrontTemplateFilesComparison(differentFiles, missingFiles);
    }

    private static string ReadNormalized(string fileName)
    {
        return File.ReadAllText(fileName).ReplaceLineEndings("\n");
    }
}
