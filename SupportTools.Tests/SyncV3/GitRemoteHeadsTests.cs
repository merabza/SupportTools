using System.Collections.Generic;
using LibGitWork.SyncV3;
using Xunit;

namespace SupportTools.Tests.SyncV3;

public sealed class GitRemoteHeadsTests
{
    private readonly GitRemoteHeads _sut = new();

    [Fact]
    public void TryGet_WhenTheHeadWasRememberedWithAnotherCase_FindsIt()
    {
        // Arrange
        _sut.Remember("RepoA", new GitHead("main", "abc"));

        // Act
        bool found = _sut.TryGet("repoa", out GitHead? head);

        // Assert
        Assert.True(found);
        Assert.Equal(new GitHead("main", "abc"), head);
    }

    [Fact]
    public void Remember_WhenTheGitHasAHead_ReplacesIt()
    {
        // Arrange
        _sut.Remember("RepoA", new GitHead("main", "abc"));

        // Act
        _sut.Remember("REPOA", new GitHead("main", "def"));

        // Assert
        Assert.True(_sut.TryGet("RepoA", out GitHead? head));
        Assert.Equal("def", head.CommitId);
    }

    //a git with a known head needs no question; every other git is asked once, whatever the answer was
    [Fact]
    public void TakeGitsToAsk_WhenCalledAgain_ReturnsOnlyTheGitsThatWereNeitherKnownNorAsked()
    {
        // Arrange
        _sut.Remember("Known", new GitHead("main", "abc"));

        // Act
        List<string> first = _sut.TakeGitsToAsk(["Known", "RepoA", "RepoB", "repoa"]);
        List<string> second = _sut.TakeGitsToAsk(["RepoA", "RepoB", "RepoC"]);

        // Assert
        Assert.Equal(["RepoA", "RepoB"], first);
        Assert.Equal(["RepoC"], second);
        Assert.Empty(_sut.TakeGitsToAsk(["RepoC", "Known"]));
    }
}
