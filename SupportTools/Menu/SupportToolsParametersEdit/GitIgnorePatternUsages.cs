using System.Collections.Generic;
using System.Linq;
using AppCliTools.CliParametersEdit;
using SupportToolsData.Models;

namespace SupportTools.Menu.SupportToolsParametersEdit;

//.gitignore შაბლონის გამოყენების ადგილები: git-ების Git Ignore Pattern Name (Support Tools Parameters Editor/Gits/{git}).
//სახელი git-ის მენიუს გზაა და ის ბმულიცაა. ადრე სტატუსი პროექტებს ითვლიდა (git ყოველი მისი პროექტისთვის), ახლა
//რაოდენობა ჩამოთვლილი ადგილების რაოდენობაა
public static class GitIgnorePatternUsages
{
    public static List<ItemUsage> Find(SupportToolsParameters parameters, string gitIgnorePatternName)
    {
        string gitsLink =
            $"{SupportToolsParametersEditor.MenuName}/{UsagePlaces.FieldName(nameof(SupportToolsParameters.Gits))}";
        return
        [
            .. parameters.Gits.Where(x => x.Value.GitIgnorePatternName == gitIgnorePatternName).OrderBy(x => x.Key)
                .Select(x => new ItemUsage($"{gitsLink}/{x.Key}", $"{gitsLink}/{x.Key}"))
        ];
    }
}
