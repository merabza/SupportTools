using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;

namespace LibAppInstallWork.BuiltPackages;

//პროექტის git-ების ბოლო ცვლილების დრო: ყველაზე ახალი commit-ის დრო (ლოკალურ დროში). ფოლდერი, რომელიც არ არსებობს
//ან git-ი არ არის, ან ფოლდერი, რომელშიც დაუკომიტებელი ცვლილებებია, დროს ვერ გვაძლევს: მაშინ Reason შევსებულია
//და პაკეტი თავიდან უნდა დაიბილდოს
public sealed record SourceCodeLastChange(DateTime? LastCommitTime, string? Reason)
{
    private const string Git = "git";

    public static SourceCodeLastChange Read(IReadOnlyList<string> gitFolders, string? gitExecutablePath)
    {
        string git = string.IsNullOrWhiteSpace(gitExecutablePath) ? Git : gitExecutablePath;
        DateTime? last = null;
        foreach (string folder in gitFolders)
        {
            if (!Directory.Exists(folder))
            {
                return new SourceCodeLastChange(null, $"folder {folder} does not exist");
            }

            string? status = RunGit(git, folder, "status", "--porcelain", "--untracked-files=normal");
            if (status is null)
            {
                return new SourceCodeLastChange(null, $"cannot read the git status of {folder}");
            }

            if (status.Trim().Length > 0)
            {
                return new SourceCodeLastChange(null, $"{folder} has uncommitted changes");
            }

            string? commitTime = RunGit(git, folder, "log", "-1", "--format=%ct");
            if (commitTime is null || !long.TryParse(commitTime.Trim(), NumberStyles.None, CultureInfo.InvariantCulture,
                    out long seconds))
            {
                return new SourceCodeLastChange(null, $"cannot read the last commit of {folder}");
            }

            DateTime time = DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime;
            if (last is null || time > last)
            {
                last = time;
            }
        }

        return last is null
            ? new SourceCodeLastChange(null, "the project has no git folders")
            : new SourceCodeLastChange(last, null);
    }

    //git-ის გამოტანა, ან null, როცა ბრძანება ვერ შესრულდა. git არაფერს ეკითხება მომხმარებელს
    private static string? RunGit(string git, string folder, params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(git)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add("-C");
        startInfo.ArgumentList.Add(folder);
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        startInfo.Environment["GIT_TERMINAL_PROMPT"] = "0";

        try
        {
            using var process = new Process();
            process.StartInfo = startInfo;
            //stderr ასინქრონულად იკითხება, რომ სავსე pipe-ზე პროცესი არ გაიჭედოს
            process.ErrorDataReceived += (_, _) => { };
            process.Start();
            process.StandardInput.Close();
            process.BeginErrorReadLine();
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0 ? output : null;
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException)
        {
            return null;
        }
    }
}
