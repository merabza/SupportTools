using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json.Linq;

namespace LibAppInstallWork.AppSettingsCheck;

//appsettings ფაილის პარამეტრები ფაილში მათი რიგით, ისე, როგორც მათ .NET-ის კონფიგურაცია კითხულობს: გასაღები რეგისტრს
//არ არჩევს და ერთნაირი გასაღებიდან ბოლო მოქმედებს. User Secrets-ის ფაილში გასაღები ხშირად ":"-იანია
//("EmailSettings:SmtpServer"), რაც ჩადგმული სექციის იგივე გასაღებია
public sealed class AppSettingsParameters
{
    private readonly Dictionary<string, int> _indexByKey = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<AppSettingsParameter> _items = [];

    public IReadOnlyList<AppSettingsParameter> Items => _items;

    //json-ის ზედა დონე ობიექტი უნდა იყოს, როგორც კონფიგურაციას სჭირდება. სხვა შემთხვევაში JsonReaderException-ია
    public static AppSettingsParameters Parse(string json)
    {
        var parameters = new AppSettingsParameters();
        parameters.AddToken(JObject.Parse(json), string.Empty);
        return parameters;
    }

    //მომდევნო წყარო (User Secrets) წინას ზემოდან ედება: არსებული გასაღების მნიშვნელობა იცვლება, ახალი ბოლოს ემატება
    public void Overlay(AppSettingsParameters other)
    {
        foreach (AppSettingsParameter parameter in other._items)
        {
            Set(parameter);
        }
    }

    private void AddToken(JToken token, string key)
    {
        switch (token)
        {
            case JObject jObject:
                //ცარიელი ობიექტი კონფიგურაციაში ცარიელი მნიშვნელობის გასაღებია
                if (jObject.Count == 0 && key.Length > 0)
                {
                    Set(new AppSettingsParameter(key, true));
                }

                foreach (JProperty property in jObject.Properties())
                {
                    AddToken(property.Value, key.Length == 0 ? property.Name : $"{key}:{property.Name}");
                }

                break;
            case JArray jArray:
                //ცარიელი მასივიც
                if (jArray.Count == 0)
                {
                    Set(new AppSettingsParameter(key, true));
                }

                for (int i = 0; i < jArray.Count; i++)
                {
                    AddToken(jArray[i], $"{key}:{i.ToString(CultureInfo.InvariantCulture)}");
                }

                break;
            default:
                Set(new AppSettingsParameter(key, IsEmptyValue(token)));
                break;
        }
    }

    private static bool IsEmptyValue(JToken token)
    {
        return token.Type switch
        {
            JTokenType.Null or JTokenType.Undefined => true,
            JTokenType.String => string.IsNullOrWhiteSpace((string?)token),
            _ => false
        };
    }

    private void Set(AppSettingsParameter parameter)
    {
        if (_indexByKey.TryGetValue(parameter.Key, out int index))
        {
            _items[index] = parameter;
            return;
        }

        _indexByKey.Add(parameter.Key, _items.Count);
        _items.Add(parameter);
    }
}
