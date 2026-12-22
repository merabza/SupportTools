using System.Collections.Generic;
using ParametersManagement.LibDatabaseParameters;
using SystemTools.SystemToolsShared;

namespace SupportToolsData.Models;

public sealed class ServerInfoModel : ItemData
{
    public string? ServerName { get; set; }
    public string? EnvironmentName { get; set; }
    public string? WebAgentNameForCheck { get; set; }
    public int ServerSidePort { get; set; }
    public string? ApiVersionId { get; set; }
    public string? AppSettingsJsonSourceFileName { get; set; }

    public string? AppSettingsEncodedJsonFileName { get; set; }

    //public string? InstallScriptFileName { get; set; }
    public string? ServiceUserName { get; set; }

    //სერვისის პორტების (App Settings Json Source File-ის Kestrel-ის Endpoints) გახსნა სერვერის firewall-ში
    //ინსტალაციისა და საინსტალაციო სკრიპტის მიერ
    public bool OpenPort { get; set; }

    //Vite-ის mode, რომლითაც publish-ის დროს ფრონტი იბილდება (dotnet publish-ს /p:SpaMode=... გადაეცემა და აპის
    //csproj-ის PublishSpa target-ი მას npm run build -- --mode-ით უშვებს, ანუ ფრონტი .env.{mode} ფაილს იღებს).
    //ცარიელი — არაფერი გადაეცემა და csproj-ის ნაგულისხმევი (production) მოქმედებს
    public string? SpaEnvMode { get; set; }

    //IsHtml ტიპის პროექტისთვის: სერვერზე ფოლდერი, რომელშიც Update Html public_html-ის ფაილებს სრული სარკით გაშლის
    //(მაგ. /home/corpora/public_html). ახალ ფაილებს ამ ფოლდერის მფლობელი და ჯგუფი ენიჭებათ
    public string? HtmlDeployFolder { get; set; }

    //საიტის დომენი (მაგ. app.grammar.ge) დროებით გვერდზე გადასართავად. სერვერის nginx-ს ამ დომენის
    // /etc/nginx/sites-available/{SiteDomain}.conf ფაილი უნდა ჰქონდეს
    public string? SiteDomain { get; set; }

    public List<EProjectServerTools>? AllowToolsList { get; set; }

    //public DatabasesExchangeParameters? DatabasesExchangeParameters { get; set; }
    public DatabaseParameters? CurrentDatabaseParameters { get; init; }
    public DatabaseParameters? NewDatabaseParameters { get; init; }

    public override string GetItemKey()
    {
        return $"{ServerName}|{EnvironmentName}";
    }
}
