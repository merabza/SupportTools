namespace LibGitWork.SyncV3;

//სხვა პროექტის ფოლდერში მდებარე git-ის კლონი, რომელიც GitCopiesUpdater-მა remote-ის ვერსიამდე უნდა მიიყვანოს:
//რომელი git-ისაა (Gits-ის გასაღები, ის SupportToolsServer-ის სახელიცაა) და სად არის
public sealed record GitCopy(string GitName, string FolderPath);
