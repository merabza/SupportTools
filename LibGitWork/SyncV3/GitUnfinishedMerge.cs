using System;
using System.Collections.Generic;
using System.IO;

namespace LibGitWork.SyncV3;

//შეჩერებული merge ან rebase: pull კონფლიქტზე ჩერდება და ფოლდერში კონფლიქტის ნიშნებს (<<<<<<< ======= >>>>>>>) და
//MERGE_HEAD-ს ტოვებს. ასეთ ფოლდერზე add . და commit merge-ს ნიშნებიანად დაასრულებდა და remote-ზე გაგზავნიდა
//(2026-12-05, AppCliTools-ის Directory.Packages.props), ამიტომ V2 და V3 მას არ კომიტავენ და შეცდომად აჩვენებენ.
//ოპერაცია git-ის ფოლდერის ფაილებით დგინდება, git-ის პროცესის გარეშე
internal static class GitUnfinishedMerge
{
    private const string Merge = "merge";
    private const string Rebase = "rebase";

    //null, როცა ფოლდერში დაუსრულებელი merge, rebase ან შეუთავსებელი ფაილი არ არის, თორემ შეცდომის ტექსტი
    public static string? Describe(string folder, IReadOnlyList<string> unmergedFiles)
    {
        string? operation = FindOperation(folder);
        if (operation is null && unmergedFiles.Count == 0)
        {
            return null;
        }

        string conflicts = unmergedFiles.Count == 0
            ? "no conflicted files left"
            : $"conflicts in {string.Join(", ", unmergedFiles)}";
        string finish = operation == Rebase
            ? "git rebase --continue, or git rebase --abort"
            : "git commit, or git merge --abort";
        return
            $"has an unfinished {operation ?? Merge} ({conflicts}): resolve the {operation ?? Merge} by hand (fix the files, git add, {finish}) and sync again";
    }

    private static string? FindOperation(string folder)
    {
        string? gitFolder = FindGitFolder(folder);
        if (gitFolder is null)
        {
            return null;
        }

        if (File.Exists(Path.Combine(gitFolder, "MERGE_HEAD")))
        {
            return Merge;
        }

        return Directory.Exists(Path.Combine(gitFolder, "rebase-merge")) ||
               Directory.Exists(Path.Combine(gitFolder, "rebase-apply"))
            ? Rebase
            : null;
    }

    //.git ჩვეულებრივ ფოლდერია; worktree-ში და submodule-ში კი ფაილი "gitdir: <გზა>" სტრიქონით
    private static string? FindGitFolder(string folder)
    {
        string dotGit = Path.Combine(folder, ".git");
        if (Directory.Exists(dotGit))
        {
            return dotGit;
        }

        if (!File.Exists(dotGit))
        {
            return null;
        }

        const string prefix = "gitdir:";
        foreach (string line in File.ReadLines(dotGit))
        {
            if (line.StartsWith(prefix, StringComparison.Ordinal))
            {
                return Path.GetFullPath(Path.Combine(folder, line[prefix.Length..].Trim()));
            }
        }

        return null;
    }
}
