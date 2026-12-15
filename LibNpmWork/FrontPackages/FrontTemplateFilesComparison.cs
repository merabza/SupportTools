using System.Collections.Generic;

namespace LibNpmWork.FrontPackages;

//შაბლონის ზედა დონის ფაილები, რომლებიც ფრონტში სხვაგვარია ან საერთოდ არ არის. მხოლოდ ანგარიშისთვისაა: ფრონტის
//კონფიგურაციის ფაილები ინსტრუმენტს არ ეცვლება
internal sealed record FrontTemplateFilesComparison(List<string> DifferentFiles, List<string> MissingFiles);
