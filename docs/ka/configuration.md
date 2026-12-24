# კონფიგურაცია

ყველა მუდმივი state ცხოვრობს ერთ JSON ფაილში, რომელსაც მართავს
`ParametersManager` (გარე `ParametersManagement` ბიბლიოთეკიდან). ეს
გვერდი აღწერს ფაილის სტრუქტურას, რომ მოძებნო ან დაარედაქტირო settings-ი.

## ფაილის მდებარეობა

პარამეტრების ფაილის ბილიკი მოწოდებულია `--use` არგუმენტით, ფაილს
ტვირთავს `ParametersService`. `--use`-ის გარეშე `SupportTools.json`
ორ ადგილას ეძებება, ამ თანმიმდევრობით:

* მიმდინარე დირექტორია
* გამშვები ფაილის ფოლდერი

ავტომატური ძებნა მხოლოდ უკვე არსებულ ფაილს იყენებს — შექმნას არ
სთავაზობს. `--use`-ით მითითებული არარსებული ან დაზიანებული ფაილის
შექმნა კი შემოთავაზდება. ფაილის სახელი იყენებს date mask-ს `SupportToolsParameters.ParametersFileDateMask`-დან
და გაფართოებას `ParametersFileExtension`-დან.

## შენახვა და backup-ები

მენიუში გაკეთებული ყოველი ცვლილება მაშინვე ინახება. `ParametersManager`
ახალ შიგთავსს ჯერ იმავე ფოლდერის დროებით ფაილში წერს და მერე მით
ანაცვლებს პარამეტრების ფაილს, ამიტომ შეწყვეტილი შენახვა ფაილს ვერ
დააზიანებს. თუ შიგთავსი არ შეცვლილა, ფაილი თავიდან არ იწერება.

ჩანაცვლებამდე ფაილის წინა ვერსია მის გვერდით კოპირდება
`<ფაილის სახელი>.yyyyMMdd-HHmmss-fff.bak` სახელით, მაგალითად
`SupportTools.json.20261001-213015-123.bak`. ინახება ბოლო 10 ასლი,
უფრო ძველები იშლება. იშლება მხოლოდ ზუსტად ასე დასახელებული ფაილები:
ხელით გაკეთებული, სხვა სახელის ასლები რჩება. ეს ეხება
`ParametersManager`-ით შენახულ ყველა ფაილს, მაგალითად ბოლო ბრძანებების
ფაილსაც.

\---

## ზედა დონე: `SupportToolsParameters`

განსაზღვრულია `SupportToolsData/Models/SupportToolsParameters.cs`-ში.
თვისებების ჯგუფები:

|ჯგუფი|თვისებები|გამოყენება|
|-|-|-|
|ბილიკები|`LogFolder`, `WorkFolder`, `TempFolder`, `SecurityFolder`, `PublisherWorkFolder`, `CodeGenerateTestFolder`, `FolderForGitignoreFiles`, `FolderForEditorConfigFiles`, `GitExecutablePath`|სად კითხულობს/წერს ხელსაწყო დისკზე; `FolderForGitignoreFiles` — `.gitignore` შაბლონების ფაილების ფოლდერი; `FolderForEditorConfigFiles` — `.editorconfig` შაბლონების ფაილების ფოლდერი; `GitExecutablePath` — git-ის გამშვები ფაილის სრული გზა (თუ ცარიელია, გამოიყენება უბრალოდ `git` `PATH`-იდან; რედაქტორი ავტომატურად ადგენს Windows-ზე `Get-Command git`-ით / Linux-ზე `which git`-ით)|
|კომპიუტერის პროფილი|`MachineName`, `CurrentMachineServerName`, `PathMappings`, `HideRemoteOnlyProjects`|ამ კომპიუტერის პარამეტრები, სხვა კომპიუტერებს არ ეზიარება (იხ. [კომპიუტერის პროფილი და გზების გარდაქმნა](#კომპიუტერის-პროფილი-და-გზების-გარდაქმნა))|
|რეესტრის სინქრონიზაცია|`SupportToolsServerWebApiClientName`, `AutoSyncWithSupportToolsServer`, `SupportToolsServerSyncTimeoutSeconds`, `RegistrySyncState`|SupportToolsServer-თან კავშირი და ამ კომპიუტერის სინქრონიზაციის მდგომარეობა, არ ეზიარება (იხ. [ცენტრალური რეესტრი](#ცენტრალური-რეესტრი-supporttoolsserver))|
|გაცვლა|`FileStorageNameForExchange`, `SmartSchemaNameForExchange`, `UploadTempExtension`|საჭიროა AppSettings encode/install-ისთვის (იხ. [განთავსება](use-cases/deployment.md))|
|ბრძანებების ისტორია|`RecentCommandsFileName`, `RecentCommandsCount`|მენიუს ისტორია|
|არქივები|`ProgramArchiveDateMask`, `ProgramArchiveExtension`, `ParametersFileDateMask`, `ParametersFileExtension`|პაკეტირების კონვენციები|
|კოლექციები|`Projects`, `Servers`, `Gits`, `GitProjects`|რეგისტრირებული პროექტები, server ჩანაწერები, git რეპოები, პერ-პროექტი git mapping-ები|
|შაბლონები|`Templates`, `ReactAppTemplates`, `NpmPackages`, `Environments`, `RunTimes`, `GitIgnorePatterns`, `EditorConfigPatterns`|პროექტის creator-ის შენატანი; `GitIgnorePatterns` / `EditorConfigPatterns` — ასევე შაბლონები, რომლების მიხედვით მოწმდება `.gitignore` / `.editorconfig` ფაილები (იხ. [შაბლონები](#gitignore-და-editorconfig-შაბლონები))|
|ინფრასტრუქტურა|`DotnetTools`, `ApiClients`, `Archivers`, `DatabaseServerConnections`, `FileStorages`, `SmartSchemas`|გადასაბუნებელი გაზიარებული რესურსები|

\---

## კომპიუტერის პროფილი და გზების გარდაქმნა

SupportTools რამდენიმე კომპიუტერზე მუშაობს. ეს ველები იმ კომპიუტერს
ეკუთვნის, რომელზეც პროგრამა ეშვება, და სხვა კომპიუტერებს არ ეზიარება.
ისინი `Support Tools Parameters Editor`-ის თავში რედაქტირდება:

* `MachineName` — ამ კომპიუტერის სახელი. თუ ცარიელია, გამოიყენება
`Environment.MachineName`-ის სახელი. შეთავაზებულ სახელზე დათანხმება ველს
ცარიელს ტოვებს, ამიტომ სხვა კომპიუტერზე გადატანილი ფაილი იქ სწორ სახელს
მისცემს. ფაილში მხოლოდ განსხვავებული სახელი ჩაიწერება.
* `CurrentMachineServerName` — `Servers`-ის ის ჩანაწერი, რომელიც ეს
კომპიუტერია. აირჩევა არსებული სერვერებიდან (`(None)`, თუ ასეთი ჩანაწერი
არ არის). თუ შევსებულია, `IsLocal` პროგრამის გაშვებისას გამოითვლება:
ლოკალურია მხოლოდ ეს სერვერი, `Servers`-ის რედაქტორი კი `IsLocal`-ს აღარ
აჩვენებს. თუ ცარიელია, `IsLocal`-ის შენახული მნიშვნელობები ძველებურად
გამოიყენება.
* `PathMappings` — წესები, რომლებიც კანონიკურ გზებს ამ კომპიუტერის
გზებად გარდაქმნის.
* `HideRemoteOnlyProjects` (ნაგულისხმევად `false`) — რეესტრის
სინქრონიზაციის შემდეგ ყველა კომპიუტერზე ყველა პროექტი ჩანს, მაგრამ
პროექტი ამ კომპიუტერზეა მხოლოდ მაშინ, როცა მისი `ProjectFolderName` აქ
არსებობს. პროექტების სიებში ყოველ პროექტს `local` ან `remote` უწერია,
ყოველ ჯგუფს კი `local: N, remote: N`. ამ პარამეტრის ჩართვისას სიებში
მხოლოდ ლოკალური პროექტები ჩანს (და მხოლოდ ის ჯგუფები, რომლებსაც ასეთი
პროექტი აქვს). იხ.
[Git ოპერაციები](use-cases/git-operations.md#თუ-პროექტი-ამ-კომპიუტერზე-ჯერ-არ-არის).

გზები კანონიკური ფორმით ინახება: ეს Windows-ის აბსოლუტური გზაა, როგორც
მთავარ კომპიუტერზე (PAZISI), მაგალითად
`D:\1WorkDotnet\AppGrammarGe\AppGrammarGe\AppGrammarGe.slnx`. წესი
კანონიკურ prefix-ს ლოკალურ prefix-ად ცვლის, მაგალითად `D:\1WorkDotnet` →
`/home/merab/1WorkDotnet`:

* რამდენიმე შესაფერისი წესიდან იმარჯვებს ის, რომლის prefix-იც ყველაზე
გრძელია;
* prefix-ი მხოლოდ ფოლდერის საზღვარზე ემთხვევა: `D:\1WorkDotnet` არ
ემთხვევა `D:\1WorkDotnetX`-ს;
* რეგისტრი და ბოლო გამყოფი არ ითვლება;
* Linux-ზე გზის დარჩენილ ნაწილში გამყოფებიც იცვლება (`\` ↔ `/`);
* შეფარდებით გზებში, მაგალითად `GitProjectFolderName`-ში, მხოლოდ
გამყოფები იცვლება;
* გზა, რომელსაც არცერთი წესი არ ემთხვევა, უცვლელი რჩება. Linux-ზე ის
გაფრთხილებადაც ჩაიწერება;
* Windows კომპიუტერს, რომელსაც ფოლდერების იგივე განლაგება აქვს, წესები არ
სჭირდება.

`Path Mappings` → `Suggest Path Mappings...` აგროვებს ფესვებს (დისკი და
პირველი ფოლდერი, მაგალითად `D:\1WorkDotnet`) პროექტების გზებიდან,
ServerInfo-ების appsettings გზებიდან, პროექტის შემქმნელის ფოლდერებიდან და
ფაილსაცავების ლოკალური გზებიდან, და თითო ფესვზე ლოკალურ prefix-ს
ეკითხება. Enter ახლანდელ მნიშვნელობას ტოვებს. თვითონ ფესვის ან ცარიელი
ტექსტის შეყვანა ნიშნავს, რომ ფესვს წესი არ სჭირდება.

ველები, რომლებიც კომპიუტერზე რჩება და არასოდეს სინქრონიზდება,
ჩამოთვლილია `LibSupportToolsServerWork/Registry/MachineLocalFields.cs`-ში.

\---

## ცენტრალური რეესტრი (SupportToolsServer)

პარამეტრების ფაილის საერთო კოლექციები SupportToolsServer-ზეც ინახება,
ამიტომ ყველა კომპიუტერი ერთსა და იმავე პროექტებს, სერვერებს, შაბლონებს
და საიდუმლო ფაილებს ხედავს. ლოკალური ფაილი სამუშაო ასლად რჩება და
სერვერის გარეშეც მუშაობს; საერთო მონაცემების ჭეშმარიტების წყარო სერვერია.

**რა ეზიარება და რა რჩება აქ.** ყველა კოლექცია ეზიარება, კომპიუტერის
ველების გარდა:

* ამ კომპიუტერის ფოლდერები და ხელსაწყოები (`LogFolder`, `WorkFolder`,
`TempFolder`, `SecurityFolder`, `FolderForGitignoreFiles`,
`FolderForEditorConfigFiles`, `GitExecutablePath`, …) და ბოლო ბრძანებები;
* ზემოთ აღწერილი კომპიუტერის პროფილი და ამ სექციის ველები;
* `GitProjects`, რომელსაც ყოველი კომპიუტერი თვითონ ითვლის (იხ.
[Git ოპერაციები](use-cases/git-operations.md#თუ-git-პროექტები-კლონირების-გარეშე-გჭირდება)),
და `Archivers`;
* საერთო ჩანაწერების შიგნით: `ServerDataModel.IsLocal`, dotnet
ხელსაწყოს დაყენებული და ბოლო ვერსია და ბრძანების სახელი, ბაზების
backup-ების გაცვლის ლოკალური ფოლდერი.

სრული სია `LibSupportToolsServerWork/Registry/MachineLocalFields.cs`-შია.
გზები კანონიკური ფორმით მოგზაურობს და `PathMappings`-ით გარდაიქმნება.

**ველები:**

* `SupportToolsServerWebApiClientName` — `ApiClients`-ის ჩანაწერი,
რომელიც SupportToolsServer-ზე მიუთითებს (მისამართი და API key). ეს
bootstrap API client-ი არასოდეს სინქრონიზდება: ყოველ კომპიუტერს თავისი
აქვს.
* `AutoSyncWithSupportToolsServer` (ნაგულისხმევად `false`) — ამ
კომპიუტერზე ავტომატურ სინქრონიზაციას რთავს (იხ. ქვემოთ).
* `SupportToolsServerSyncTimeoutSeconds` (ნაგულისხმევად `10`) —
ავტომატური სინქრონიზაციის ერთი მოთხოვნის დროის ლიმიტი.
* `RegistrySyncState` — მას სინქრონიზაცია წერს, ხელით არ რედაქტირდება.
თითო კოლექციაზე ინახავს ყოველი ჩანაწერის სერვერის `Version`-ს და ჰეშს
ბოლო წარმატებული სინქრონიზაციისას და ამ კომპიუტერზე სინქრონიზაციიდან
გამორიცხულ გასაღებებს (`ExcludedKeys`); ასევე ბოლო სინქრონიზაციის დროს
(`LastSyncUtc`) და იმ სერვერის მისამართს, რომელსაც მდგომარეობა ეკუთვნის
(`ServerAddress`).

**ხელით სინქრონიზაცია.** `Main Menu` →
`Sync Registry With SupportToolsServer...` ყოველ ჩანაწერს სამ მხარეს
ადარებს: აქ, სერვერზე და ბოლო სინქრონიზაციისას. მხოლოდ ერთ მხარეს
შეცვლილი ჩანაწერი ჩამოდის (pull) ან იგზავნება (push); ორივე მხარეს
შეცვლილი კონფლიქტია, რომელსაც შენ წყვეტ. ბრძანება ჯერ გაფრთხილებებს
აჩვენებს (მაგალითად გზას, რომელსაც `PathMappings`-ის არცერთი წესი არ
გარდაქმნის) და შეჯამებას კოლექციების მიხედვით, შემდეგ კი სთავაზობს:

* `Apply`, `Pull only`, `Push only` — თითოეულს იმის რაოდენობით, რამდენ
ჩანაწერს გააგზავნის და აქ შეცვლის;
* `Resolve conflicts` — თითო კონფლიქტზე `Local`, `Server` ან `Skip`,
`Show differences`-ით ველების მიხედვით (საიდუმლოებები `***`-ით ჩანს);
* `Local wins for first sync conflicts` — მთავარი კომპიუტერის პირველი
სინქრონიზაციისთვის, რომელიც ყველაფერს ტვირთავს (seed);
* `Show details`, `Dry run` (რას გააგზავნიდა `Apply`; არაფერი იგზავნება);
* `Exclude record from sync` — ჩანაწერს მხოლოდ ამ კომპიუტერზე
გამორიცხავს სინქრონიზაციიდან, მაგალითად ბაზის კავშირს, რომელიც Linux-ზე
განსხვავდება: ის აღარც იგზავნება და აღარც ჩამოდის;
* `Include excluded record again` — გამორიცხულ ჩანაწერებს აჩვენებს და
არჩეულს სინქრონიზაციაში აბრუნებს. ჩნდება მაშინ, როცა სინქრონიზაციის
რომელიმე კოლექციას გამორიცხული ჩანაწერი აქვს, მაშინაც, როცა სხვა
გადასატანი არაფერია (ამ დროს `Finish`-ის გვერდით);
* `Cancel`.

სინქრონიზაცია პირველივე ჩანაწერზე ჩერდება, რომელსაც სერვერი არ იღებს,
და მას ასახელებს. ჩამოტანის შემდეგ პარამეტრების წინა ფაილი `.bak` ასლად
რჩება (იხ. [შენახვა და backup-ები](#შენახვა-და-backup-ები)). საიდუმლო
ფაილის წაშლა, ორივე მიმართულებით, ყოველთვის კონფლიქტად იკითხება.

`Gits`-ის, `Git Ignore Patterns`-ისა და `Editor Config Patterns`-ის
სიების მენიუებში იგივე ბრძანებაა მხოლოდ თავიანთ კოლექციაზე:
`Sync Gits With SupportToolsServer...`,
`Sync GitIgnorePatterns With SupportToolsServer...` და
`Sync EditorConfigPatterns With SupportToolsServer...`.

**ავტომატური სინქრონიზაცია.** როცა `AutoSyncWithSupportToolsServer`
ჩართულია, SupportTools გაშვებისას არაკონფლიქტურ ცვლილებებს ჩამოიტანს
(ერთი შემაჯამებელი სტრიქონი მთავარი მენიუს თავზე; სერვერზე წაშლილი
ჩანაწერი ამ დროს აქ არ იშლება) და ყოველი შენახვის შემდეგ, რომელმაც
საერთო მონაცემი შეცვალა, ცვლილებას აგზავნის. კონფლიქტები და ჩანაწერები,
რომლებსაც სერვერი არ იღებს, ხელით სინქრონიზაციას ელოდება, რასაც
გაფრთხილება ამბობს. ავტომატური სინქრონიზაცია მხოლოდ იმ სერვერთან
მუშაობს, რომლის მისამართიც `RegistrySyncState.ServerAddress`-შია; მას
ხელით სინქრონიზაციის ყოველი შესრულება წერს: API client-ის სხვა სერვერზე
გადართვის შემდეგ ერთი ხელით სინქრონიზაცია გაუშვი. თუ სერვერი დროის
ლიმიტში არ პასუხობს, ავტომატური სინქრონიზაცია SupportTools-ის თავიდან
გაშვებამდე ჩერდება და ლოკალური ასლი გამოიყენება.

**რას ინახავს სერვერი ღიად.** სერვერი საერთო ჩანაწერებს ისე ინახავს,
როგორც არის, საიდუმლოებების ჩათვლით: API key-ები, ბაზებისა და
ფაილსაცავების მომხმარებლები და პაროლები, `KeyGuidPart`,
`MediatRLicenseKey` და საიდუმლო ფაილები, რომლებზეც რეესტრი მიუთითებს
(server info-ების `AppSettingsJsonSourceFileName`,
`PairedDbObjectsResultFileName`; git-ის სამუშაო ხეში მყოფი ფაილი არ
ითვლება, მას git ატარებს). სერვერი, მისი ბაზა და მისი backup-ები ისევე
დაიცავი, როგორც პარამეტრების ფაილი. SupportTools ამ მნიშვნელობებს
არასოდეს ბეჭდავს: დიფში `***` ჩანს, საიდუმლო ფაილისა კი მხოლოდ სიგრძე და
ჰეშის დასაწყისი.

\---

## `ProjectModel`

თითოეული რეგისტრირებული პროექტის ბირთვი. მდებარეობს
`SupportToolsData/Models/ProjectModel.cs`-ში. ველების ჯგუფები:

|ჯგუფი|ველები|
|-|-|
|იდენტობა|`ProjectGroupName`, `ProjectName`, `ProjectDescription`, `ProjectFolderName`, `SolutionFileName`, `EditorConfigPatternName` (იხ. [შაბლონები](#gitignore-და-editorconfig-შაბლონები))|
|პროექტის ტიპი|`ProjectType` (Standard/IsService/IsPackage), `UseAlternativeWebAgent`, `UseLocalPackages` (გამორთულ პროექტში გარე პროექტები გარე პროექტებად რჩება და პაკეტებად არ გადაიქცევა: მას `Package distribution`, `Distribute all packages`, `Distribute all packages in group projects`, `Reverse Package Distribution` და `Reverse Package Distribution In Group Projects` გამოტოვებს (მისი გიტებიც პაკეტებს არ ირჩევს), მის მენიუში კი არც `Distribute all packages in project` ჩანს და არც `Reverse Package Distribution In Project`. გამორთულია BaGetter და SupportTools ჯგუფების პროექტებში, ჩართულია დანარჩენებში. ახალ პროექტს ავტომატურად ერთვება, შეკითხვის გარეშე)|
|ქვე-პროექტების სახელები|`MainProjectName`, `ApiContractsProjectName`, `SpaProjectName`, `DbContextName`|
|დროებითი გვერდი|`MaintenanceGitName` (`IsService` და `IsHtml` პროექტები: პროექტის ის გიტი, რომლის `public_html/index.html` დროებითი გვერდია)|
|მიგრაცია|`MigrationStartupProjectFilePath`, `MigrationProjectFilePath`|
|შიფვრა|`AppSetEnKeysJsonFileName`, `KeyGuidPart`|
|ბაზა|`DevDatabaseParameters`, `DevDatabaseDirectConnectionName` (არასავალდებულო: Dev ბაზასთან პირდაპირი, WebAgent-ის გარეშე, კავშირის სახელი იმ ინსტრუმენტებისთვის, რომლებიც ბაზას თვითონ უკავშირდებიან: Drop Dev Database, Create Dev Database By Migration (მას `dotnet ef`-იც იღებს), Correct New Database, Recreate Dev Database, Pair ProdCopy and Dev Db Objects, Transfer ProdCopy To Dev By Pairs; ცარიელი = `DevDatabaseParameters`-ის კავშირი), `ProdCopyDatabaseParameters`, `ProdCopyDatabaseDirectConnectionName` (იგივე ProdCopy ბაზისთვის Pair და Transfer ინსტრუმენტებში)|
|კოლექციები|`Endpoints`, `RouteClasses`, `ServerInfos`, `GitProjectNames`, `FrontNpmPackageNames`, `RedundantFileNames`|

\---

## `ServerInfoModel` და `ServerDataModel`

პროექტის `ServerInfos` სია არის environment-ის მიხედვით. თითოეული
ჩანაწერი ფლობს deployment routing-ს კონკრეტული environment-name +
server-name კომბინაციისთვის.

**`ServerInfoModel`** — პერ-პროექტი, პერ-environment:

* `EnvironmentName`, `ServerName` (composite key)
* `ServerSidePort`, `ApiVersionId` — საჭიროა ერთად health check-ისთვის
* `WebAgentNameForCheck` — რომელი API client გამოვიყენო ვერსიის
შესამოწმებლად; არჩევანის სიაში `(None)` მას ასუფთავებს, ამის შემდეგ კი
სერვერის ინსტალაციის, განახლების, გაშვება-გაჩერების, წაშლისა და ვერსიის
შემოწმების ინსტრუმენტები წერენ, რომ ის მითითებული არ არის
* `AppSettingsJsonSourceFileName`, `AppSettingsEncodedJsonFileName` —
appSettings input და output ბილიკები
* `ServiceUserName` — სამიზნე სერვერის სერვისის ანგარიში
* `SpaEnvMode` — Vite-ის mode, რომლითაც React-ის ფრონტი იბილდება ამ
სერვერისთვის პუბლიკაციისას (`dotnet publish /p:SpaMode=<mode>`, ანუ
ფრონტი `.env.<mode>` ფაილს კითხულობს); ცარიელი — csproj-ის ნაგულისხმევი,
`production`
* `HtmlDeployFolder` — მხოლოდ `IsHtml` პროექტებისთვის: სამიზნე სერვერის
ფოლდერი (მაგ. `/home/corpora/public_html`), რომელშიც `Update Html`
პროექტის `public_html`-ს სრული სარკით გადაიტანს; ახალ ფაილებს ამ
ფოლდერის მფლობელი ენიჭებათ. მის `stats` და `awstats` ფოლდერებს
(Virtualmin-ის ვიზიტორების სტატისტიკა) არაფერი შლის, არ გადაწერს, არ
ტვირთავს და არ ჩამოტვირთავს
* `SiteDomain` — `IsService` და `IsHtml` პროექტებისთვის: საიტის დომენი
(მაგ. `app.grammar.ge`), რომელსაც `Turn On Maintenance Page` და `Turn Off
Maintenance Page` გადართავს; იმავე სერვერის nginx-ს უნდა ჰქონდეს
`/etc/nginx/sites-available/<SiteDomain>.conf`
* `AllowToolsList` — რომელი `EProjectServerTools` ქმედებებია ჩართული
* `CurrentDatabaseParameters`, `NewDatabaseParameters` — ბაზის
swap-ის თვალყურის დევნება მიგრაციების დროს

**`ServerDataModel`** — გლობალური, გადასაბუნებელი პროექტებში:

* `IsLocal` — მართავს ტრანსპორტს (`true` = ლოკალური install folder,
`false` = WebAgent HTTP-ით). თუ `CurrentMachineServerName` შევსებულია, ის
გამოითვლება (იხ. [კომპიუტერის პროფილი და გზების გარდაქმნა](#კომპიუტერის-პროფილი-და-გზების-გარდაქმნა))
* `WebAgentName`, `WebAgentInstallerName` — API client იდენტიფიკატორები
`ApiClients` ლექსიკონში
* `FilesUserName`, `FilesUsersGroupName` — OS-დონის ანგარიში
* `Runtime` — სამიზნე .NET runtime
* `ServerSideDownloadFolder`, `ServerSideDeployFolder` — მოშორებული
ბილიკები
* `IsDecommissioned` — სერვერი გაუქმებულია (გადაინსტალირდა ან სახელი
შეეცვალა); მისი ჩანაწერი ძველი კონფიგურაციის ნიმუშად რჩება. `Servers`-ის
სიაში და სერვერის არჩევისას მის გვერდით `Decommissioned` ჩანს; სხვა
არაფერი იცვლება

Support Tools Parameters Editor-ის `Servers`-ის სიაში ისიც ჩანს, რამდენ
ადგილას გამოიყენება თითოეული სერვერი (`PAZISI (Usage count: 17)`,
`dl360 (Decommissioned, Usage count: 6)`), სერვერის მენიუში კი ველების
შემდეგ ეს ადგილებია ჩამოთვლილი: `Current Machine Server Name` (Support
Tools Parameters Editor), Project Creator-ის `Production Server Name` და
პროექტების სერვერები (`{group}/{project}/{ServerName}|{EnvironmentName}`).
ადგილის არჩევისას პროგრამა მის მენიუში გადადის. `HideRemoteOnlyProjects`-ით
დამალული remote პროექტის ადგილს `(Hide Remote Only Projects is on)` აწერია,
მისი არჩევისას კი პროგრამა Support Tools Parameters Editor-ში გადადის.

Support Tools Parameters Editor-ის `Environments`-ის სიაში აღწერის შემდეგ
ისიც ჩანს, რამდენ ადგილას გამოიყენება თითოეული გარემო
(`Prod (Production, Usage count: 36)`), გარემოს მენიუში კი აღწერის შემდეგ
ეს ადგილებია ჩამოთვლილი: Project Creator-ის `Production Environment Name`
და პროექტების სერვერები (`{group}/{project}/{ServerName}|{EnvironmentName}`).
ადგილის არჩევისას პროგრამა მის მენიუში გადადის; დამალული remote პროექტის
ადგილი ისევეა მონიშნული, როგორც სერვერებისას.

ასევეა დანარჩენ სიებში, რომელთა ჩანაწერებსაც რომელიმე ველი ასახელებს:
`File Storages`, `Smart Schemas`, `React App Templates`, `Npm Packages`,
`Run Times`, `Git Ignore Patterns` და `Editor Config Patterns` სტატუსის
ბოლოს `Usage count: N`-ს აჩვენებს, ჩანაწერის მენიუში კი ჩამოთვლილია
ადგილები, სადაც ის გამოიყენება (პარამეტრების რედაქტორის ველები, Project
Creator და მისი შაბლონები, პროექტებისა და მათი სერვერების ბაზის
პარამეტრები, სერვერები, git-ები და პროექტები). ადგილის არჩევისას პროგრამა
მის მენიუში გადადის; დამალულ ადგილს დამმალავი პარამეტრი აწერია. `Gits`-ის
სია პროექტებს უკვე აჩვენებდა; `Dotnet Tools`-ს, `Archivers`-სა და
`Projects`-ს არცერთი ველი არ ასახელებს.

\---

## `GitDataModel` და `GitProjectDataModel`

**`GitDataModel`** — დასაკლონირებელი რეპოზიტორია:

* `GitProjectAddress` — clone URL (SSH ან HTTPS)
* `GitProjectFolderName` — ლოკალური ფოლდერის სახელი clone-ისთვის
* `GitIgnorePatternName` — მითითება კონფიგურირებულ `.gitignore` შაბლონზე
(ერთ-ერთი `GitIgnorePatterns` სიიდან; მისი ფაილია
`{FolderForGitignoreFiles}\{GitIgnorePatternName}.gitignore`)

**`GitProjectDataModel`** — git რეპოს და მასში არსებული `.csproj`
ფაილების mapping:

* `GitName` — უკავშირდება `GitDataModel`-ს
* `ProjectRelativePath`, `ProjectFileName` — `.csproj`-ის მდებარეობა
რეპოში
* `DependsOnProjectNames` — build დამოკიდებულების მინიშნებები
თანმიმდევრობისთვის

\---

## `.gitignore` და `.editorconfig` შაბლონები

შაბლონების ორივე სახეობა ჩვეულებრივი ფაილია შაბლონების ფოლდერში,
პარამეტრებში სახელების სიით. ორივე სია რედაქტირდება
`Support Tools Parameters Editor`-ში (`Git Ignore Patterns` /
`Editor Config Patterns`). თითოეული სიის მენიუში არის `Check ... Files`
(სტატუსში ნაჩვენებია, რამდენი ფაილი განსხვავდება თავისი შაბლონისგან ან
არ არსებობს), `Update ... Files` (ასეთ ფაილებს შაბლონის შიგთავსით
გადააწერს) და `Sync GitIgnorePatterns With SupportToolsServer...` /
`Sync EditorConfigPatterns With SupportToolsServer...`.

სინქრონიზაციის ბრძანება რეესტრის სინქრონიზაციაა (იხ.
[ცენტრალური რეესტრი](#ცენტრალური-რეესტრი-supporttoolsserver)) მხოლოდ ამ
სიაზე: ჩანაწერი შაბლონის სახელი და მისი ფაილის შიგთავსია, სერვერის
ჩანაწერს კი სახელით ემთხვევა, რეგისტრის გაუთვალისწინებლად. სერვერიდან
ჩამოტანილი შაბლონი შაბლონების ფოლდერში იწერება (თუ ფოლდერი არ არსებობს,
იქმნება), სახელი კი სიაში ემატება. სერვერზე წაშლილი შაბლონი აქ სიიდან
იშლება, მაგრამ მისი ფაილი რჩება. სიის სახელი, რომლის ფაილიც არ არსებობს,
ან მთელი სია, როცა შაბლონების ფოლდერი მითითებული არ არის, სინქრონიზაციიდან
გაფრთხილებით გამოირიცხება. სერვერი არ შლის შაბლონს, რომელსაც მისი
რომელიმე git რეპო (`.gitignore`) ან პროექტი (`.editorconfig`) იყენებს.

||`.gitignore`|`.editorconfig`|
|-|-|-|
|ველი|`GitDataModel.GitIgnorePatternName` — git რეპოს ველი (აუცილებელი)|`ProjectModel.EditorConfigPatternName` — პროექტის ველი (არააუცილებელი; თუ ცარიელია, პროექტი არ მოწმდება)|
|ფაილი|`.gitignore` რეპოს ფოლდერში, თითოეულ პროექტში, რომელშიც რეპო შედის|`.editorconfig` პროექტის `SolutionFileName` ფაილის ფოლდერში; solution ფაილის გარეშე პროექტი არ მოწმდება|
|შაბლონის ფაილი|`{FolderForGitignoreFiles}\{სახელი}.gitignore`|`{FolderForEditorConfigFiles}\{სახელი}.editorconfig`|
|ახალი შაბლონი|პროექტი → Git მენიუ → რეპო → `Save .gitignore as New Template`|პროექტი → `Save .editorconfig as New Template`|

ახალი შაბლონის შენახვისას ბრძანება ფაილს შაბლონების ფოლდერში აკოპირებს
(თუ ფოლდერი არ არსებობს, იქმნება) და სახელს სიაში ამატებს; თვითონ
რეპოს / პროექტის შაბლონის სახელი არ იცვლება.

\---

## შიფვრა და secrets

ორი პროექტის ველი მართავს AppSettings შიფვრას:

|ველი|როლი|
|-|-|
|`KeyGuidPart`|პერ-პროექტი GUID. სიმეტრიული გასაღების ერთი ნახევარი.|
|`AppSetEnKeysJsonFileName`|JSON ფაილი, რომელშიც ჩამოთვლილია `appsettings.json`-ის რომელი ბილიკები იშიფრება.|

ფაქტობრივი გასაღები არის `SHA256(KeyGuidPart + ServerName.Capitalize())`
— ორივე ნახევარი უნდა ემთხვეოდეს encoder-ის (დეველოპერის მანქანა) და
decoder-ის (სამიზნე სერვისი) მხარეებს შორის.

სხვა პოტენციურად სენსიტიური კოლექციები `SupportToolsParameters`-ში:

* `DatabaseServerConnections` — ბაზის connection string-ები
სერთიფიკატებით
* `ApiClients` — endpoint URL-ები და API key-ები (გამოყენებული
WebAgent-ისა და SupportToolsServer-ის მიერ)
* `FileStorages` — მოშორებული storage-ის სერთიფიკატები

ყველა ეს შენახულია ღია ტექსტად პარამეტრების JSON-ში. დაიცავი
პარამეტრების ფაილი file-system-ის უფლებებით. ცენტრალური რეესტრი მათ
SupportToolsServer-ზეც ღიად ინახავს (იხ.
[ცენტრალური რეესტრი](#ცენტრალური-რეესტრი-supporttoolsserver)).

\---

## რედაქტირება

ველების უმეტესობა რედაქტირებადია in-app მენიუს მეშვეობით:

* `Support Tools Parameters Editor` — ზედა დონის ველები, მათ შორის
`ApiClients`, `Servers` და `DatabaseServerConnections` კოლექციები
* `Support Tools Server Editor` — SupportToolsServer-ზე შენახული
ჩანაწერები: `GitIgnore File Types`, `EditorConfig File Types` და
`Gits from SupportToolsServer`
* პერ-პროექტი მენიუები — პროექტ-სპეციფიური ველები, server info-ები,
git სიები

Support Tools Parameters Editor-ის `Api Clients`-ის სიაში თითოეული API
კლიენტის სერვერის შემდეგ ისიც ჩანს, რამდენ ადგილას გამოიყენება ის
(`guria.WebAgent (https://…, Usage count: 16)`), კლიენტის მენიუში კი
ველების შემდეგ ეს ადგილებია ჩამოთვლილი. ადგილი მენიუს გზა და ველია:
`Support Tools Server Web Api Client Name` და
`Local Package Manager Web Api Client Name` (Support Tools Parameters
Editor), მონაცემთა ბაზასთან კავშირის `Db Web Agent Name`, სერვერის
`Web Agent Name` და `Web Agent Installer Name`, ასევე პროექტის სერვერის
`Web Agent Name For Check`
(`{group}/{project}/{ServerName}|{EnvironmentName}/Web Agent Name For Check`).
ადგილის არჩევისას პროგრამა იმ მენიუში გადადის, რომელშიც ეს ველია. თუ
მენიუ ველს არ აჩვენებს, ადგილს დამმალავი პარამეტრი აწერია, მისი არჩევისას
კი პროგრამა ამ პარამეტრის მენიუში გადადის:
`(Database Server Provider is SqlServer)` (ველი მხოლოდ `WebAgent`
პროვაიდერს აქვს), `(Project Type is IsDbTools)` (მხოლოდ სერვისს) ან
`(Hide Remote Only Projects is on)` (Support Tools Parameters Editor).

`Support Tools Server Editor` სერვერს პირდაპირ კითხულობს და წერს, სერვერის
ჩანაწერების დასათვალიერებლად ან ცალკეულის გასასწორებლად. ყოველ ჩაწერამდე
ის სერვერის სიას თავიდან კითხულობს: თუ სიის ჩატვირთვის შემდეგ ჩანაწერი
სერვერზე შეიცვალა (სხვა კომპიუტერმა ან რეესტრის სინქრონიზაციამ), ან ახალი
სახელი იქ უკვე არსებობს, ჩაწერა `ConcurrencyConflict`-ით უარიყოფა
(`RecordWithNameNotFound`-ით, თუ იქ წაიშალა) და სია თავიდან იტვირთება. აქ
გაკეთებული ცვლილება ლოკალურ პარამეტრებში რეესტრის მომდევნო
სინქრონიზაციით ჩამოდის.

`Gits from SupportToolsServer`-ში git-ის წაშლა ან გადარქმევა ლოკალურ
`Gits`-ის ჩანაწერსაც ცვლის, როცა სერვერი ცვლილებას მიიღებს. წაშლილი git
ლოკალურად რჩება, სანამ მას რომელიმე პროექტი იყენებს. გადარქმევისას ახალ
სახელზე გადადის პროექტების მიმართვებიც (`GitProjectNames`) და
`GitProjects`-ის ჩანაწერებიც, თუ ახალი სახელი ლოკალურად უკვე დაკავებული
არ არის.

JSON ფაილის პირდაპირი რედაქტირება მუშაობს ერთჯერადი fix-ებისთვის,
მაგრამ მენიუს editor-ები ვალიდირებენ, ფაილი კი არა.

\---

## დაკავშირებული

* [არქიტექტურა](architecture.md) — რომელი ბიბლიოთეკა ფლობს რომელ მოდელს
* [განთავსება](use-cases/deployment.md) — როგორ გამოიყენება შიფვრა
* [განვითარება](development.md) — ველის დამატება მოდელში

