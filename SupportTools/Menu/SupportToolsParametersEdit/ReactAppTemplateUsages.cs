using System.Collections.Generic;
using System.Linq;
using AppCliTools.CliParametersEdit;
using SupportTools.Menu.CreateProject;
using SupportToolsData.Models;

namespace SupportTools.Menu.SupportToolsParametersEdit;

//React აპის შაბლონის გამოყენების ადგილები: ახალი პროექტების შემქმნელის შაბლონები (Project Creator/{შაბლონი}, მათი
//React Template Name). სახელი შაბლონის მენიუს გზაა და ის ბმულიცაა. React Template Name შაბლონის მენიუში მხოლოდ
//Use React-ისას ჩანს (TemplateCruder), ამიტომ სხვა შემთხვევაში ადგილს ეს პარამეტრი აწერია; ის იმავე მენიუშია
public static class ReactAppTemplateUsages
{
    private static readonly string UseReactIsOff = $"({UsagePlaces.FieldName(nameof(TemplateModel.UseReact))} is off)";

    public static List<ItemUsage> Find(SupportToolsParameters parameters, string reactAppTemplateName)
    {
        Dictionary<string, TemplateModel>? templates = parameters.AppProjectCreatorAllParameters?.Templates;
        if (templates is null)
        {
            return [];
        }

        //შაბლონები Project Creator-ის მენიუში სახელის რიგითაა
        return
        [
            .. templates.Where(x => x.Value.ReactTemplateName == reactAppTemplateName).OrderBy(x => x.Key)
                .Select(x => CreateUsage($"{ProjectCreatorSubMenuCliMenuCommand.MenuName}/{x.Key}", x.Value))
        ];
    }

    private static ItemUsage CreateUsage(string templateLink, TemplateModel template)
    {
        return template.UseReact
            ? new ItemUsage(templateLink, templateLink)
            : new ItemUsage($"{templateLink} {UseReactIsOff}", templateLink);
    }
}
