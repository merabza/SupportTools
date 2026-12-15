using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace LibNpmWork.FrontPackages;

//npm-ის პაკეტების სახელებისა და ვერსიების აღწერების (spec) წესები
internal static partial class FrontPackageVersions
{
    //npm-ის სახელის მაქსიმალური სიგრძე
    private const int MaxPackageNameLength = 214;

    private static readonly char[] VersionPrefixChars = ['^', '~', '=', 'v', '>', '<', ' '];
    private static readonly char[] VersionEndChars = [' ', '|', '-', '+'];

    //სახელი ბრძანების ხაზზე npm.cmd-ის, ანუ cmd.exe-ის გავლით გადის, ამიტომ მხოლოდ npm-ის სახელის სიმბოლოებია
    //დასაშვები: სურვილისამებრ @scope/ და სახელი, რომელიც წერტილით ან ქვედა ტირით არ იწყება. დიდი ასოები ძველ პაკეტებს აქვს
    public static bool IsValidPackageName(string name)
    {
        return name.Length <= MaxPackageNameLength && PackageNameRegex().IsMatch(name);
    }

    //ვერსიის აღწერა npm registry-ის ვერსიას, დიაპაზონს ან ტეგს აღნიშნავს და არა ფაილს (file:), git-ს (git+, github:,
    //user/repo), URL-ს, alias-ს (npm:) ან workspace-ს. ასეთი პაკეტი ვერსიის გარეშე თავიდან არ ყენდება
    public static bool IsRegistrySpec(string? spec)
    {
        return spec is not null && !spec.Contains(':', StringComparison.Ordinal) &&
               !spec.Contains('/', StringComparison.Ordinal);
    }

    //მაჟორული ცვლილება: ვერსიის პირველი არანულოვანი ნაწილი შეიცვალა (semver-ით 0.x ვერსიებში minor-იც მაჟორულია)
    public static bool IsMajorChange(string oldSpec, string newSpec)
    {
        string? oldKey = GetCompatibilityKey(oldSpec);
        string? newKey = GetCompatibilityKey(newSpec);
        return oldKey is not null && newKey is not null && !string.Equals(oldKey, newKey, StringComparison.Ordinal);
    }

    //^6.7.2 → "6", ~0.4.19 → "0.4", 0.0.3 → "0.0.3", >=4.8.4 <6.1.0 → "4"; ვერსია, რომელიც ვერ იკითხება (*, latest) → null
    internal static string? GetCompatibilityKey(string spec)
    {
        string version = spec.TrimStart(VersionPrefixChars);
        int end = version.IndexOfAny(VersionEndChars);
        string[] parts = (end < 0 ? version : version[..end]).Split('.');
        if (!IsNumber(parts[0]))
        {
            return null;
        }

        if (parts[0] != "0")
        {
            return parts[0];
        }

        if (parts.Length < 2 || !IsNumber(parts[1]))
        {
            return null;
        }

        if (parts[1] != "0")
        {
            return $"0.{parts[1]}";
        }

        return parts.Length < 3 || !IsNumber(parts[2]) ? null : $"0.0.{parts[2]}";
    }

    private static bool IsNumber(string part)
    {
        return int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out _);
    }

    [GeneratedRegex(@"^(?:@[a-z0-9~-][a-z0-9._~-]*/)?[a-z0-9~-][a-z0-9._~-]*\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PackageNameRegex();
}
