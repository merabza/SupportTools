using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using Newtonsoft.Json;

namespace LibAppInstallWork.AppSettingsCheck;

//ატვირთვის ფაილის (App Settings Json Source File) შედარება სოლუშენის გამშვები (მთავარი) პროექტის ფოლდერის
//appsettings.json-თან, რომელსაც ამ პროექტის User Secrets ადევს. ატვირთვის ფაილი ისეა აღებული, როგორც მას ატვირთვა
//აგზავნის: PrepareAppSettingsParametersAction მას მის ფოლდერში მდებარე ერთადერთი csproj-ის User Secrets-ს უმატებს.
//შეცდომის ტექსტში ფაილების მნიშვნელობები არ ჩანს (მათში საიდუმლოებებია)
public static class AppSettingsFileChecker
{
    public const string AppSettingsJsonFileName = "appsettings.json";

    public static AppSettingsFileCheck? Check(string mainProjectFileName, string uploadFileName, out string? error)
    {
        return Check(mainProjectFileName, uploadFileName, UserSecretFileNameDetector.GetFileName, out error);
    }

    //csproj-ის User Secrets-ის ფაილის სახელი პარამეტრადაა გამოტანილი, რომ ტესტებმა ის დროებით ფოლდერში მოძებნონ
    internal static AppSettingsFileCheck? Check(string mainProjectFileName, string uploadFileName,
        Func<string, string?> getUserSecretsFileName, out string? error)
    {
        if (!File.Exists(mainProjectFileName))
        {
            error = $"Main project file {mainProjectFileName} does not exist";
            return null;
        }

        string appSettingsFileName = Path.Combine(Path.GetDirectoryName(mainProjectFileName) ?? string.Empty,
            AppSettingsJsonFileName);
        if (!File.Exists(appSettingsFileName))
        {
            error = $"{appSettingsFileName} does not exist";
            return null;
        }

        if (!File.Exists(uploadFileName))
        {
            error = $"App Settings Json Source File {uploadFileName} does not exist";
            return null;
        }

        AppSettingsParameters? reference = Read(appSettingsFileName, out error);
        if (reference is null || !TryGetUserSecretsFileName(mainProjectFileName, getUserSecretsFileName,
                out string? userSecretsFileName, out error))
        {
            return null;
        }

        bool userSecretsAdded = false;
        if (userSecretsFileName is not null && File.Exists(userSecretsFileName))
        {
            if (!TryOverlay(reference, userSecretsFileName, out error))
            {
                return null;
            }

            userSecretsAdded = true;
        }

        AppSettingsParameters? upload = Read(uploadFileName, out error);
        if (upload is null || !TryGetUploadUserSecretsFileName(uploadFileName, getUserSecretsFileName,
                out string? uploadUserSecretsFileName, out error))
        {
            return null;
        }

        if (uploadUserSecretsFileName is not null && !TryOverlay(upload, uploadUserSecretsFileName, out error))
        {
            return null;
        }

        return new AppSettingsFileCheck(appSettingsFileName, userSecretsFileName, userSecretsAdded, uploadFileName,
            uploadUserSecretsFileName, AppSettingsComparer.Compare(reference, upload));
    }

    private static bool TryOverlay(AppSettingsParameters parameters, string userSecretsFileName, out string? error)
    {
        AppSettingsParameters? userSecrets = Read(userSecretsFileName, out error);
        if (userSecrets is null)
        {
            return false;
        }

        parameters.Overlay(userSecrets);
        return true;
    }

    //ატვირთვის ფაილის ფოლდერში ერთადერთი csproj-ის არსებული User Secrets-ის ფაილი, როგორც
    //PrepareAppSettingsParametersAction-ში. რამდენიმე csproj-ზე ატვირთვის მომზადებაც ვერ ხერხდება
    private static bool TryGetUploadUserSecretsFileName(string uploadFileName,
        Func<string, string?> getUserSecretsFileName, out string? userSecretsFileName, out string? error)
    {
        userSecretsFileName = null;
        error = null;
        string? folder = Path.GetDirectoryName(uploadFileName);
        if (string.IsNullOrEmpty(folder))
        {
            return true;
        }

        FileInfo[] projectFiles =
        [
            .. new DirectoryInfo(folder).GetFiles()
                .Where(x => string.Equals(Path.GetExtension(x.Name), ".csproj", StringComparison.Ordinal))
        ];
        if (projectFiles.Length > 1)
        {
            error = $"{folder} has more than one csproj file, so the upload can not be prepared either";
            return false;
        }

        if (projectFiles.Length == 0)
        {
            return true;
        }

        if (!TryGetUserSecretsFileName(projectFiles[0].FullName, getUserSecretsFileName, out string? fileName,
                out error))
        {
            return false;
        }

        if (fileName is not null && File.Exists(fileName))
        {
            userSecretsFileName = fileName;
        }

        return true;
    }

    private static bool TryGetUserSecretsFileName(string projectFileName, Func<string, string?> getUserSecretsFileName,
        out string? userSecretsFileName, out string? error)
    {
        userSecretsFileName = null;
        error = null;
        try
        {
            userSecretsFileName = getUserSecretsFileName(projectFileName);
            return true;
        }
        catch (InvalidOperationException)
        {
            error = $"{projectFileName} has more than one UserSecretsId";
        }
        catch (XmlException ex)
        {
            error = $"{projectFileName} is not valid xml: {ex.Message}";
        }
        catch (IOException ex)
        {
            error = $"{projectFileName} can not be read: {ex.Message}";
        }
        catch (UnauthorizedAccessException ex)
        {
            error = $"{projectFileName} can not be read: {ex.Message}";
        }

        return false;
    }

    private static AppSettingsParameters? Read(string fileName, out string? error)
    {
        error = null;
        try
        {
            return AppSettingsParameters.Parse(File.ReadAllText(fileName));
        }
        catch (JsonReaderException ex)
        {
            //Json.NET-ის შეტყობინებაში ფაილის შიგთავსის ნაწილი შეიძლება ერიოს, ამიტომ მხოლოდ ადგილი ჩანს
            error =
                $"{fileName} is not a valid json object (line {ex.LineNumber.ToString(CultureInfo.InvariantCulture)}, position {ex.LinePosition.ToString(CultureInfo.InvariantCulture)})";
        }
        catch (IOException ex)
        {
            error = $"{fileName} can not be read: {ex.Message}";
        }
        catch (UnauthorizedAccessException ex)
        {
            error = $"{fileName} can not be read: {ex.Message}";
        }

        return null;
    }
}
