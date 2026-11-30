namespace LibAppInstallWork.AppSettingsCheck;

public enum EAppSettingsDifferenceKind
{
    //ატვირთვის ფაილს პარამეტრი (ან მთელი სექცია) აკლია
    Missing,

    //ატვირთვის ფაილში პარამეტრი ცარიელია
    NotFilled,

    //ატვირთვის ფაილის პარამეტრი (ან მთელი სექცია) appsettings.json-სა და User Secrets-ში არ არის
    Extra
}
