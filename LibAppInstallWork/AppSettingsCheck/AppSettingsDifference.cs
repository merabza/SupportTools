namespace LibAppInstallWork.AppSettingsCheck;

//შედარების ერთი სტრიქონი. Key არის პარამეტრის გასაღები ან სექცია, რომელიც მეორე მხარეს მთლიანად აკლია; სექციისთვის
//ParametersCount მისი პარამეტრების რაოდენობაა (მასივის ელემენტები ფორმით ითვლება), პარამეტრისთვის — 1. Missing-ისა და
//NotFilled-ისთვის EmptyInReference ნიშნავს, რომ appsettings.json-სა და User Secrets-შიც ცარიელია
public sealed record AppSettingsDifference(
    EAppSettingsDifferenceKind Kind,
    string Key,
    int ParametersCount,
    bool EmptyInReference);
