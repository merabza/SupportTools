namespace LibNpmWork.FrontPackages;

//სამუშაო ასლის შემოწმების შედეგი: build და ტესტები სავალდებულოა, lint მხოლოდ ანგარიშში ჩანს
internal enum EFrontChecksResult
{
    Failed,
    Passed,
    PassedLintFailed
}
