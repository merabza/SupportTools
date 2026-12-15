using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LibNpmWork.FrontPackages;

//package.json-ის კითხვა და სამუშაო ასლისთვის მომზადება. თვისებების რიგი უცვლელი რჩება (JsonNode), ჩაწერა კი npm-ის
//ფორმატითაა: ორი ჰარით, LF-ით, ბოლო ახალი ხაზით და &&-ისა თუ არა-ASCII სიმბოლოების escape-ის გარეშე
internal static class FrontPackageJsonFile
{
    public const string FileName = "package.json";
    public const string LockFileName = "package-lock.json";
    public const string Dependencies = "dependencies";
    public const string DevDependencies = "devDependencies";
    private const string Scripts = "scripts";

    private static readonly string[] Sections = [Dependencies, DevDependencies];

    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    //dependencies-ისა და devDependencies-ის პაკეტები ფაილის რიგით
    public static List<FrontPackageDependency> ReadDependencies(string json)
    {
        JsonObject root = ParseObject(json);
        List<FrontPackageDependency> dependencies = [];
        foreach (string section in Sections)
        {
            if (root[section] is JsonObject sectionObject)
            {
                dependencies.AddRange(sectionObject.Select(x =>
                    new FrontPackageDependency(section, x.Key, GetString(x.Value))));
            }
        }

        return dependencies;
    }

    //სახელი → ვერსიის აღწერა ორივე განყოფილებიდან (თუ პაკეტი ორივეშია, dependencies-ისა)
    public static Dictionary<string, string> ReadSpecs(string json)
    {
        Dictionary<string, string> specs = new(StringComparer.Ordinal);
        foreach (FrontPackageDependency dependency in ReadDependencies(json))
        {
            if (dependency.Spec is not null)
            {
                specs.TryAdd(dependency.Name, dependency.Spec);
            }
        }

        return specs;
    }

    public static bool HasScript(string json, string scriptName)
    {
        return ParseObject(json)[Scripts] is JsonObject scripts && scripts.ContainsKey(scriptName);
    }

    //ფრონტის package.json სამუშაო ასლისთვის: შაბლონის პაკეტს შაბლონის ვერსია ეწერება, დანარჩენი registry-ის პაკეტი
    //ფაილიდან ამოიღება, რომ ვერსიის გარეშე დაყენდეს. registry-ის გარეშე პაკეტი (file:, git, npm:) და ყველა სხვა ველი
    //(scripts, name, ...) უცვლელია
    public static FrontWorkPackageJson CreateWorkPackageJson(string projectJson,
        Dictionary<string, string> templateSpecs)
    {
        JsonObject root = ParseObject(projectJson);
        List<string> dependencies = [];
        List<string> devDependencies = [];
        foreach (string section in Sections)
        {
            if (root[section] is JsonObject sectionObject)
            {
                PrepareSection(sectionObject, templateSpecs, section == Dependencies ? dependencies : devDependencies);
            }
        }

        return new FrontWorkPackageJson(Write(root), dependencies, devDependencies);
    }

    internal static string Write(JsonNode root)
    {
        return root.ToJsonString(WriteOptions) + "\n";
    }

    private static void PrepareSection(JsonObject sectionObject, Dictionary<string, string> templateSpecs,
        List<string> packagesToInstall)
    {
        foreach (string name in sectionObject.Select(x => x.Key).ToList())
        {
            if (!FrontPackageVersions.IsRegistrySpec(GetString(sectionObject[name])))
            {
                continue;
            }

            if (templateSpecs.TryGetValue(name, out string? templateSpec))
            {
                sectionObject[name] = templateSpec;
                continue;
            }

            sectionObject.Remove(name);
            packagesToInstall.Add(name);
        }
    }

    private static string? GetString(JsonNode? node)
    {
        return node is JsonValue value && value.TryGetValue(out string? text) ? text : null;
    }

    private static JsonObject ParseObject(string json)
    {
        return JsonNode.Parse(json) as JsonObject ?? throw new JsonException("package.json is not a JSON object");
    }
}
