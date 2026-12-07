using LibGitWork.SyncV3;
using Xunit;

namespace SupportTools.Tests.SyncV3;

public sealed class GitFolderStatusTests
{
    private const string Commit = "1dfa466db703de783bc9929e9bd765f2c870a1f2";

    [Fact]
    public void Parse_WhenTheFolderIsCleanAndAtItsUpstream_ReadsTheHeadAndTheBranch()
    {
        // Act
        var status = GitFolderStatus.Parse(
            $"# branch.oid {Commit}\n# branch.head main\n# branch.upstream origin/main\n# branch.ab +0 -0\n");

        // Assert
        Assert.Equal(new GitFolderStatus(Commit, "main", false, false) { BranchName = "main" }, status);
    }

    //git on Windows ends the lines with \r\n
    [Fact]
    public void Parse_WhenThereAreChanges_ReportsThem()
    {
        // Act
        var status = GitFolderStatus.Parse(
            $"# branch.oid {Commit}\r\n# branch.head main\r\n# branch.upstream origin/main\r\n# branch.ab +1 -0\r\n" +
            "1 .M N... 100644 100644 100644 abc abc Readme.txt\r\n? New file.txt\r\n");

        // Assert
        Assert.Equal(new GitFolderStatus(Commit, "main", true, true) { BranchName = "main" }, status);
    }

    //a branch name may hold slashes; only the name of the remote is cut off
    [Fact]
    public void Parse_WhenTheBranchNameHasSlashes_KeepsThem()
    {
        // Act
        var status = GitFolderStatus.Parse(
            $"# branch.oid {Commit}\n# branch.head feature/x\n# branch.upstream origin/feature/x\n# branch.ab +0 -2\n");

        // Assert
        Assert.Equal("feature/x", status.UpstreamBranch);
        Assert.True(status.TrackingRefDiffers);
    }

    //only an upstream of origin can be compared with the head that SupportToolsServer knows
    [Fact]
    public void Parse_WhenTheUpstreamIsOfAnotherRemote_HasNoUpstreamBranch()
    {
        // Act
        var status = GitFolderStatus.Parse(
            $"# branch.oid {Commit}\n# branch.head main\n# branch.upstream fork/main\n# branch.ab +0 -0\n");

        // Assert
        Assert.Null(status.UpstreamBranch);
    }

    //the upstream of another remote is still an upstream: the branch is synced with it, not published
    [Fact]
    public void Parse_WhenTheUpstreamIsOfAnotherRemote_IsNotABranchWithoutUpstream()
    {
        // Act
        var status = GitFolderStatus.Parse(
            $"# branch.oid {Commit}\n# branch.head main\n# branch.upstream fork/main\n# branch.ab +0 -0\n");

        // Assert
        Assert.Null(status.BranchWithoutUpstream);
    }

    //a branch made here and never pushed: git writes no upstream line, and the sync publishes the branch
    [Fact]
    public void Parse_WhenTheBranchHasNoUpstream_ReadsItsName()
    {
        // Act
        var status = GitFolderStatus.Parse($"# branch.oid {Commit}\r\n# branch.head download-temp-block\r\n");

        // Assert
        Assert.Equal(
            new GitFolderStatus(Commit, null, true, false)
            {
                BranchWithoutUpstream = "download-temp-block", BranchName = "download-temp-block"
            }, status);
    }

    //git prints the untracked file "branch.head x" as "? branch.head x": a file line is never read as a header, so the
    //branch to publish stays the real one
    [Fact]
    public void Parse_WhenAnUntrackedFileNameLooksLikeAHeader_TakesItOnlyAsAChange()
    {
        // Act
        var status = GitFolderStatus.Parse($"# branch.oid {Commit}\n# branch.head feature\n? branch.head x\n");

        // Assert
        Assert.Equal(
            new GitFolderStatus(Commit, null, true, true) { BranchWithoutUpstream = "feature", BranchName = "feature" },
            status);
    }

    //a detached HEAD has no branch to publish
    [Fact]
    public void Parse_WhenTheHeadIsDetached_HasNoUpstreamBranch()
    {
        // Act
        var status = GitFolderStatus.Parse($"# branch.oid {Commit}\n# branch.head (detached)\n");

        // Assert
        Assert.Equal(new GitFolderStatus(Commit, null, true, false), status);
    }

    //a repository without commits, or an upstream whose tracking ref is missing (no branch.ab line)
    [Fact]
    public void Parse_WhenThereIsNoCommitYet_HasNoHeadCommit()
    {
        // Act
        var status =
            GitFolderStatus.Parse("# branch.oid (initial)\n# branch.head main\n# branch.upstream origin/main\n");

        // Assert
        Assert.Equal(new GitFolderStatus(null, "main", true, false) { BranchName = "main" }, status);
    }

    //a merge that stopped on a conflict: the "u" lines are the unmerged files; the path is the last field and may hold
    //spaces, and git quotes a path with non-ASCII bytes
    [Fact]
    public void Parse_WhenThereAreUnmergedFiles_ListsThem()
    {
        // Act
        var status = GitFolderStatus.Parse(
            $"# branch.oid {Commit}\n# branch.head main\n# branch.upstream origin/main\n# branch.ab +1 -1\n" +
            "u UU N... 100644 100644 100644 100644 abc def 012 Directory.Packages.props\n" +
            "u AA N... 000000 100644 100644 100644 000 def 012 New Folder/a b.txt\n" +
            "u UU N... 100644 100644 100644 100644 abc def 012 \"\\341\\203\\244.txt\"\n" +
            "1 M. N... 100644 100644 100644 abc abc Readme.txt\n");

        // Assert
        Assert.True(status.HasChanges);
        Assert.Equal(["Directory.Packages.props", "New Folder/a b.txt", "ფ.txt"], status.UnmergedFiles);
    }

    //an ordinary change line whose path has spaces splits into as many fields as an unmerged line: only "u" lines count
    [Fact]
    public void Parse_WhenAChangedPathHasSpaces_DoesNotListItAsUnmerged()
    {
        // Act
        var status = GitFolderStatus.Parse(
            $"# branch.oid {Commit}\n# branch.head main\n1 .M N... 100644 100644 100644 abc abc New Folder/a b c.txt\n");

        // Assert
        Assert.True(status.HasChanges);
        Assert.Empty(status.UnmergedFiles);
    }

    [Fact]
    public void Parse_WhenThereAreNoUnmergedFiles_ListsNone()
    {
        // Act
        var status = GitFolderStatus.Parse(
            $"# branch.oid {Commit}\n# branch.head main\n1 .M N... 100644 100644 100644 abc abc Readme.txt\n");

        // Assert
        Assert.Empty(status.UnmergedFiles);
    }
}
