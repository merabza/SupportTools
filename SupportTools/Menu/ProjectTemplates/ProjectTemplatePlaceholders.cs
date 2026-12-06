using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using SupportToolsData.Models;

namespace SupportTools.Menu.ProjectTemplates;

//პროექტის შაბლონის {სახელი} კონსტრუქციები. ისინი ეძებება და იცვლება პროექტის ყველა ტექსტურ მნიშვნელობაში და
//ლექსიკონების გასაღებებში (ServerInfos, Endpoints, RouteClasses), ჩადგმულ ობიექტებშიც (ბაზის პარამეტრები).
//ჩანაცვლება ერთჯერადია: შეყვანილ მნიშვნელობაში {} თავიდან აღარ იცვლება
public static partial class ProjectTemplatePlaceholders
{
    public const string ProjectNamePlaceholder = "ProjectName";

    //პროექტის ღრმა ასლი. პარამეტრების ფაილიც Newtonsoft-ით ნაგულისხმევი პარამეტრებით ინახება, ამიტომ ასლი ზუსტად
    //იმას შეიცავს, რასაც ფაილში შენახული ჩანაწერი
    public static ProjectModel Copy(ProjectModel project)
    {
        //ობიექტის JSON-იდან ToObject null-ს არ აბრუნებს
        return JObject.FromObject(project).ToObject<ProjectModel>()!;
    }

    //შაბლონში გამოყენებული სახელები პირველი გამოჩენის მიხედვით, თითო ერთხელ (რეგისტრის გათვალისწინებით)
    public static List<string> FindNames(ProjectModel template)
    {
        List<string> names = [];
        CollectNames(JObject.FromObject(template), names);
        return names;
    }

    //ახალი პროექტი შაბლონიდან: values-ში არსებული სახელები იცვლება, დანარჩენი {} კონსტრუქციები უცვლელი რჩება.
    //თუ ჩანაცვლების შემდეგ ერთ ლექსიკონში ორი გასაღები დაემთხვა, პროექტი არ იქმნება
    public static ProjectTemplateApplyResult Apply(ProjectModel template, IReadOnlyDictionary<string, string> values)
    {
        List<string> errors = [];
        JToken replaced = Replace(JObject.FromObject(template), values, errors, string.Empty);
        if (errors.Count > 0)
        {
            return new ProjectTemplateApplyResult(null, string.Join("; ", errors));
        }

        //ობიექტის JSON-იდან ToObject null-ს არ აბრუნებს
        var project = replaced.ToObject<ProjectModel>()!;
        return new ProjectTemplateApplyResult(project, null);
    }

    private static void CollectNames(JToken token, List<string> names)
    {
        switch (token)
        {
            case JObject obj:
                foreach (JProperty property in obj.Properties())
                {
                    AddNames(property.Name, names);
                    CollectNames(property.Value, names);
                }

                break;
            case JArray array:
                foreach (JToken item in array)
                {
                    CollectNames(item, names);
                }

                break;
            case JValue { Type: JTokenType.String } value:
                AddNames(value.ToString(CultureInfo.InvariantCulture), names);
                break;
        }
    }

    private static void AddNames(string text, List<string> names)
    {
        foreach (string name in PlaceholderRegex().Matches(text).Select(match => match.Groups[1].Value)
                     .Where(name => !names.Contains(name, StringComparer.Ordinal)))
        {
            names.Add(name);
        }
    }

    private static JToken Replace(JToken token, IReadOnlyDictionary<string, string> values, List<string> errors,
        string path)
    {
        switch (token)
        {
            case JObject obj:
                var newObj = new JObject();
                foreach (JProperty property in obj.Properties())
                {
                    string name = ReplaceText(property.Name, values);
                    string propertyPath = path.Length == 0 ? name : $"{path}.{name}";
                    if (newObj.ContainsKey(name))
                    {
                        errors.Add($"{propertyPath} is repeated after the replacement");
                        continue;
                    }

                    newObj.Add(name, Replace(property.Value, values, errors, propertyPath));
                }

                return newObj;
            case JArray array:
                return new JArray(array.Select(item => Replace(item, values, errors, path)));
            case JValue { Type: JTokenType.String } value:
                return new JValue(ReplaceText(value.ToString(CultureInfo.InvariantCulture), values));
            default:
                return token.DeepClone();
        }
    }

    private static string ReplaceText(string text, IReadOnlyDictionary<string, string> values)
    {
        return PlaceholderRegex().Replace(text,
            match => values.TryGetValue(match.Groups[1].Value, out string? value) ? value : match.Value);
    }

    [GeneratedRegex(@"\{([^{}\r\n]+)\}", RegexOptions.CultureInvariant)]
    private static partial Regex PlaceholderRegex();
}
