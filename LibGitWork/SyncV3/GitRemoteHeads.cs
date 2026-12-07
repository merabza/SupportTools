using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace LibGitWork.SyncV3;

//git-ების remote-ის ცნობილი ვერსიები ერთი გრძელი სამუშაოს განმავლობაში (Distribute all packages-ის ერთი გაშვება),
//რომელშიც V3 სინქრონიზაციები და კლონების განახლებები ერთმანეთს მისდევს. თითოეული აქ ტოვებს ვერსიას, რომლითაც
//დაასრულა (SupportToolsServer-ისას ან fetch-ით და push-ით ნანახს), მომდევნოები კი მას იყენებენ: ასე ამავე სამუშაოს
//push-ი შემდეგ ნაბიჯებმა SupportToolsServer-ის შეტყობინების გარეშეც იციან. SupportToolsServer-ს თითო git-ზე ერთხელ
//ეკითხებიან, ვერსიის გარეშე დარჩენილი git-ის ვერსიას კი მისი პირველი კლონის fetch-ი გაიგებს
public sealed class GitRemoteHeads
{
    private readonly ConcurrentDictionary<string, byte> _askedGitNames = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, GitHead> _heads = new(StringComparer.OrdinalIgnoreCase);

    internal bool TryGet(string gitName, [NotNullWhen(true)] out GitHead? head)
    {
        return _heads.TryGetValue(gitName, out head);
    }

    internal void Remember(string gitName, GitHead head)
    {
        _heads[gitName] = head;
    }

    //git-ები, რომელთა ვერსიაც ჯერ უცნობია და რომლებზეც SupportToolsServer-ისთვის ჯერ არ უკითხავთ. ისინი აქვე
    //აღინიშნება, რომ პასუხის მიუხედავად (ვერსია არ აქვს, სერვერი არ პასუხობს) მეორედ აღარ იკითხონ
    internal List<string> TakeGitsToAsk(IEnumerable<string> gitNames)
    {
        List<string> gitsToAsk = [];
        foreach (string gitName in gitNames)
        {
            if (!_heads.ContainsKey(gitName) && _askedGitNames.TryAdd(gitName, 0))
            {
                gitsToAsk.Add(gitName);
            }
        }

        return gitsToAsk;
    }
}
