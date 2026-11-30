using System.Linq;

namespace LibAppInstallWork.AppSettingsCheck;

//appsettings-ის ერთი პარამეტრი .NET-ის კონფიგურაციის გასაღებით: სექციები ":"-ით, მასივის ელემენტი თავისი ნომრით
//(Serilog:WriteTo:0:Name). ცარიელია null, ცარიელი ან მხოლოდ ჰარებისგან შემდგარი სტრიქონი და ცარიელი ობიექტი ან მასივი
public sealed class AppSettingsParameter
{
    //მასივის ელემენტის ნომრის ადგილი Shape-ში
    public const string ArrayElement = "[]";

    // ReSharper disable once ConvertToPrimaryConstructor
    public AppSettingsParameter(string key, bool isEmpty)
    {
        Key = key;
        IsEmpty = isEmpty;
        Shape = string.Join(':', key.Split(':').Select(segment => IsArrayIndex(segment) ? ArrayElement : segment));
    }

    public string Key { get; }
    public bool IsEmpty { get; }

    //გასაღები, რომელშიც მასივის ელემენტის ნომერი []-ითაა შეცვლილი. მასივის ელემენტები ერთმანეთს ფორმით ედარება:
    //მათი რაოდენობა და რიგი მნიშვნელობაა და არა სტრუქტურა
    public string Shape { get; }

    private static bool IsArrayIndex(string segment)
    {
        return segment.Length > 0 && segment.All(char.IsAsciiDigit);
    }
}
