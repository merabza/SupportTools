using System;
using AppCliTools.LibDataInput;

namespace LibAppInstallWork.BuiltPackages;

//Prog Publisher-ის კითხვა აუცილებელი დაბილდვის შესახებ. კონსოლის გარეშე (გადამისამართებული შეტანა) კითხვა შეუძლებელია
//და პასუხი "არა"-ა, ანუ არსებული პაკეტი რჩება; --allyes ყოველთვის "დიახ"-ს აბრუნებს
internal static class RebuildQuestion
{
    public static bool Ask(string question)
    {
        return (Inputer.AnswerYesToAll || !Console.IsInputRedirected) && Inputer.InputBool(question, false);
    }
}
