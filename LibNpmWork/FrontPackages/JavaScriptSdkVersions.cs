using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Xml.Linq;

namespace LibNpmWork.FrontPackages;

//.esproj-ის JavaScript SDK-ის ვერსიები: მიმდინარე - Project-ის Sdk ატრიბუტიდან
//(Microsoft.VisualStudio.JavaScript.SDK/1.0.3173152), ბოლო - NuGet-ის v3-flatcontainer-ის index.json-იდან
internal static class JavaScriptSdkVersions
{
    //ფრონტის ფოლდერის პირველი .esproj (სახელით): ფაილის სახელი და SDK-ის ვერსია (ვერსიის გარეშე Sdk - null);
    //.esproj-ის გარეშე - null. XML-ის შეცდომაზე XmlException ვრცელდება
    public static (string EsprojFileName, string? Version)? ReadCurrentVersion(string frontFolder)
    {
        string? esprojFileName = Directory.EnumerateFiles(frontFolder, "*.esproj").Order(StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
        if (esprojFileName is null)
        {
            return null;
        }

        string? sdk = XDocument.Load(esprojFileName).Root?.Attribute("Sdk")?.Value;
        int slashIndex = sdk?.IndexOf('/', StringComparison.Ordinal) ?? -1;
        return (Path.GetFileName(esprojFileName), slashIndex < 0 ? null : sdk![(slashIndex + 1)..].Trim());
    }

    //NuGet-ის სიაში ვერსიები ზრდადობითაა: ბოლო ვერსია დეფისის (prerelease-ის) გარეშე. სიის გარეშე - null
    public static string? SelectLatestStableVersion(string versionsJson)
    {
        using JsonDocument document = JsonDocument.Parse(versionsJson);
        if (!document.RootElement.TryGetProperty("versions", out JsonElement versions) ||
            versions.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return versions.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString())
            .OfType<string>().LastOrDefault(x => !x.Contains('-', StringComparison.Ordinal));
    }
}
