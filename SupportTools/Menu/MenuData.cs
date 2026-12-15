using System.Collections.Generic;
using AppCliTools.CliTools.Menu.RecentCommandsList;
using SupportTools.Menu.BaGetter;
using SupportTools.Menu.CheckAllProjectsBuild;
using SupportTools.Menu.CheckAllProjectsSolutions;
using SupportTools.Menu.ClearAllGroupsAllSolutionsAllProjects;
using SupportTools.Menu.CreateNewProject;
using SupportTools.Menu.CreateProject;
using SupportTools.Menu.DistributeAllPackages;
using SupportTools.Menu.ImportProject;
using SupportTools.Menu.ProjectGroupsList;
using SupportTools.Menu.ProjectGroupsList.CheckGroupProjectsBuild;
using SupportTools.Menu.ProjectGroupsList.CheckGroupProjectsSolutions;
using SupportTools.Menu.ProjectGroupsList.DistributeAllPackagesInGroup;
using SupportTools.Menu.ProjectGroupsList.OpenAllProjectsByVisualStudio;
using SupportTools.Menu.ProjectGroupsList.ProjectsList;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.BuildPackage;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.CheckOneProjectBuild;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.CheckOneProjectSolution;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.CheckPackageSolution;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.CloneProjectToThisComputer;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.CreateNewServerInfo;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.DeleteProject;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.DistributeAllPackagesInProject;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.EditItemAllFieldsInSequence;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.ExportProject;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.GitSubMenu;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.OpenByVisualStudio;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.PackageDistribution;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.PairedDbObjectsList;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.ProjectParametersList;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.ProjectToolsList;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.ReversePackageDistributionInProject;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.SaveAsTemplate;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.SaveEditorConfigAsNewTemplate;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.SelectProjectAllowTools;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.ServerInfosList;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.SyncOneProjectAllGits;
using SupportTools.Menu.ProjectGroupsList.ProjectsList.UpdateFrontNpmPackages;
using SupportTools.Menu.ProjectGroupsList.ReversePackageDistributionInGroup;
using SupportTools.Menu.ProjectGroupsList.SyncOneGroupAllProjectsGits;
using SupportTools.Menu.ProjectTemplates;
using SupportTools.Menu.RemoveUnusedPackageVersions;
using SupportTools.Menu.ReversePackageDistribution;
using SupportTools.Menu.ServerInstallations;
using SupportTools.Menu.SupportToolsParametersEdit;
using SupportTools.Menu.SupportToolsServerEdit;
using SupportTools.Menu.SyncAllProjectsAllGits;
using SupportTools.Menu.SyncRegistry;
using SupportTools.Menu.UpdateOutdatedPackages;

namespace SupportTools.Menu;

public static class MenuData
{
    public static List<string> MainMenuCommandFactoryStrategyNames { get; } =
    [
        //ძირითადი პარამეტრების რედაქტირება
        nameof(SupportToolsParametersEditorListCliMenuCommandFactoryStrategy),
        //სერვერის პარამეტრების რედაქტირება
        nameof(SupportToolsServerEditorListCliMenuCommandFactoryStrategy),
        //რეესტრის სინქრონიზაცია SupportToolsServer-თან
        nameof(SyncRegistryCliMenuCommandFactoryStrategy),
        //ახალი პროექტების შემქმნელი სუბმენიუ
        nameof(ProjectCreatorSubMenuCliMenuCommandFactoryStrategy),
        //ახალი პროექტის შექმნა
        nameof(CreateNewProjectFactoryStrategy),
        //პროექტის დაიმპორტება
        nameof(ImportProjectCliMenuCommandFactoryStrategy),
        //პროექტების შაბლონები: რედაქტირება, დამატება, წაშლა და შაბლონიდან ახალი პროექტის შექმნა
        nameof(ProjectTemplatesCliMenuCommandFactoryStrategy),
        //ყველა პროექტის git-ის სინქრონიზაცია V2
        nameof(SyncAllProjectsAllGitsCliMenuCommandV2FactoryStrategy),
        //ყველა პროექტის git-ის სინქრონიზაცია V3 (SupportToolsServer-ის ვერსიებით, პარალელურად)
        nameof(SyncAllProjectsAllGitsCliMenuCommandV3FactoryStrategy),
        //ყველა პროექტის პაკეტების განახლება
        nameof(UpdateOutdatedPackagesCliMenuCommandFactoryStrategy),
        //ყველა პაკეტის პროექტის სინქრონიზაცია, დაბილდვა, ატვირთვა და გავრცელება დამოკიდებულებების მიხედვით დალაგებული თანმიმდევრობით
        nameof(DistributeAllPackagesCliMenuCommandFactoryStrategy),
        //ყველა პროექტის მთავარ რეპოზიტორიაში საკუთარი პაკეტების ჩანაცვლება პროექტის რეფერენსებით
        nameof(ReversePackageDistributionCliMenuCommandFactoryStrategy),
        //ყველა პროექტის Directory.Packages.props ფაილებიდან გამოუყენებელი PackageVersion ჩანაწერების წაშლა
        nameof(RemoveUnusedPackageVersionsCliMenuCommandFactoryStrategy),
        //ყველა ჯგუფების, ყველა სოლუშენის, ყველა პროექტის გასუფთავება
        nameof(ClearAllGroupsAllSolutionsAllProjectsCliMenuCommandFactoryStrategy),
        //ყველა პროექტის build-ის შემოწმება
        nameof(CheckAllProjectsBuildCliMenuCommandFactoryStrategy),
        //ყველა პროექტის სოლუშენის შემოწმება: რეფერენსები სოლუშენის ფოლდერის შიგნითაა, პაკეტებზე დასაბრუნებელია თუ შორია
        nameof(CheckAllProjectsSolutionsCliMenuCommandFactoryStrategy),
        //BaGetter პაკეტების სერვერზე პაკეტების ჩამონათვალი და მართვა
        nameof(BaGetterSubMenuCliMenuCommandFactoryStrategy),
        //Ubuntu Server-ის ავტომატური ინსტალაციები: grub.cfg და autoinstall.yaml საინსტალაციო ფლეშკისთვის
        nameof(ServerInstallationsCliMenuCommandFactoryStrategy),
        //პროექტების ჯგუფების ჩამონათვალი
        nameof(ProjectGroupsListFactoryStrategy),
        //ბოლოს გამოყენებული ბრძანებების ჩამონათვალი
        nameof(RecentCommandsListFactoryStrategy)
    ];

    public static List<string> ProjectGroupSubMenuCommandFactoryStrategyNames { get; } =
    [
        //ჯგუფში შემავალი ყველა პროჯეცტის გიტების სინქრონიზაცია
        nameof(SyncOneGroupAllProjectsGitsCliMenuCommandV2FactoryStrategy),
        //ჯგუფში შემავალი ყველა პროექტის გიტების სინქრონიზაცია V3
        nameof(SyncOneGroupAllProjectsGitsCliMenuCommandV3FactoryStrategy),
        //ჯგუფში შემავალი პროექტების გიტების სიებში დასახელებული პაკეტის პროექტების სინქრონიზაცია, დაბილდვა, ატვირთვა და
        //გავრცელება ჯგუფის პროექტებში, დამოკიდებულებების მიხედვით დალაგებული თანმიმდევრობით
        nameof(DistributeAllPackagesInGroupCliMenuCommandFactoryStrategy),
        //ჯგუფში შემავალი ყველა პროექტის მთავარ რეპოზიტორიაში საკუთარი პაკეტების ჩანაცვლება პროექტის რეფერენსებით
        nameof(ReversePackageDistributionInGroupCliMenuCommandFactoryStrategy),
        //ჯგუფში შემავალი ყველა პროექტის build-ის შემოწმება
        nameof(CheckGroupProjectsBuildCliMenuCommandFactoryStrategy),
        //ჯგუფში შემავალი ყველა პროექტის სოლუშენის შემოწმება
        nameof(CheckGroupProjectsSolutionsCliMenuCommandFactoryStrategy),
        //ჯგუფში შემავალი ყველა პროექტის Visual Studio-ში გახსნა
        nameof(OpenAllProjectsByVisualStudioCliMenuCommandFactoryStrategy),
        //პროექტების ჩამონავთვალი
        nameof(ProjectsListFactoryStrategy)
    ];

    public static List<string> ProjectSubMenuCommandFactoryStrategyNames { get; } =
    [
        //პროექტის წაშლა
        nameof(DeleteProjectCliMenuCommandFactoryStrategy),
        //პროექტის ექსპორტი
        nameof(ExportProjectCliMenuCommandFactoryStrategy),
        //მიმდინარე პროექტიდან ახალი პროექტის შაბლონის შექმნა
        nameof(SaveAsTemplateCliMenuCommandFactoryStrategy),
        //პროექტის Visual Studio-ში გახსნა
        nameof(OpenByVisualStudioCliMenuCommandFactoryStrategy),
        //პროექტის build-ის შემოწმება
        nameof(CheckOneProjectBuildCliMenuCommandFactoryStrategy),
        //პროექტის სოლუშენის შემოწმება
        nameof(CheckOneProjectSolutionCliMenuCommandFactoryStrategy),
        //პაკეტის სოლუშენის შემოწმება (მხოლოდ პაკეტის ტიპის პროექტებისთვის)
        nameof(CheckPackageSolutionCliMenuCommandFactoryStrategy),
        //პაკეტის დაბილდვა და ატვირთვა package manager-ზე (მხოლოდ პაკეტის ტიპის პროექტებისთვის)
        nameof(BuildPackageCliMenuCommandFactoryStrategy),
        //პაკეტის გავრცელება მომხმარებელ პროექტებში (მხოლოდ პაკეტის ტიპის პროექტებისთვის)
        nameof(PackageDistributionCliMenuCommandFactoryStrategy),
        //პროექტის გიტების სიაში დასახელებული პაკეტის პროექტების სინქრონიზაცია, დაბილდვა, ატვირთვა და გავრცელება ამ
        //პროექტში, დამოკიდებულებების მიხედვით დალაგებული თანმიმდევრობით (მხოლოდ UseLocalPackages-ჩართული პროექტებისთვის)
        nameof(DistributeAllPackagesInProjectCliMenuCommandFactoryStrategy),
        //პროექტის მთავარ რეპოზიტორიაში საკუთარი პაკეტების ჩანაცვლება პროექტის რეფერენსებით (მხოლოდ UseLocalPackages-ჩართული პროექტებისთვის)
        nameof(ReversePackageDistributionInProjectCliMenuCommandFactoryStrategy),
        //React ფრონტის npm პაკეტების განახლება create-vite-ის ახალი შაბლონით (მხოლოდ Spa Project Name-იანი local პროექტებისთვის)
        nameof(UpdateFrontNpmPackagesCliMenuCommandFactoryStrategy),
        //პროექტის ამ კომპიუტერზე ჩამოტანა (მხოლოდ remote პროექტებისთვის)
        nameof(CloneProjectToThisComputerCliMenuCommandFactoryStrategy),
        //პროექტის გიტების სინქრონიზაცია
        nameof(SyncOneProjectAllGitsCliMenuCommandV2FactoryStrategy),
        //პროექტის გიტების სინქრონიზაცია V3
        nameof(SyncOneProjectAllGitsCliMenuCommandV3FactoryStrategy),
        //პროექტის გიტების ჩამონათვალი და მართვა
        nameof(GitSubMenuCliMenuCommandFactoryStrategy),
        //პროექტის .editorconfig ფაილის ახალ შაბლონად შენახვა
        nameof(SaveEditorConfigAsNewTemplateCliMenuCommandFactoryStrategy),
        //დასაშვები ინსტრუმენტების არჩევის საშუალება
        nameof(SelectProjectAllowToolsFactoryStrategy),
        //დასაშვები ინსტრუმენტები
        nameof(ProjectToolsListFactoryStrategy),
        //ცხრილების და ველების წყვილების ფაილის რედაქტირება
        nameof(PairedDbObjectsSubMenuCliMenuCommandFactoryStrategy),
        //ახალი სერვერის ინფორმაციის შექმნა
        nameof(CreateNewServerInfoFactoryStrategy),
        //სერვერების ინფორმაციის ჩამონათვალი და მართვა
        nameof(ServerInfosListFactoryStrategy),
        //პროექტის პარამეტრების რედაქტირება თანმიმდევრობით
        nameof(EditItemAllFieldsInSequenceCliMenuCommandFactoryStrategy),
        //პროექტის პარამეტრების სია თავისი რედაქტორებით
        nameof(ProjectParametersListFactoryStrategy)
    ];
}
