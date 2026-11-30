using System;
using System.Collections.Generic;
using System.Linq;

namespace LibAppInstallWork.AppSettingsCheck;

//სერვერზე ასატვირთი ფაილის (upload) შედარება მთავარი პროექტის appsettings.json-თან, რომელსაც User Secrets ადევს
//(reference). გასაღები რეგისტრს არ არჩევს, მასივის ელემენტები ფორმით (AppSettingsParameter.Shape) ედარება.
//სექცია, რომელიც მეორე მხარეს მთლიანად აკლია, ერთ სტრიქონად ჩანს თავისი პარამეტრების რაოდენობით
public static class AppSettingsComparer
{
    public static AppSettingsComparison Compare(AppSettingsParameters reference, AppSettingsParameters upload)
    {
        var referenceIndex = new ShapeIndex(reference);
        var uploadIndex = new ShapeIndex(upload);

        var missingOrNotFilled = new DifferenceList();
        foreach (AppSettingsParameter parameter in reference.Items)
        {
            CheckReferenceParameter(parameter, referenceIndex, uploadIndex, missingOrNotFilled);
        }

        var extra = new DifferenceList();
        foreach (AppSettingsParameter parameter in upload.Items)
        {
            CheckUploadParameter(parameter, referenceIndex, extra);
        }

        return new AppSettingsComparison(missingOrNotFilled.ToDifferences(), extra.ToDifferences());
    }

    private static void CheckReferenceParameter(AppSettingsParameter parameter, ShapeIndex reference,
        ShapeIndex upload, DifferenceList differences)
    {
        string shape = parameter.Shape;
        List<AppSettingsParameter>? uploadParameters = upload.GetParameters(shape);
        if (uploadParameters is not null)
        {
            //ცარიელი მნიშვნელობა შეუვსებელია, თუ მის ქვეშ ატვირთვის ფაილში სხვა პარამეტრები არ არის
            if (!upload.HasSection(shape))
            {
                AddNotFilled(uploadParameters, reference.IsEmptyUnder(shape), differences);
            }

            return;
        }

        //ატვირთვის ფაილში ამ გასაღების ქვეშ პარამეტრებია: მაგალითად appsettings.json-ის ცარიელი მასივი იქ შევსებულია
        if (upload.HasSection(shape))
        {
            return;
        }

        //უახლოესი ზედა სექცია, რომელიც ატვირთვის ფაილშია. თუ ის ცარიელი მნიშვნელობაა (ცარიელი ობიექტი ან მასივი),
        //სექცია შეუვსებელია. თუ სხვა პარამეტრებიანი სექციაა ან ჩვეულებრივი მნიშვნელობა, პარამეტრი აკლია
        foreach (string section in ShapeIndex.GetSections(shape).Reverse())
        {
            if (upload.HasSection(section))
            {
                break;
            }

            List<AppSettingsParameter>? sectionParameters = upload.GetParameters(section);
            if (sectionParameters is null)
            {
                continue;
            }

            if (sectionParameters.Any(x => x.IsEmpty))
            {
                AddNotFilled(sectionParameters, reference.IsEmptyUnder(section), differences);
                return;
            }

            break;
        }

        differences.Add(EAppSettingsDifferenceKind.Missing, upload.GetTopAbsentPart(shape), shape, parameter.IsEmpty);
    }

    private static void AddNotFilled(List<AppSettingsParameter> uploadParameters, bool emptyInReference,
        DifferenceList differences)
    {
        foreach (AppSettingsParameter uploadParameter in uploadParameters.Where(x => x.IsEmpty))
        {
            differences.Add(EAppSettingsDifferenceKind.NotFilled, uploadParameter.Key, uploadParameter.Key,
                emptyInReference);
        }
    }

    private static void CheckUploadParameter(AppSettingsParameter parameter, ShapeIndex reference,
        DifferenceList differences)
    {
        string shape = parameter.Shape;
        if (reference.Contains(shape))
        {
            return;
        }

        //appsettings.json-ის ცარიელი მნიშვნელობა (ცარიელი ობიექტი, მასივი ან სტრიქონი) სერვერისთვის შესავსებად დატოვებული
        //ადგილია, ამიტომ ატვირთვის ფაილში მის ქვეშ რაც არის, ზედმეტი არ არის
        foreach (string section in ShapeIndex.GetSections(shape).Reverse())
        {
            if (reference.HasSection(section))
            {
                break;
            }

            List<AppSettingsParameter>? sectionParameters = reference.GetParameters(section);
            if (sectionParameters is null)
            {
                continue;
            }

            if (sectionParameters.All(x => x.IsEmpty))
            {
                return;
            }

            break;
        }

        differences.Add(EAppSettingsDifferenceKind.Extra, reference.GetTopAbsentPart(shape), shape, false);
    }

    //ერთი მხარის პარამეტრები ფორმის მიხედვით და ყველა სექცია, რომლის ქვეშაც პარამეტრია
    private sealed class ShapeIndex
    {
        private readonly Dictionary<string, List<AppSettingsParameter>> _parametersByShape =
            new(StringComparer.OrdinalIgnoreCase);

        private readonly HashSet<string> _sections = [with(StringComparer.OrdinalIgnoreCase)];
        private readonly IReadOnlyList<AppSettingsParameter> _items;

        public ShapeIndex(AppSettingsParameters parameters)
        {
            _items = parameters.Items;
            foreach (AppSettingsParameter parameter in _items)
            {
                if (!_parametersByShape.TryGetValue(parameter.Shape, out List<AppSettingsParameter>? sameShape))
                {
                    sameShape = [];
                    _parametersByShape.Add(parameter.Shape, sameShape);
                }

                sameShape.Add(parameter);
                _sections.UnionWith(GetSections(parameter.Shape));
            }
        }

        //გასაღების ზედა სექციები, უმოკლესით დაწყებული: A:B:C → A, A:B
        public static IEnumerable<string> GetSections(string shape)
        {
            string[] segments = shape.Split(':');
            for (int count = 1; count < segments.Length; count++)
            {
                yield return string.Join(':', segments, 0, count);
            }
        }

        public List<AppSettingsParameter>? GetParameters(string shape)
        {
            return _parametersByShape.GetValueOrDefault(shape);
        }

        public bool HasSection(string shape)
        {
            return _sections.Contains(shape);
        }

        public bool Contains(string shape)
        {
            return _parametersByShape.ContainsKey(shape) || _sections.Contains(shape);
        }

        //ამ გასაღების და მის ქვეშ მყოფი ყველა პარამეტრი ცარიელია
        public bool IsEmptyUnder(string shape)
        {
            string sectionStart = $"{shape}:";
            return _items
                .Where(x => x.Shape.Equals(shape, StringComparison.OrdinalIgnoreCase) ||
                            x.Shape.StartsWith(sectionStart, StringComparison.OrdinalIgnoreCase)).All(x => x.IsEmpty);
        }

        //გასაღების უმოკლესი ნაწილი, რომელიც ამ მხარეს არ არის: სექცია, რომელიც მთლიანად აკლია, ან თავად გასაღები
        public string GetTopAbsentPart(string shape)
        {
            return GetSections(shape).FirstOrDefault(section => !Contains(section)) ?? shape;
        }
    }

    //სტრიქონები პირველი წევრის რიგით. სექციის სტრიქონი ერთ წევრზე მეტს აერთიანებს, ერთწევრიანი მისი გასაღებით ჩანს
    private sealed class DifferenceList
    {
        private readonly Dictionary<(EAppSettingsDifferenceKind, string), DifferenceGroup> _groupsByKey = new(
            new KindAndKeyComparer());

        private readonly List<DifferenceGroup> _groups = [];

        public void Add(EAppSettingsDifferenceKind kind, string key, string member, bool emptyInReference)
        {
            if (!_groupsByKey.TryGetValue((kind, key), out DifferenceGroup? group))
            {
                group = new DifferenceGroup(kind, key);
                _groupsByKey.Add((kind, key), group);
                _groups.Add(group);
            }

            group.Members.Add(member);
            group.EmptyInReference &= emptyInReference;
        }

        public List<AppSettingsDifference> ToDifferences()
        {
            return
            [
                .. _groups.Select(group => group.Members.Count == 1
                    ? new AppSettingsDifference(group.Kind, group.Members.Single(), 1, group.EmptyInReference)
                    : new AppSettingsDifference(group.Kind, group.Key, group.Members.Count, group.EmptyInReference))
            ];
        }
    }

    private sealed class DifferenceGroup
    {
        // ReSharper disable once ConvertToPrimaryConstructor
        public DifferenceGroup(EAppSettingsDifferenceKind kind, string key)
        {
            Kind = kind;
            Key = key;
        }

        public EAppSettingsDifferenceKind Kind { get; }
        public string Key { get; }
        public HashSet<string> Members { get; } = [with(StringComparer.OrdinalIgnoreCase)];
        public bool EmptyInReference { get; set; } = true;
    }

    private sealed class KindAndKeyComparer : IEqualityComparer<(EAppSettingsDifferenceKind, string)>
    {
        public bool Equals((EAppSettingsDifferenceKind, string) x, (EAppSettingsDifferenceKind, string) y)
        {
            return x.Item1 == y.Item1 && string.Equals(x.Item2, y.Item2, StringComparison.OrdinalIgnoreCase);
        }

        public int GetHashCode((EAppSettingsDifferenceKind, string) obj)
        {
            return HashCode.Combine(obj.Item1, StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Item2));
        }
    }
}
