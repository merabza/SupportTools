using SupportToolsData.Models;

namespace SupportTools.Menu.ProjectTemplates;

//შაბლონიდან შექმნილი პროექტი, ან შეცდომა, რის გამოც ის ვერ შეიქმნა
public sealed record ProjectTemplateApplyResult(ProjectModel? Project, string? Error);
