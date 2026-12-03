using System.Collections.Generic;
using System.Linq;
using AppCliTools.CliParametersEdit;
using SupportToolsData.Models;

namespace SupportTools.Menu.SupportToolsParametersEdit;

//RunTime-ის გამოყენების ადგილები: სერვერების Runtime (Support Tools Parameters Editor/Servers/{სერვერი}). სახელი
//სერვერის მენიუს გზაა და ის ბმულიცაა. ინსტრუმენტები RunTime-ს სერვერიდან ზუსტი სახელით იღებენ, ამიტომ აქაც ასე
public static class RunTimeUsages
{
    public static List<ItemUsage> Find(SupportToolsParameters parameters, string runTimeName)
    {
        string serversLink =
            $"{SupportToolsParametersEditor.MenuName}/{UsagePlaces.FieldName(nameof(SupportToolsParameters.Servers))}";
        return
        [
            .. parameters.Servers.Where(x => x.Value.Runtime == runTimeName).OrderBy(x => x.Key)
                .Select(x => new ItemUsage($"{serversLink}/{x.Key}", $"{serversLink}/{x.Key}"))
        ];
    }
}
