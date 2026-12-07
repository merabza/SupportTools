namespace LibGitWork.SyncV3;

public enum EGitCopyUpdateKind
{
    //remote-ის ცნობილ ვერსიაზე დგას: git სერვერისთვის არ მიუმართავს
    AtRemoteHead,

    //fetch-ის შემდეგ ჩამოსაწევი არაფერი ჰქონდა (ის remote-ს უკვე ემთხვეოდა ან წინ იყო)
    Fetched,

    //fetch-ის შემდეგ merge --ff-only-ით remote-ს დაეწია
    Pulled,

    //ლოკალური ცვლილებები აქვს: ხელუხლებელი დარჩა
    HasChanges,

    Failed
}
