namespace LibGitWork.SyncV3;

//ერთი კლონის განახლების შედეგი; ErrorMessage მხოლოდ Failed-ს აქვს
public sealed record GitCopyUpdate(GitCopy Copy, EGitCopyUpdateKind Kind, string? ErrorMessage);
