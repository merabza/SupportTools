using System.Collections.Generic;

namespace LibAppInstallWork.AppSettingsCheck;

//MissingOrNotFilled — appsettings.json-ის (User Secrets-ით) რიგით, Extra — ატვირთვის ფაილის რიგით
public sealed record AppSettingsComparison(
    IReadOnlyList<AppSettingsDifference> MissingOrNotFilled,
    IReadOnlyList<AppSettingsDifference> Extra);
