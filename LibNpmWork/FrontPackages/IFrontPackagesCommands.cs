using System.Collections.Generic;
using SystemTools.SharedKernel;

namespace LibNpmWork.FrontPackages;

//Update Front Npm Packages-ის გარე ბრძანებები: npm, create-vite, git status და NuGet-ის ვერსიების სია. ცალკეა, რომ
//ტესტებმა npm და git არ გაუშვან
public interface IFrontPackagesCommands
{
    Result<string> GetNpmVersion();

    //folder-ის git-ში fileNames ფაილების დაუკომიტებელი ცვლილებები (git status --porcelain-ის გამოტანა, ცარიელი - არ არის)
    Result<string> GetGitStatus(string folder, IReadOnlyList<string> fileNames);

    //parentFolder-ში projectName ფოლდერად create-vite-ის react-ts შაბლონის შექმნა, useEslint-ით ESLint-ის ვარიანტი
    Result CreateViteProject(string parentFolder, string projectName, bool useEslint);

    Result Install(string folder);

    //პაკეტების დაყენება ვერსიის მითითების გარეშე, saveDev-ით devDependencies-ში
    Result InstallPackages(string folder, IReadOnlyList<string> packageNames, bool saveDev);

    Result CleanInstall(string folder);

    Result RunScript(string folder, string scriptName);

    //Microsoft.VisualStudio.JavaScript.SDK-ის ვერსიების სია NuGet-იდან (v3-flatcontainer-ის index.json)
    Result<string> GetJavaScriptSdkVersionsJson();
}
