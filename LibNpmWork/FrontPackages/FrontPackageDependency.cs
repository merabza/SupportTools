namespace LibNpmWork.FrontPackages;

//package.json-ის ერთი პაკეტი: განყოფილება (dependencies ან devDependencies), სახელი და ვერსიის აღწერა (spec). ვერსია,
//რომელიც ტექსტი არ არის, null-ია
internal sealed record FrontPackageDependency(string Section, string Name, string? Spec);
