namespace SupportTools.Models;

//გარემოს გამოყენების ადგილი. Name გარემოს მენიუში ჩანს, MenuLink კი იმ მენიუს ბმულია (მთავარი მენიუდან მენიუს
//ჩანაწერების სახელები "/"-ით), რომელშიც პროგრამა ამ ჩანაწერის არჩევისას გადადის
public sealed record EnvironmentUsage(string Name, string MenuLink);
