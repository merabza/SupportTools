using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LibGitWork.SyncV3;
using Microsoft.Extensions.Logging;
using Moq;
using ParametersManagement.LibApiClientParameters;
using SupportToolsData.Models;
using SupportToolsServerApiContracts.Models;
using Xunit;

namespace SupportTools.Tests.SyncV3;

//the real git over throwaway bare remotes (local paths, no network) and a simulated SupportToolsServer. A copy is a
//clone of a git in the folder of some project ({temp}\Projects\{project}\{git}); another computer pushes to the remote,
//so a copy that fetched would see the new commit
[Collection(ConsoleCaptureCollection.Name)]
public sealed class GitCopiesUpdaterTests : IDisposable
{
    private const string ApiClientName = "SupportToolsServer";
    private const string HeadsRequest = "GET /api/v1/git/gitremoteheads";

    private readonly StringWriter _consoleOutput = new(CultureInfo.InvariantCulture);
    private readonly Mock<IHttpClientFactory> _httpClientFactory = new();
    private readonly TextWriter _originalConsoleOutput;
    private readonly SupportToolsParameters _parameters = new();
    private readonly GitRemoteHeads _remoteHeads = new();
    private readonly Dictionary<string, string> _remotes = [];
    private readonly RoutingHttpMessageHandler _server = new();
    private readonly string _tempFolder = Directory.CreateTempSubdirectory("SupportToolsTests_").FullName;

    public GitCopiesUpdaterTests()
    {
        _originalConsoleOutput = Console.Out;
        Console.SetOut(_consoleOutput);
        AddRemote("Lib");
        _httpClientFactory.Setup(x => x.CreateClient(It.IsAny<string>())).Returns(() => new HttpClient(_server, false));
    }

    public void Dispose()
    {
        Console.SetOut(_originalConsoleOutput);
        _consoleOutput.Dispose();
        _server.Dispose();
        GitTestRepositories.DeleteFolder(_tempFolder);
    }

    //the copy is at the head that the work already knows: it is not fetched, although the remote moved on, the server
    //is not asked, and its tracking ref, which is current, is not written either
    [Fact]
    public async Task Update_WhenTheCopyIsAtTheKnownHead_LeavesItWithoutARequestToTheGitServer()
    {
        // Arrange
        UseServer();
        string copy = Clone("App", "Lib");
        string knownCommit = Head(copy);
        _remoteHeads.Remember("Lib", new GitHead("main", knownCommit));
        PushNewCommit("Lib");
        var console = new FakeProgressConsole(400, 30);

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut(console).Update([new GitCopy("Lib", copy)]);

        // Assert
        Assert.Equal([new GitCopyUpdate(new GitCopy("Lib", copy), EGitCopyUpdateKind.AtRemoteHead, null)], updates);
        Assert.Equal(knownCommit, Head(copy));
        Assert.Equal(knownCommit, TrackingRef(copy));
        Assert.Empty(_server.Requests);
        Assert.DoesNotContain(console.Writes,
            x => x.Text.StartsWith("Lib  update tracking ref", StringComparison.Ordinal));
    }

    //a server head without a branch is not used: the copy is fetched, and the head that fetch saw becomes the known one
    [Fact]
    public async Task Update_WhenTheServerHeadHasNoBranch_TakesTheHeadOfTheFetch()
    {
        // Arrange
        UseServer();
        string copy = Clone("App", "Lib");
        RespondHeads(("Lib", null, Head(copy)));
        string pushedCommit = PushNewCommit("Lib");

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        Assert.Equal(EGitCopyUpdateKind.Pulled, Assert.Single(updates).Kind);
        Assert.True(_remoteHeads.TryGet("Lib", out GitHead? head));
        Assert.Equal(new GitHead("main", pushedCommit), head);
    }

    //the run pushed the git after the copy was cloned: the copy fetches and fast-forwards to the known head
    [Fact]
    public async Task Update_WhenTheCopyIsBehindTheKnownHead_PullsIt()
    {
        // Arrange
        string copy = Clone("App", "Lib");
        string pushedCommit = PushNewCommit("Lib");
        _remoteHeads.Remember("Lib", new GitHead("main", pushedCommit));

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        Assert.Equal(EGitCopyUpdateKind.Pulled, Assert.Single(updates).Kind);
        Assert.Equal(pushedCommit, Head(copy));
        Assert.True(_remoteHeads.TryGet("Lib", out GitHead? head));
        Assert.Equal(new GitHead("main", pushedCommit), head);
    }

    //HEAD is at the known head, but refs/remotes/origin/main is older: it is moved there as a fetch would move it,
    //without a fetch (the newer commit of the remote stays unknown)
    [Fact]
    public async Task Update_WhenTheTrackingRefIsOlderThanTheKnownHead_MovesItWithoutFetching()
    {
        // Arrange
        string copy = CloneWithOldTrackingRef(out string knownCommit);

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        Assert.Equal(EGitCopyUpdateKind.AtRemoteHead, Assert.Single(updates).Kind);
        Assert.Equal(knownCommit, Head(copy));
        Assert.Equal(knownCommit, TrackingRef(copy));
    }

    //without SupportToolsServer the first copy of the git fetches; the remote head it saw serves the next copy, which
    //is not fetched any more. The warning comes once
    [Fact]
    public async Task Update_WhenThereIsNoServer_FetchesTheFirstCopyAndComparesTheNextOneWithItsHead()
    {
        // Arrange
        string appCopy = Clone("App", "Lib");
        string pushedCommit = PushNewCommit("Lib");
        string toolCopy = Clone("Tool", "Lib");
        GitCopiesUpdater sut = CreateSut();

        // Act
        IReadOnlyList<GitCopyUpdate> appUpdates = await sut.Update([new GitCopy("Lib", appCopy)]);
        PushNewCommit("Lib");
        IReadOnlyList<GitCopyUpdate> toolUpdates = await sut.Update([new GitCopy("Lib", toolCopy)]);

        // Assert
        Assert.Equal(EGitCopyUpdateKind.Pulled, Assert.Single(appUpdates).Kind);
        Assert.Equal(EGitCopyUpdateKind.AtRemoteHead, Assert.Single(toolUpdates).Kind);
        Assert.Equal(pushedCommit, Head(appCopy));
        Assert.Equal(pushedCommit, TrackingRef(toolCopy));
        Assert.Single(ConsoleLines(),
            x => x.Contains(
                "SupportToolsServerWebApiClientName is not specified: the copies of Lib are checked with fetch",
                StringComparison.Ordinal));
    }

    //the server's head of a git that the work does not know yet; it is asked once, only for the unknown gits
    [Fact]
    public async Task Update_WhenTheServerKnowsTheHead_AsksItOnceForTheUnknownGits()
    {
        // Arrange
        UseServer();
        AddRemote("Ext");
        string libCopy = Clone("App", "Lib");
        string extCopy = Clone("App", "Ext");
        string libCommit = Head(libCopy);
        _remoteHeads.Remember("Ext", new GitHead("main", Head(extCopy)));
        RespondHeads(("Lib", "main", libCommit));
        PushNewCommit("Lib");
        GitCopiesUpdater sut = CreateSut();

        // Act
        IReadOnlyList<GitCopyUpdate> firstUpdates =
            await sut.Update([new GitCopy("Lib", libCopy), new GitCopy("Ext", extCopy)]);
        IReadOnlyList<GitCopyUpdate> secondUpdates = await sut.Update([new GitCopy("Lib", Clone("Tool", "Lib"))]);

        // Assert
        Assert.Equal([EGitCopyUpdateKind.AtRemoteHead, EGitCopyUpdateKind.AtRemoteHead],
            firstUpdates.Select(x => x.Kind));
        Assert.Equal(libCommit, Head(libCopy));
        Assert.Equal([(HeadsRequest, "?names=Lib")], _server.Requests);
        //the second copy was cloned after the push, so it is not at the head the server knows: it is fetched
        Assert.Equal(EGitCopyUpdateKind.Fetched, Assert.Single(secondUpdates).Kind);
    }

    [Fact]
    public async Task Update_WhenTheServerDoesNotAnswer_WarnsAndFetches()
    {
        // Arrange
        UseServer();
        _server.Respond(HeadsRequest, HttpStatusCode.InternalServerError, "{}");
        string copy = Clone("App", "Lib");
        string pushedCommit = PushNewCommit("Lib");

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        Assert.Equal(EGitCopyUpdateKind.Pulled, Assert.Single(updates).Kind);
        Assert.Equal(pushedCommit, Head(copy));
        Assert.Contains("SupportToolsServer did not return the remote heads (", ConsoleText(),
            StringComparison.Ordinal);
        Assert.Contains("): the copies of Lib are checked with fetch", ConsoleText(), StringComparison.Ordinal);
    }

    //the changes belong to the user: nothing is fetched or merged
    [Fact]
    public async Task Update_WhenTheCopyHasLocalChanges_LeavesItAsItIs()
    {
        // Arrange
        string copy = Clone("App", "Lib");
        string initialCommit = Head(copy);
        await File.WriteAllTextAsync(Path.Combine(copy, "Local.txt"), "local");
        PushNewCommit("Lib");

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        Assert.Equal(EGitCopyUpdateKind.HasChanges, Assert.Single(updates).Kind);
        Assert.Equal(initialCommit, Head(copy));
        Assert.Equal(initialCommit, TrackingRef(copy));
        Assert.True(File.Exists(Path.Combine(copy, "Local.txt")));
    }

    //a commit of its own and a new commit of the remote: pull --ff-only would refuse it too
    [Fact]
    public async Task Update_WhenTheCopyAndItsRemoteHaveDiverged_FailsAndKeepsTheCopy()
    {
        // Arrange
        string copy = Clone("App", "Lib");
        GitTestRepositories.CommitChange(copy, "Local.txt", "local");
        string localCommit = Head(copy);
        string pushedCommit = PushNewCommit("Lib");

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        GitCopyUpdate update = Assert.Single(updates);
        Assert.Equal(EGitCopyUpdateKind.Failed, update.Kind);
        Assert.Equal(
            "has commits that its remote does not have, and the remote has new commits too: it cannot be fast-forwarded",
            update.ErrorMessage);
        Assert.Equal(localCommit, Head(copy));
        //the fetch saw the remote head, which serves the next copies of the git
        Assert.True(_remoteHeads.TryGet("Lib", out GitHead? head));
        Assert.Equal(pushedCommit, head.CommitId);
    }

    //a copy ahead of its remote keeps its commits: they are not sent from here
    [Fact]
    public async Task Update_WhenTheCopyIsAheadOfItsRemote_FetchesAndKeepsItsCommits()
    {
        // Arrange
        string copy = Clone("App", "Lib");
        GitTestRepositories.CommitChange(copy, "Local.txt", "local");
        string localCommit = Head(copy);

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        Assert.Equal(EGitCopyUpdateKind.Fetched, Assert.Single(updates).Kind);
        Assert.Equal(localCommit, Head(copy));
        Assert.Equal(GitTestRepositories.RunGit("-C", _remotes["Lib"], "rev-parse", "main"), TrackingRef(copy));
    }

    [Fact]
    public async Task Update_WhenTheCopyHasADetachedHead_Fails()
    {
        // Arrange
        string copy = Clone("App", "Lib");
        GitTestRepositories.RunGit("-C", copy, "checkout", "--detach");

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        GitCopyUpdate update = Assert.Single(updates);
        Assert.Equal(EGitCopyUpdateKind.Failed, update.Kind);
        Assert.StartsWith("has no upstream branch: ", update.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Update_WhenTheFolderIsNotAGitRepository_Fails()
    {
        // Arrange
        string folder = Path.Combine(_tempFolder, "Projects", "App", "Lib");
        Directory.CreateDirectory(folder);

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", folder)]);

        // Assert
        GitCopyUpdate update = Assert.Single(updates);
        Assert.Equal(EGitCopyUpdateKind.Failed, update.Kind);
        Assert.Contains("git status", update.ErrorMessage, StringComparison.Ordinal);
    }

    //the copies are independent: they are updated at the same time under the board, which is gone afterwards; the
    //results keep the order of the copies
    [Fact]
    public async Task Update_WhenSeveralCopiesAreBehind_PullsThemAllUnderTheBoard()
    {
        // Arrange
        AddRemote("Ext");
        AddRemote("Core");
        List<GitCopy> copies =
            [new("Lib", Clone("App", "Lib")), new("Ext", Clone("App", "Ext")), new("Core", Clone("App", "Core"))];
        List<string> pushedCommits = [PushNewCommit("Lib"), PushNewCommit("Ext"), PushNewCommit("Core")];
        var console = new FakeProgressConsole(120, 30);

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut(console).Update(copies);

        // Assert
        Assert.Equal(copies, updates.Select(x => x.Copy));
        Assert.All(updates, x => Assert.Equal(EGitCopyUpdateKind.Pulled, x.Kind));
        Assert.Equal(pushedCommits, copies.Select(x => Head(x.FolderPath)));
        Assert.Contains(console.Writes, x => x.Text.StartsWith("Updating 3 copies: 3 done", StringComparison.Ordinal));
        Assert.Empty(console.Lines);
        Assert.True(console.CursorVisible);
    }

    //no request and not even an empty board
    [Fact]
    public async Task Update_WhenThereAreNoCopies_DoesNothing()
    {
        // Arrange
        UseServer();
        var console = new FakeProgressConsole(400, 30);

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut(console).Update([]);

        // Assert
        Assert.Empty(updates);
        Assert.Empty(_server.Requests);
        Assert.Empty(console.Writes);
    }

    //the logger reaches the updater only when the git work is logged, like the logger of the V3 sync
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Create_WhenGitWorkIsLoggedOrNot_LogsTheWarningsOnlyWhenLogged(bool logGitWork)
    {
        // Arrange
        _parameters.LogGitWork = logGitWork;
        string copy = Clone("App", "Lib");
        var logger = new RecordingLogger();

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await GitCopiesUpdater
            .Create(logger, _httpClientFactory.Object, _parameters, _remoteHeads).Update([new GitCopy("Lib", copy)]);

        // Assert
        Assert.Equal(EGitCopyUpdateKind.Fetched, Assert.Single(updates).Kind);
        Assert.Equal(logGitWork,
            logger.Messages.Contains((LogLevel.Warning,
                "SupportToolsServerWebApiClientName is not specified: the copies of Lib are checked with fetch")));
    }

    //without a factory SupportToolsServer is not used at all: no request and no warning
    [Fact]
    public async Task Update_WhenThereIsNoHttpClientFactory_FetchesWithoutAskingTheServer()
    {
        // Arrange
        UseServer();
        string copy = Clone("App", "Lib");
        string pushedCommit = PushNewCommit("Lib");

        // Act
        IReadOnlyList<GitCopyUpdate> updates =
            await new GitCopiesUpdater(null, null, _parameters, _remoteHeads, null).Update([new GitCopy("Lib", copy)]);

        // Assert
        Assert.Equal(EGitCopyUpdateKind.Pulled, Assert.Single(updates).Kind);
        Assert.Equal(pushedCommit, Head(copy));
        Assert.Empty(_server.Requests);
        Assert.DoesNotContain("checked with fetch", ConsoleText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Update_WhenTheApiClientIsMissing_WarnsAndFetches()
    {
        // Arrange
        _parameters.SupportToolsServerWebApiClientName = "MissingClient";
        string copy = Clone("App", "Lib");

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        Assert.Equal(EGitCopyUpdateKind.Fetched, Assert.Single(updates).Kind);
        Assert.Contains("ApiClient with name MissingClient does not exists: the copies of Lib are checked with fetch",
            ConsoleText(), StringComparison.Ordinal);
        Assert.Empty(_server.Requests);
    }

    //the server returns the git without a head (it could not read it): its copy is fetched, and the remote head seen
    //by that fetch becomes the known head
    [Fact]
    public async Task Update_WhenTheServerHasNoHeadOfTheGit_FetchesTheCopy()
    {
        // Arrange
        UseServer();
        RespondHeads(("Lib", null, null));
        string copy = Clone("App", "Lib");
        string pushedCommit = PushNewCommit("Lib");

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        Assert.Equal(EGitCopyUpdateKind.Pulled, Assert.Single(updates).Kind);
        Assert.True(_remoteHeads.TryGet("Lib", out GitHead? head));
        Assert.Equal(new GitHead("main", pushedCommit), head);
    }

    //one warning names every git that is checked with fetch
    [Fact]
    public async Task Update_WhenSeveralGitsAreUnknownWithoutAServer_NamesThemInOneWarning()
    {
        // Arrange
        AddRemote("Ext");
        List<GitCopy> copies = [new("Lib", Clone("App", "Lib")), new("Ext", Clone("App", "Ext"))];

        // Act
        await CreateSut().Update(copies);

        // Assert
        Assert.Single(ConsoleLines(),
            x => x.Contains(
                "SupportToolsServerWebApiClientName is not specified: the copies of Lib, Ext are checked with fetch",
                StringComparison.Ordinal));
    }

    //a copy on another branch is never at the known head of the git, even at the same commit: it is fetched
    [Fact]
    public async Task Update_WhenTheCopyIsOnAnotherBranchAtTheKnownCommit_FetchesIt()
    {
        // Arrange
        string copy = CloneOnBranchDev("App");
        _remoteHeads.Remember("Lib", new GitHead("main", Head(copy)));

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        Assert.Equal(EGitCopyUpdateKind.Fetched, Assert.Single(updates).Kind);
    }

    //the head of another branch, seen by the fetch of a copy on that branch, does not replace the known head
    [Fact]
    public async Task Update_WhenACopyOnAnotherBranchIsPulled_KeepsTheKnownHead()
    {
        // Arrange
        string copy = CloneOnBranchDev("App");
        var knownHead = new GitHead("main", Head(copy));
        _remoteHeads.Remember("Lib", knownHead);
        PushNewCommit("Lib", "dev");

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        Assert.Equal(EGitCopyUpdateKind.Pulled, Assert.Single(updates).Kind);
        Assert.True(_remoteHeads.TryGet("Lib", out GitHead? head));
        Assert.Equal(knownHead, head);
    }

    //refs/remotes/origin/main is locked, so the move of the old tracking ref fails
    [Fact]
    public async Task Update_WhenTheOldTrackingRefCannotBeMoved_Fails()
    {
        // Arrange
        string copy = CloneWithOldTrackingRef(out _);
        await File.WriteAllTextAsync(Path.Combine(copy, ".git", "refs", "remotes", "origin", "main.lock"), "");

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        GitCopyUpdate update = Assert.Single(updates);
        Assert.Equal(EGitCopyUpdateKind.Failed, update.Kind);
        Assert.Contains("git update-ref refs/remotes/origin/main", update.ErrorMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Update_WhenTheRemoteCannotBeFetched_Fails()
    {
        // Arrange
        string copy = Clone("App", "Lib");
        GitTestRepositories.DeleteFolder(_remotes["Lib"]);

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        GitCopyUpdate update = Assert.Single(updates);
        Assert.Equal(EGitCopyUpdateKind.Failed, update.Kind);
        Assert.StartsWith("git remote update failed", update.ErrorMessage, StringComparison.Ordinal);
    }

    //the index is locked: git status still works and the fetch needs no index, but the merge fails
    [Fact]
    public async Task Update_WhenTheMergeFails_FailsAndKeepsTheCopy()
    {
        // Arrange
        string copy = Clone("App", "Lib");
        string initialCommit = Head(copy);
        _remoteHeads.Remember("Lib", new GitHead("main", PushNewCommit("Lib")));
        await File.WriteAllTextAsync(Path.Combine(copy, ".git", "index.lock"), "");

        // Act
        IReadOnlyList<GitCopyUpdate> updates = await CreateSut().Update([new GitCopy("Lib", copy)]);

        // Assert
        GitCopyUpdate update = Assert.Single(updates);
        Assert.Equal(EGitCopyUpdateKind.Failed, update.Kind);
        Assert.StartsWith("git merge --ff-only @{u} failed", update.ErrorMessage, StringComparison.Ordinal);
        Assert.Equal(initialCommit, Head(copy));
    }

    //the board shows the header from the start and every step of the running copy
    [Fact]
    public async Task Update_WhenTheCopyIsBehind_ShowsItsStepsOnTheBoard()
    {
        // Arrange
        string copy = Clone("App", "Lib");
        _remoteHeads.Remember("Lib", new GitHead("main", PushNewCommit("Lib")));
        var console = new FakeProgressConsole(400, 30);

        // Act
        await CreateSut(console).Update([new GitCopy("Lib", copy)]);

        // Assert
        List<string> texts = [.. console.Writes.Select(x => x.Text.TrimEnd())];
        Assert.Contains("Updating 1 copies: 0 done", texts);
        Assert.Contains($"Lib  check  {copy}", texts);
        Assert.Contains($"Lib  fetch  {copy}", texts);
        Assert.Contains($"Lib  merge  {copy}", texts);
        Assert.Contains("Updating 1 copies: 1 done", texts);
    }

    [Fact]
    public async Task Update_WhenTheOldTrackingRefIsMoved_ShowsTheStepOnTheBoard()
    {
        // Arrange
        string copy = CloneWithOldTrackingRef(out _);
        var console = new FakeProgressConsole(400, 30);

        // Act
        await CreateSut(console).Update([new GitCopy("Lib", copy)]);

        // Assert
        Assert.Contains(console.Writes, x => x.Text.TrimEnd() == $"Lib  update tracking ref  {copy}");
    }

    //a cancelled run does not touch the copies
    [Fact]
    public async Task Update_WhenCancelled_ThrowsBeforeTouchingTheCopies()
    {
        // Arrange
        string copy = Clone("App", "Lib");
        string initialCommit = Head(copy);
        PushNewCommit("Lib");
        using var cancellationTokenSource = new CancellationTokenSource();
        await cancellationTokenSource.CancelAsync();

        // Act
        Task Act() => CreateSut().Update([new GitCopy("Lib", copy)], cancellationTokenSource.Token);

        // Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(Act);
        Assert.Equal(initialCommit, Head(copy));
        Assert.Equal(initialCommit, TrackingRef(copy));
    }

    private GitCopiesUpdater CreateSut(IProgressConsole? progressConsole = null)
    {
        return new GitCopiesUpdater(null, _httpClientFactory.Object, _parameters, _remoteHeads, progressConsole);
    }

    //a copy of Lib in project App at the known head, whose refs/remotes/origin/main is older than HEAD; the remote has
    //a newer commit that a fetch would bring
    private string CloneWithOldTrackingRef(out string knownCommit)
    {
        string copy = Clone("App", "Lib");
        string initialCommit = Head(copy);
        knownCommit = PushNewCommit("Lib");
        GitTestRepositories.RunGit("-C", copy, "pull");
        GitTestRepositories.RunGit("-C", copy, "update-ref", "refs/remotes/origin/main", initialCommit);
        _remoteHeads.Remember("Lib", new GitHead("main", knownCommit));
        PushNewCommit("Lib");
        return copy;
    }

    //a copy of Lib in the project's folder on branch dev, which the remote has at the commit of main
    private string CloneOnBranchDev(string projectName)
    {
        string copy = Clone(projectName, "Lib");
        GitTestRepositories.RunGit("-C", copy, "push", "origin", "HEAD:dev");
        GitTestRepositories.RunGit("-C", copy, "fetch");
        GitTestRepositories.RunGit("-C", copy, "checkout", "-b", "dev", "--track", "origin/dev");
        return copy;
    }

    private void UseServer()
    {
        _parameters.SupportToolsServerWebApiClientName = ApiClientName;
        _parameters.ApiClients[ApiClientName] = new ApiClientSettings { Server = "http://127.0.0.1:0/api/v1" };
    }

    private void RespondHeads(params (string GitName, string? BranchName, string? CommitId)[] heads)
    {
        _server.Respond(HeadsRequest, HttpStatusCode.OK,
            JsonSerializer.Serialize(heads.Select(x => new StsGitRemoteHeadDataModel
            {
                GitName = x.GitName,
                BranchName = x.BranchName,
                CommitId = x.CommitId,
                ErrorDescription = x.CommitId is null ? "Remote head cannot be read" : null
            }).ToList()));
    }

    private void AddRemote(string gitName)
    {
        _remotes[gitName] = GitTestRepositories.CreateRemote(_tempFolder, gitName,
            new Dictionary<string, string> { ["Readme.txt"] = gitName, [".gitignore"] = "bin/" });
    }

    private string Clone(string projectName, string gitName)
    {
        string folder = Path.Combine(_tempFolder, "Projects", projectName, gitName);
        GitTestRepositories.RunGit("clone", _remotes[gitName], folder);
        GitTestRepositories.ConfigureRepository(folder);
        return folder;
    }

    //another computer pushes a commit to a branch of the remote; returns the commit
    private string PushNewCommit(string gitName, string branchName = "main")
    {
        string other = Path.Combine(_tempFolder, "Other", gitName);
        if (!Directory.Exists(other))
        {
            GitTestRepositories.RunGit("clone", _remotes[gitName], other);
            GitTestRepositories.ConfigureRepository(other);
        }

        GitTestRepositories.RunGit("-C", other, "fetch");
        GitTestRepositories.RunGit("-C", other, "checkout", "-q", "-B", branchName, $"origin/{branchName}");
        GitTestRepositories.CommitChange(other, "Other.txt", Guid.NewGuid().ToString());
        GitTestRepositories.RunGit("-C", other, "push", "origin", $"HEAD:{branchName}");
        return Head(other);
    }

    private static string Head(string folder)
    {
        return GitTestRepositories.RunGit("-C", folder, "rev-parse", "HEAD");
    }

    private static string TrackingRef(string folder)
    {
        return GitTestRepositories.RunGit("-C", folder, "rev-parse", "refs/remotes/origin/main");
    }

    private string ConsoleText()
    {
        return _consoleOutput.ToString();
    }

    private string[] ConsoleLines()
    {
        return ConsoleText().Split(Environment.NewLine);
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<(LogLevel Level, string Message)> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add((logLevel, formatter(state, exception)));
        }
    }

    //remembers every request ("METHOD path" and query) and answers by "METHOD path" (404 when not registered)
    private sealed class RoutingHttpMessageHandler : HttpMessageHandler
    {
        private readonly Dictionary<string, (HttpStatusCode StatusCode, string Body)> _responses = [];

        public List<(string Request, string Query)> Requests { get; } = [];

        public void Respond(string request, HttpStatusCode statusCode, string body)
        {
            _responses[request] = (statusCode, body);
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            string key = $"{request.Method} {request.RequestUri!.AbsolutePath}";
            lock (Requests)
            {
                Requests.Add((key, request.RequestUri.Query));
            }

            if (!_responses.TryGetValue(key, out (HttpStatusCode StatusCode, string Body) response))
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound) { RequestMessage = request });
            }

            return Task.FromResult(new HttpResponseMessage(response.StatusCode)
            {
                RequestMessage = request,
                Content = new StringContent(response.Body, Encoding.UTF8,
                    response.StatusCode == HttpStatusCode.OK ? "application/json" : "application/problem+json")
            });
        }
    }
}
