using System.Net.Http;
using AppCliTools.CliParameters;
using AppCliTools.CliParameters.FieldEditors;
using AppCliTools.CliParametersApiClientsEdit;
using AppCliTools.CliParametersApiClientsEdit.FieldEditors;
using AppCliTools.CliParametersDataEdit.Cruders;
using AppCliTools.CliParametersEdit.Cruders;
using AppCliTools.CliParametersEdit.FieldEditors;
using LibGitData.Models;
using Microsoft.Extensions.Logging;
using ParametersManagement.LibApiClientParameters;
using ParametersManagement.LibDatabaseParameters;
using ParametersManagement.LibFileParameters.Models;
using ParametersManagement.LibParameters;
using SupportTools.Cruders;
using SupportTools.FieldEditors;
using SupportToolsData.Models;
using SystemTools.SystemToolsShared;

namespace SupportTools.Menu.SupportToolsParametersEdit;

public sealed class SupportToolsParametersEditor : ParametersEditor
{
    //რედაქტორის სახელი მთავარი მენიუს ჩანაწერის სახელიცაა. მას მენიუს ბმულებიც იყენებს (DatabaseServerConnectionUsages,
    //ServerUsages, ApiClientUsages, EnvironmentUsages, FileStorageUsages და სხვ.)
    public const string MenuName = "Support Tools Parameters Editor";

    public SupportToolsParametersEditor(IApplication application, ILogger logger, IHttpClientFactory httpClientFactory,
        IParameters parameters, IParametersManager parametersManager) : base(MenuName, parameters, parametersManager)
    {
        //კომპიუტერის პროფილი: ეს ველები ამ კომპიუტერისაა და სინქრონიზაციით არ გადადის
        FieldEditors.Add(new MachineNameFieldEditor(nameof(SupportToolsParameters.MachineName)));
        FieldEditors.Add(
            new CurrentMachineServerNameFieldEditor(nameof(SupportToolsParameters.CurrentMachineServerName)));
        FieldEditors.Add(new PathMappingsFieldEditor(nameof(SupportToolsParameters.PathMappings), parametersManager));
        FieldEditors.Add(new BoolFieldEditor(nameof(SupportToolsParameters.HideRemoteOnlyProjects)));

        FieldEditors.Add(new DictionaryFieldEditor<DotnetToolCruder, DotnetToolData>(
            nameof(SupportToolsParameters.DotnetTools), x => new DotnetToolCruder(parametersManager, x)));

        FieldEditors.Add(new ApiClientNameFieldEditor(nameof(SupportToolsParameters.SupportToolsServerWebApiClientName),
            logger, httpClientFactory, parametersManager));

        //რეესტრის ავტომატური სინქრონიზაცია ამ კომპიუტერზე (D2)
        FieldEditors.Add(new BoolFieldEditor(nameof(SupportToolsParameters.AutoSyncWithSupportToolsServer)));
        FieldEditors.Add(new IntFieldEditor(nameof(SupportToolsParameters.SupportToolsServerSyncTimeoutSeconds),
            SupportToolsParameters.DefaultSupportToolsServerSyncTimeoutSeconds));

        FieldEditors.Add(new ApiClientNameFieldEditor(
            nameof(SupportToolsParameters.LocalPackageManagerWebApiClientName), logger, httpClientFactory,
            parametersManager));

        FieldEditors.Add(new FolderPathFieldEditor(nameof(SupportToolsParameters.LogFolder)));
        FieldEditors.Add(new BoolFieldEditor(nameof(SupportToolsParameters.LogGitWork)));
        FieldEditors.Add(new GitExecutablePathFieldEditor(nameof(SupportToolsParameters.GitExecutablePath)));
        FieldEditors.Add(new FolderPathFieldEditor(nameof(SupportToolsParameters.WorkFolder)));
        FieldEditors.Add(new FolderPathFieldEditor(nameof(SupportToolsParameters.FolderForGitignoreFiles)));
        FieldEditors.Add(new FolderPathFieldEditor(nameof(SupportToolsParameters.FolderForEditorConfigFiles)));
        FieldEditors.Add(new FilePathFieldEditor(nameof(SupportToolsParameters.RecentCommandsFileName)));
        FieldEditors.Add(new IntFieldEditor(nameof(SupportToolsParameters.RecentCommandsCount)));
        FieldEditors.Add(new FolderPathFieldEditor(nameof(SupportToolsParameters.TempFolder)));
        FieldEditors.Add(new FolderPathFieldEditor(nameof(SupportToolsParameters.CodeGenerateTestFolder)));
        FieldEditors.Add(new FolderPathFieldEditor(nameof(SupportToolsParameters.SecurityFolder)));
        FieldEditors.Add(new FolderPathFieldEditor(nameof(SupportToolsParameters.PublisherWorkFolder)));
        FieldEditors.Add(new TextFieldEditor(nameof(SupportToolsParameters.ServiceDescriptionSignature)));

        FieldEditors.Add(new TextFieldEditor(nameof(SupportToolsParameters.UploadTempExtension),
            SupportToolsParameters.DefaultUploadFileTempExtension));

        FieldEditors.Add(new TextFieldEditor(nameof(SupportToolsParameters.ProgramArchiveDateMask)));
        FieldEditors.Add(new TextFieldEditor(nameof(SupportToolsParameters.ProgramArchiveExtension)));
        FieldEditors.Add(new TextFieldEditor(nameof(SupportToolsParameters.ParametersFileDateMask)));
        FieldEditors.Add(new TextFieldEditor(nameof(SupportToolsParameters.ParametersFileExtension)));
        FieldEditors.Add(new TextFieldEditor(nameof(SupportToolsParameters.MediatRLicenseKey)));

        FieldEditors.Add(new FileStorageNameFieldEditor(logger,
            nameof(SupportToolsParameters.FileStorageNameForExchange), parametersManager));

        FieldEditors.Add(new SmartSchemaNameFieldEditor(nameof(SupportToolsParameters.SmartSchemaNameForLocal),
            parametersManager));

        FieldEditors.Add(new SmartSchemaNameFieldEditor(nameof(SupportToolsParameters.SmartSchemaNameForExchange),
            parametersManager));

        FieldEditors.Add(new InstallerSettingsFieldEditor(nameof(SupportToolsParameters.LocalInstallerSettings), logger,
            parametersManager));

        FieldEditors.Add(new DatabasesBackupFilesExchangeParametersFieldEditor(
            nameof(SupportToolsParameters.DatabasesBackupFilesExchangeParameters), logger, parametersManager));

        //Api კლიენტების სიის სტატუსში გამოყენების რაოდენობაა, კლიენტის მენიუში კი გამოყენების ადგილები
        FieldEditors.Add(new DictionaryFieldEditor<ApiClientCruder, ApiClientSettings>(
            nameof(SupportToolsParameters.ApiClients),
            x => new ApiClientCruder(logger, httpClientFactory, parametersManager, x,
                apiClientName => ApiClientUsages.Find((SupportToolsParameters)parametersManager.Parameters,
                    apiClientName))));

        FieldEditors.Add(new DictionaryFieldEditor<GitCruder, GitDataModel>(nameof(SupportToolsParameters.Gits),
            x => new GitCruder(logger, httpClientFactory, parametersManager, x)));

        //შემდეგი სიების სტატუსშიც გამოყენების რაოდენობაა, ჩანაწერის მენიუში კი გამოყენების ადგილები
        FieldEditors.Add(new SimpleNamesWithDescriptionsFieldEditor<ReactAppTypeCruder>(
            nameof(SupportToolsParameters.ReactAppTemplates),
            x => new ReactAppTypeCruder(logger, parametersManager, x,
                name => ReactAppTemplateUsages.Find((SupportToolsParameters)parametersManager.Parameters, name))));

        FieldEditors.Add(new SimpleNamesWithDescriptionsFieldEditor<NpmPackagesCruder>(
            nameof(SupportToolsParameters.NpmPackages),
            x => new NpmPackagesCruder(parametersManager, x,
                name => NpmPackageUsages.Find((SupportToolsParameters)parametersManager.Parameters, name))));

        FieldEditors.Add(new DictionaryFieldEditor<FileStorageCruder, FileStorageData>(
            nameof(SupportToolsParameters.FileStorages),
            x => new FileStorageCruder(logger, parametersManager, x,
                name => FileStorageUsages.Find((SupportToolsParameters)parametersManager.Parameters, name))));

        //კავშირების სიის სტატუსში გამოყენების რაოდენობაა, კავშირის მენიუში კი გამოყენების ადგილები
        FieldEditors.Add(new DictionaryFieldEditor<DatabaseServerConnectionCruder, DatabaseServerConnectionData>(
            nameof(SupportToolsParameters.DatabaseServerConnections),
            x => new DatabaseServerConnectionCruder(application, logger, httpClientFactory, parametersManager, x,
                connectionName =>
                    DatabaseServerConnectionUsages.Find((SupportToolsParameters)parametersManager.Parameters,
                        connectionName))));

        FieldEditors.Add(new DictionaryFieldEditor<SmartSchemaCruder, SmartSchema>(
            nameof(SupportToolsParameters.SmartSchemas),
            x => new SmartSchemaCruder(parametersManager, x,
                name => SmartSchemaUsages.Find((SupportToolsParameters)parametersManager.Parameters, name))));

        FieldEditors.Add(new DictionaryFieldEditor<ArchiverCruder, ArchiverData>(
            nameof(SupportToolsParameters.Archivers), x => new ArchiverCruder(parametersManager, x)));

        FieldEditors.Add(new DictionaryFieldEditor<ProjectCruder, ProjectModel>(nameof(SupportToolsParameters.Projects),
            x => new ProjectCruder(application, logger, httpClientFactory, parametersManager, x)));

        //სერვერების სიის სტატუსში გამოყენების რაოდენობაა, სერვერის მენიუში კი გამოყენების ადგილები
        FieldEditors.Add(new DictionaryFieldEditor<ServerDataCruder, ServerDataModel>(
            nameof(SupportToolsParameters.Servers),
            x => new ServerDataCruder(logger, httpClientFactory, parametersManager, x,
                serverName => ServerUsages.Find((SupportToolsParameters)parametersManager.Parameters, serverName))));

        FieldEditors.Add(new SimpleNamesWithDescriptionsFieldEditor<RunTimeCruder>(
            nameof(SupportToolsParameters.RunTimes),
            x => new RunTimeCruder(parametersManager, x,
                name => RunTimeUsages.Find((SupportToolsParameters)parametersManager.Parameters, name))));

        FieldEditors.Add(new SimpleNamesListFieldEditor<GitIgnoreModelsCruder>(
            nameof(SupportToolsParameters.GitIgnorePatterns),
            x => new GitIgnoreModelsCruder(logger, httpClientFactory, parametersManager, x)));

        FieldEditors.Add(new SimpleNamesListFieldEditor<EditorConfigPatternsCruder>(
            nameof(SupportToolsParameters.EditorConfigPatterns),
            x => new EditorConfigPatternsCruder(logger, httpClientFactory, parametersManager, x)));

        //გარემოების სიის სტატუსში გამოყენების რაოდენობაა, გარემოს მენიუში კი გამოყენების ადგილები
        FieldEditors.Add(new SimpleNamesWithDescriptionsFieldEditor<EnvironmentCruder>(
            nameof(SupportToolsParameters.Environments),
            x => new EnvironmentCruder(parametersManager, x,
                environmentName => EnvironmentUsages.Find((SupportToolsParameters)parametersManager.Parameters,
                    environmentName))));
    }
}
