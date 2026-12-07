using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using LibGitWork.ToolActions;
using Microsoft.Extensions.Logging;
using SupportToolsData.Models;
using SupportToolsServerApiContracts;
using SupportToolsServerApiContracts.Models;
using SystemTools.SharedKernel;
using SystemTools.SystemToolsShared;

namespace LibGitWork.SyncV3;

//სხვა პროექტის ფოლდერში მდებარე git-ის კლონების (პაკეტების რეპოზიტორიების კლონები მომხმარებელი პროექტის გვერდით)
//remote-ის ვერსიამდე მიყვანა V3-ის წესით, ისე რომ მათში არაფერი კომიტდება და არაფერი იგზავნება. remote-ის ცნობილ
//ვერსიაზე მდგარი სუფთა კლონი git სერვერს არ მიმართავს; დანარჩენები fetch-ით (remote update) და merge --ff-only-ით
//ეწევიან remote-ს, ისევე, როგორც ამას pull --ff-only გააკეთებდა. ცნობილი ვერსიები GitRemoteHeads-შია, უცნობებს კი
//SupportToolsServer-ისგან ერთი მოთხოვნით ითხოვს. კლონები ერთმანეთისგან დამოუკიდებელია და ერთდროულად რამდენიმე მოწმდება
public sealed class GitCopiesUpdater
{
    private readonly GitFolderCommands _commands;
    private readonly IHttpClientFactory? _httpClientFactory;
    private readonly ILogger? _logger;
    private readonly SupportToolsParameters _parameters;
    private readonly IProgressConsole? _progressConsole;
    private readonly GitRemoteHeads _remoteHeads;

    //httpClientFactory=null: SupportToolsServer არ გამოიყენება. progressConsole=null: დაფის გარეშე
    // ReSharper disable once ConvertToPrimaryConstructor
    internal GitCopiesUpdater(ILogger? logger, IHttpClientFactory? httpClientFactory, SupportToolsParameters parameters,
        GitRemoteHeads remoteHeads, IProgressConsole? progressConsole)
    {
        _logger = logger;
        _httpClientFactory = httpClientFactory;
        _parameters = parameters;
        _remoteHeads = remoteHeads;
        _progressConsole = progressConsole;
        _commands = new GitFolderCommands(parameters.GitExecutablePath);
    }

    public static GitCopiesUpdater Create(ILogger? logger, IHttpClientFactory httpClientFactory,
        SupportToolsParameters parameters, GitRemoteHeads remoteHeads)
    {
        //გადამისამართებულ გამოტანაში (ფაილი, სხვა პროგრამა) დაფა არ იხატება
        IProgressConsole? progressConsole = Console.IsOutputRedirected ? null : new SystemProgressConsole();
        return new GitCopiesUpdater(parameters.LogGitWork ? logger : null, httpClientFactory, parameters, remoteHeads,
            progressConsole);
    }

    //შედეგები copies-ის რიგით. სამუდამო სტრიქონებს აქ არაფერი წერს (მხოლოდ დაფა, სამუშაოს განმავლობაში), შედეგებს
    //გამომძახებელი აჩვენებს
    public async Task<IReadOnlyList<GitCopyUpdate>> Update(IReadOnlyList<GitCopy> copies,
        CancellationToken cancellationToken = default)
    {
        if (copies.Count == 0)
        {
            return [];
        }

        await ReadUnknownHeads(copies, cancellationToken);

        var updates = new GitCopyUpdate[copies.Count];
        int doneCount = 0;
        using (var board = new ParallelProgressBoard(_progressConsole))
        {
            board.SetHeader(Header(copies.Count, 0));
            Parallel.For(0, copies.Count,
                new ParallelOptions
                {
                    MaxDegreeOfParallelism = SyncMultipleProjectsGitsToolActionV3.MaxParallelism,
                    CancellationToken = cancellationToken
                }, i =>
                {
                    GitCopy copy = copies[i];
                    using (ProgressBoardLine line = board.StartLine($"{copy.GitName}  check  {copy.FolderPath}"))
                    {
                        updates[i] = UpdateCopy(copy,
                            step => line.SetText($"{copy.GitName}  {step}  {copy.FolderPath}"));
                    }

                    board.SetHeader(Header(copies.Count, Interlocked.Increment(ref doneCount)));
                });
        }

        return updates;
    }

    private static string Header(int count, int doneCount)
    {
        return string.Create(CultureInfo.InvariantCulture, $"Updating {count} copies: {doneCount} done");
    }

    //ვერსიებს, რომლებიც ამ სამუშაოში ჯერ არავის უნახავს, SupportToolsServer-ისგან ერთი მოთხოვნით ითხოვს, თითო git-ზე
    //ერთხელ. სერვერის გარეშე ან ვერსიის გარეშე დარჩენილი git-ის კლონს fetch-ი ამოწმებს
    private async Task ReadUnknownHeads(IReadOnlyList<GitCopy> copies, CancellationToken cancellationToken)
    {
        List<string> gitNames = _remoteHeads.TakeGitsToAsk(copies.Select(x => x.GitName));
        if (gitNames.Count == 0)
        {
            return;
        }

        string fetchText = $"the copies of {string.Join(", ", gitNames)} are checked with fetch";
        SupportToolsServerApiClient? apiClient = CreateApiClient(fetchText);
        if (apiClient is null)
        {
            return;
        }

        Result<List<StsGitRemoteHeadDataModel>> headsResult =
            await apiClient.GetGitRemoteHeads(gitNames, cancellationToken);
        if (headsResult.IsFailure)
        {
            StShared.WriteWarningLine(
                $"SupportToolsServer did not return the remote heads ({headsResult.Error.Description}): {fetchText}",
                true, _logger);
            return;
        }

        foreach (StsGitRemoteHeadDataModel head in headsResult.Value)
        {
            if (!string.IsNullOrWhiteSpace(head.BranchName) && !string.IsNullOrWhiteSpace(head.CommitId))
            {
                _remoteHeads.Remember(head.GitName, new GitHead(head.BranchName, head.CommitId));
            }
        }
    }

    private SupportToolsServerApiClient? CreateApiClient(string fetchText)
    {
        if (_httpClientFactory is null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(_parameters.SupportToolsServerWebApiClientName))
        {
            StShared.WriteWarningLine($"SupportToolsServerWebApiClientName is not specified: {fetchText}", true,
                _logger);
            return null;
        }

        try
        {
            return _parameters.GetSupportToolsServerApiClient(_logger, _httpClientFactory);
        }
        catch (InvalidOperationException e)
        {
            StShared.WriteWarningLine($"{e.Message}: {fetchText}", true, _logger);
            return null;
        }
    }

    private GitCopyUpdate UpdateCopy(GitCopy copy, Action<string> reportStep)
    {
        Result<GitFolderStatus> statusResult = _commands.ReadStatus(copy.FolderPath);
        if (statusResult.IsFailure)
        {
            return Failed(copy, statusResult.Error.Description);
        }

        //ცვლილებები მომხმარებლისაა (დაუსრულებელი merge-იც ცვლილებაა): კლონს არაფერი ეხება
        GitFolderStatus status = statusResult.Value;
        if (status.HasChanges)
        {
            return new GitCopyUpdate(copy, EGitCopyUpdateKind.HasChanges, null);
        }

        if (_remoteHeads.TryGet(copy.GitName, out GitHead? knownHead) &&
            status.UpstreamBranch == knownHead.BranchName && status.HeadCommit == knownHead.CommitId)
        {
            return LeaveAtKnownHead(copy, status, knownHead, reportStep);
        }

        reportStep("fetch");
        Result fetchResult = _commands.RemoteUpdate(copy.FolderPath);
        if (fetchResult.IsFailure)
        {
            return Failed(copy, fetchResult.Error.Description);
        }

        (GitState state, string? upstreamCommit, string? error) =
            GitRepositorySyncer.GetState(_commands, copy.FolderPath);
        if (upstreamCommit is not null)
        {
            RememberHead(copy.GitName, status.UpstreamBranch, upstreamCommit);
        }

        switch (state)
        {
            case GitState.NeedToPull:
                reportStep("merge");
                Result mergeResult = _commands.MergeFastForward(copy.FolderPath);
                return mergeResult.IsFailure
                    ? Failed(copy, mergeResult.Error.Description)
                    : new GitCopyUpdate(copy, EGitCopyUpdateKind.Pulled, null);
            //remote-ზე წინ მყოფი კლონის commit-ებს აქ არაფერი გზავნის: მათ მისი პროექტის სინქრონიზაცია გაგზავნის
            case GitState.UpToDate:
            case GitState.NeedToPush:
                return new GitCopyUpdate(copy, EGitCopyUpdateKind.Fetched, null);
            case GitState.Diverged:
                return Failed(copy,
                    "has commits that its remote does not have, and the remote has new commits too: it cannot be fast-forwarded");
            //GitState.Unknown: GetState მას ყოველთვის შეცდომის ტექსტით აბრუნებს
            default:
                return Failed(copy, error!);
        }
    }

    //HEAD remote-ის ცნობილ ვერსიაზეა. ლოკალური refs/remotes/origin/<branch> თუ ძველია, ის ისე ახლდება, როგორც ამას
    //fetch გააკეთებდა (V3-ის წესი), რომ git status-მა ტყუილი "ahead" არ აჩვენოს
    private GitCopyUpdate LeaveAtKnownHead(GitCopy copy, GitFolderStatus status, GitHead knownHead,
        Action<string> reportStep)
    {
        if (!status.TrackingRefDiffers)
        {
            return new GitCopyUpdate(copy, EGitCopyUpdateKind.AtRemoteHead, null);
        }

        reportStep("update tracking ref");
        Result updateResult =
            _commands.UpdateTrackingRef(copy.FolderPath, knownHead.BranchName, knownHead.CommitId);
        return updateResult.IsFailure
            ? Failed(copy, updateResult.Error.Description)
            : new GitCopyUpdate(copy, EGitCopyUpdateKind.AtRemoteHead, null);
    }

    //fetch-ის შემდეგ upstream remote-ის ვერსიაა: იმავე git-ის შემდეგი კლონები მას ადარებენ. GitRepositorySyncer-ის
    //წესით სხვა remote-ის ან სხვა branch-ის upstream ცნობილ ვერსიას არ ცვლის
    private void RememberHead(string gitName, string? upstreamBranch, string upstreamCommit)
    {
        if (upstreamBranch is not null && (!_remoteHeads.TryGet(gitName, out GitHead? knownHead) ||
                                           knownHead.BranchName == upstreamBranch))
        {
            _remoteHeads.Remember(gitName, new GitHead(upstreamBranch, upstreamCommit));
        }
    }

    private static GitCopyUpdate Failed(GitCopy copy, string errorMessage)
    {
        return new GitCopyUpdate(copy, EGitCopyUpdateKind.Failed, errorMessage);
    }
}
