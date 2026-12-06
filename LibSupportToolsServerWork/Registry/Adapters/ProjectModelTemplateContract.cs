using SupportToolsServerApiContracts.Models;

namespace LibSupportToolsServerWork.Registry.Adapters;

//პროექტის შაბლონის კონტრაქტი სინქრონიზაციის ძრავისთვის: შაბლონის პროექტი იმავე StsProjectDataModel-ად, რომელსაც
//Projects იყენებს (კანონიკური გზებით, ProjectMapper-ის ნორმალიზაციით), რომ ჰეშმა და განსხვავებების ჩვენებამ
//(RegistryRecordDiff, KeyGuidPart-ის დამალვით) იმუშაოს. სერვერზე ის JSON ტექსტად მიდის (StsProjectModelTemplateDataModel
//.Content). Project.Name და Project.Version ნორმალიზაციისას იშლება: ჩანაწერის სახელი გასაღებია, ვერსია კი ზედა დონისაა
public sealed class ProjectModelTemplateContract
{
    public required StsProjectDataModel Project { get; init; }

    //სერვერის ჩანაწერის ვერსია; ლოკალური ჩანაწერისა 0-ია. ზედა დონის Version ჰეშში არ შედის (RegistryContractHasher)
    public int Version { get; init; }
}
