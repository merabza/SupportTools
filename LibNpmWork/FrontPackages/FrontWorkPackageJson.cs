using System.Collections.Generic;

namespace LibNpmWork.FrontPackages;

//სამუშაო ასლის package.json: შაბლონის პაკეტებს შაბლონის ვერსია აქვს, ვერსიის გარეშე დასაყენებელი პაკეტები კი ფაილიდან
//ამოღებულია და განყოფილებების მიხედვით აქაა ჩამოთვლილი
internal sealed record FrontWorkPackageJson(string Json, List<string> Dependencies, List<string> DevDependencies);
