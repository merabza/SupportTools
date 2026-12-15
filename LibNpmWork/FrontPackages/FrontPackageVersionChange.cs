using System;
using System.Collections.Generic;
using System.Linq;

namespace LibNpmWork.FrontPackages;

//ფრონტის package.json-ის პაკეტის ვერსია სამუშაო ასლში დაყენების შემდეგ (OldSpec == NewSpec - უცვლელია)
internal sealed record FrontPackageVersionChange(string Section, string Name, string? OldSpec, string? NewSpec)
{
    public bool IsChanged => !string.Equals(OldSpec, NewSpec, StringComparison.Ordinal);

    public bool IsMajor => IsChanged && OldSpec is not null && NewSpec is not null &&
                           FrontPackageVersions.IsMajorChange(OldSpec, NewSpec);

    //ფრონტის თითო პაკეტისთვის ახალი ვერსია, სახელით მოძებნილი (npm-ს პაკეტი სხვა განყოფილებაში შეეძლო გადაეტანა)
    public static List<FrontPackageVersionChange> Compare(List<FrontPackageDependency> oldDependencies,
        List<FrontPackageDependency> newDependencies)
    {
        Dictionary<string, string?> newSpecs = new(StringComparer.Ordinal);
        foreach (FrontPackageDependency dependency in newDependencies)
        {
            newSpecs.TryAdd(dependency.Name, dependency.Spec);
        }

        return
        [
            .. oldDependencies.Select(x =>
                new FrontPackageVersionChange(x.Section, x.Name, x.Spec, newSpecs.GetValueOrDefault(x.Name)))
        ];
    }
}
