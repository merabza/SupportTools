using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LibAppInstallWork;

//appsettings-ის Kestrel:Endpoints:<სახელი>:Url-ებში პორტის შეცვლა (ServerSidePort-ის რედაქტორისთვის). იცვლება მხოლოდ
//პორტის ციფრები, ფაილის დანარჩენი ტექსტი (ფორმატი, კომენტარები, სტრიქონების დაბოლოებები, BOM) უცვლელი რჩება
public static class KestrelPortChanger
{
    private static readonly byte[] Utf8Bom = [0xEF, 0xBB, 0xBF];

    //მკაცრი დეკოდერი: არასწორი UTF-8 ბაიტები DecoderFallbackException-ს ისვრის და ფაილი ჩუმად არ იცვლება
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    //oldPort-იანი Url-ების პორტი newPort ხდება. აბრუნებს ახალ ტექსტს, ან null-ს, თუ შესაცვლელი Url არ არის: oldPort-იანი
    //Url არ არის, ან მისი სტრიქონი ესკეიპებითაა ჩაწერილი (მაგალითად http:\/\/) და ადგილზე ვერ შეიცვლება
    public static string? ChangePort(string appSettingsJson, int oldPort, int newPort)
    {
        List<int> lineStarts = GetLineStarts(appSettingsJson);
        List<(int Index, int Length)> portDigits = [];
        foreach (JValue url in KestrelPortsReader.GetEndpointUrls(JObject.Parse(appSettingsJson)))
        {
            //GetEndpointUrls მხოლოდ სტრიქონებს იძლევა, JValue.ToString კი სტრიქონს ბრჭყალების გარეშე აბრუნებს
            string value = url.ToString(CultureInfo.InvariantCulture);
            (int Port, int Index, int Length)? port = KestrelPortsReader.FindPort(value);
            if (port?.Port != oldPort)
            {
                continue;
            }

            //Json.NET-ის LinePosition მნიშვნელობის შემდეგი სიმბოლოს ადგილია ტექსტის სტრიქონში (0-დან), ანუ დამხურავი
            //ბრჭყალი მის წინაა. ესკეიპებით ჩაწერილი სტრიქონი ტექსტში მნიშვნელობაზე გრძელია, ამიტომ მაშინ ბრჭყალის წინ
            //მნიშვნელობა არ წერია და Url ადგილზე ვერ შეიცვლება
            var lineInfo = (IJsonLineInfo)url;
            int valueStart = lineStarts[lineInfo.LineNumber - 1] + lineInfo.LinePosition - 1 - value.Length;
            if (!appSettingsJson.AsSpan(valueStart, value.Length).SequenceEqual(value))
            {
                continue;
            }

            (_, int index, int length) = port.GetValueOrDefault();
            portDigits.Add((valueStart + index, length));
        }

        if (portDigits.Count == 0)
        {
            return null;
        }

        var text = new StringBuilder(appSettingsJson);
        string newPortText = newPort.ToString(CultureInfo.InvariantCulture);
        //ბოლოდან თავისკენ, რომ ჩანაცვლებამ წინა ადგილები არ დაძრას
        foreach ((int index, int length) in portDigits.OrderByDescending(x => x.Index))
        {
            text.Remove(index, length).Insert(index, newPortText);
        }

        return text.ToString();
    }

    //ფაილში oldPort-იანი Url-ების პორტი newPort ხდება, ფაილის BOM და დანარჩენი ბაიტები რჩება. აბრუნებს null-ს, ან
    //მიზეზს, რის გამოც ფაილი არ შეიცვალა
    public static string? ChangePortInFile(string appSettingsFileName, int oldPort, int newPort)
    {
        try
        {
            byte[] bytes = File.ReadAllBytes(appSettingsFileName);
            bool hasBom = bytes.AsSpan().StartsWith(Utf8Bom);
            string? changed = ChangePort(StrictUtf8.GetString(bytes.AsSpan(hasBom ? Utf8Bom.Length : 0)), oldPort,
                newPort);
            if (changed is null)
            {
                return
                    $"App Settings Json Source File {appSettingsFileName} has no Kestrel endpoint Url with port {oldPort} that can be changed in place";
            }

            File.WriteAllText(appSettingsFileName, changed, new UTF8Encoding(hasBom));
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or DecoderFallbackException
                                      or JsonReaderException)
        {
            return $"App Settings Json Source File {appSettingsFileName} was not changed: {e.Message}";
        }
    }

    //სტრიქონების დასაწყისები ისე, როგორც Json.NET ითვლის: სტრიქონს ამთავრებს \r\n, \n და ცალკე მდგომი \r
    private static List<int> GetLineStarts(string text)
    {
        List<int> lineStarts = [0];
        for (int i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n' || text[i] == '\r' && (i + 1 == text.Length || text[i + 1] != '\n'))
            {
                lineStarts.Add(i + 1);
            }
        }

        return lineStarts;
    }
}
