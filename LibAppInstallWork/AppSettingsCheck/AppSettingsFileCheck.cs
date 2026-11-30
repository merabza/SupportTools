namespace LibAppInstallWork.AppSettingsCheck;

//"Check App Settings file"-ის შედეგი. UserSecretsFileName არის მთავარი პროექტის User Secrets-ის ფაილი (null, თუ csproj-ს
//UserSecretsId არ აქვს), UserSecretsAdded — ის არსებობს და appsettings.json-ს დაედო. UploadUserSecretsFileName არის
//User Secrets, რომელსაც ატვირთვა თავად უმატებს ატვირთვის ფაილს (მის ფოლდერში csproj-ია), სხვა შემთხვევაში null
public sealed record AppSettingsFileCheck(
    string AppSettingsFileName,
    string? UserSecretsFileName,
    bool UserSecretsAdded,
    string UploadFileName,
    string? UploadUserSecretsFileName,
    AppSettingsComparison Comparison);
