using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LibNpmWork.FrontPackages;

//სამუშაო ასლის ანგარიში გადატანის კითხვამდე: პაკეტების ვერსიები (მაჟორული ცვლილება მონიშნულია), შაბლონის პაკეტები და
//ფაილები, რომლებიც ფრონტს არ აქვს ან სხვაგვარი აქვს (ფრონტს არც ემატება, არც ეცვლება), JavaScript SDK და შემოწმებები
internal static class FrontNpmPackagesReport
{
    public static void Write(List<FrontPackageVersionChange> changes, List<string> templateOnlyPackages,
        FrontTemplateFilesComparison templateFiles, string javaScriptSdkLine, string checksLine)
    {
        List<FrontPackageVersionChange> changed = [.. changes.Where(x => x.IsChanged)];
        Console.WriteLine();
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"Package versions: {changed.Count} changed ({changed.Count(x => x.IsMajor)} major), {changes.Count - changed.Count} unchanged"));
        foreach (FrontPackageVersionChange change in changed)
        {
            Console.WriteLine(
                $"  {change.Name}: {change.OldSpec} -> {change.NewSpec ?? "(removed)"}{(change.IsMajor ? " (major)" : string.Empty)}");
        }

        WriteList("Unchanged", [.. changes.Where(x => !x.IsChanged).Select(x => x.Name)]);
        WriteList("Template packages that the front does not have (not added)", templateOnlyPackages);
        WriteList("Template files that differ in the front (not changed)", templateFiles.DifferentFiles);
        WriteList("Template files that the front does not have (not added)", templateFiles.MissingFiles);
        Console.WriteLine(javaScriptSdkLine);
        Console.WriteLine(checksLine);
    }

    private static void WriteList(string caption, List<string> items)
    {
        if (items.Count > 0)
        {
            Console.WriteLine($"{caption}: {string.Join(", ", items)}");
        }
    }
}
