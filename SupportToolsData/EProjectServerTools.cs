namespace SupportToolsData;

public enum EProjectServerTools
{
    ////-------------------------------------------------------------------------------
    ////პროექტზე დამოკიდებული ინსტრუმენტები. (გამოიყენება დეველოპმენტის დროს და არ არის დამოკიდებული სერვერზე
    //CorrectNewDatabase, //მიგრაციით ახლად შექმნილი მონაცემთა ბაზის კორექტირება, იმისათვის რომ ზოგიერთი არასასურველი კონსტრუქცია შეიცვალოს ისე, როგორც საჭიროა

    //CreateDevDatabaseByMigration, //მიგრაციის საშუალებით ცარელა დეველოპერ ბაზის შექმნა
    //RecreateDevDatabase, //აერთიანებს წინა სამ ოპერაციას, ანუ წაშლის დეველოპერ ბაზას, შექმნის ახალ ცარელა ბაზას მიგრაციის მიხედვით და დააკორექტირებს არასასურველ კონსტრუქციებს ბაზაში.

    //DropDevDatabase, //დეველოპერ ბაზის წაშლა
    //JetBrainsCleanupCode, //jb cleanupcode solutionFileName.sln -> JetBrain-ის უტილიტის გაშვება პროექტის სოლუშენის ფაილის მითითებით კოდის გასაწმენდად და მოსაწესრიგებლად

    //-------------------------------------------------------------------------------
    //ეს ინსტრუმენტები გამოიყენება თითოეული პროექტისათვისა და თითოეული სერვერისათვის
    AppSettingsEncoder, //  EncodeParameters, //პარამეტრების დაშიფვრა
    AppSettingsPreparer, //  PrepareParameters, //პარამეტრების მომზადება

    // EncodeParameters=>GenerateEncodedParametersFile=>UploadParametersToExchange
    AppSettingsInstaller, //  InstallParameters, //დაშიფრული პარამეტრების განახლება

    //(DownloadParameters=>StopProgramIfRunning=>UpdateParameters=>StartServiceIfRequired)
    AppSettingsUpdater, //  UpdateParameters, //პარამეტრების დაშიფვრა და დაინსტალირებული პროგრამისთვის ამ დაშიფრული პარამეტრების გადაგზავნა-განახლება
    DevBaseToServerCopier, //Dev ბაზის დაკოპირება სერვერზე.
    ServiceInstallScriptCreator, //მოშორებულ სერვერზე გასაშვები საინსტალაციო სკრიპტის შექმნა
    ServiceRemoveScriptCreator, //მოშორებულ სერვერზე გასაშვები საინსტალაციო სკრიპტის შექმნა
    ServerBaseToProdCopyCopier, //სერვერიდან ბაზის დაკოპირება ProdCopy ბაზაში.

    //EncodeParameters=>GenerateEncodedParametersFile=>UploadParametersToExchange=>
    //(RunAppSettingsInstaller)(DownloadParameters=>StopProgramIfRunning=>UpdateParameters=>StartServiceIfRequired)
    ProgPublisher, //  PublishProgram, //პროგრამის საინსტალაციო პაკეტის გამზადება

    //CreatePackage=>UploadPackage=>EncodeParameters=>UploadParameters
    ProgramInstaller, //  InstallProgram, //პროგრამის საინსტალაციო პაკეტის გამოყენებით პროგრამის დაინსტალირება-განახლება

    //DownloadPackage=>DownloadParameters=>StopProgramIfRunning=>UpdateProgram=>UpdateParameters=>StartServiceIfRequired
    ProgramUpdater, //  PublishAndInstallUpdate, //პროგრამის საინსტალაციო პაკეტის გამზადება და პროგრამის დაინსტალირება-განახლება

    //CreatePackage=>UploadPackage=>EncodeParameters=>UploadParameters=>
    //(RunProgramInstaller)(DownloadPackage=>DownloadParameters=>StopProgramIfRunning=>UpdateProgram=>UpdateParameters=>StartServiceIfRequired)
    ProgRemover, //  RemoveProgram, //პროგრამის წაშლა
    ServiceStarter, //უკვე დაინსტალირებული სერვისის გაშვება სერვერის მხარეს.
    ServiceStopper, //გაშვებული სერვისის გაჩერება სერვერის მხარეს.
    VersionChecker, //გაშვებული სერვისის ვერსიის დადგენა. (ეს იმუშავებს მხოლოდ იმ შემთხვევაში, თუ სერვისში გამოყენებული იქნება იქნება TestTools.Controllers.TestController
    ServerBaseToServerCopier, //ამ სერვერის მიმდინარე ბაზის დაკოპირება არჩეული სერვერის ახალ ბაზაში.
    RestoreDatabaseFromFileStorageToNewDatabase, //ფაილსაცავიდან არჩეული ბექაპის ფაილის სერვერზე გადაგზავნა და მისი ახალ ბაზად აღდგენა.

    //ZipPublicHtml=>UploadArchive=>(WebAgent)DownloadArchive=>MirrorToHtmlDeployFolder
    HtmlUpdater, //IsHtml პროექტის public_html ფოლდერის დაარქივება, ფაილსაცავში ატვირთვა და სერვერზე ფაილების განახლება

    //(WebAgent)ZipHtmlDeployFolder=>UploadArchive=>DownloadArchive=>BackupLocalPublicHtml=>MirrorToPublicHtml
    HtmlDownloader, //IsHtml პროექტის სერვერზე არსებული html ფაილების ჩამოტვირთვა ლოკალურ public_html ფოლდერში

    //ReadPageFromMaintenanceGit=>(WebAgent)PrepareNginxConfig=>WritePage=>CheckSite
    MaintenancePageTurnOn, //საიტის გადართვა დროებით გვერდზე („მიმდინარეობს სამუშაოები“)
    MaintenancePageTurnOff //დროებითი გვერდიდან საიტზე დაბრუნება
}
