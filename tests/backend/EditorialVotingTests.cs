using Factory.Business;
using Factory.Domains;
using Xunit;

namespace Factory.Tests;

public sealed class EditorialVotingTests
{
    private static EditorialLineup Lineup() => new(new("creator", "create", "analysis"),
        [new("reader", "review", "review")], new("director", "decide", "review"), 2, 7,
        new() { ["security"] = 8 }, 7, 1);

    [Fact]
    public void MissingCriteriaCannotApprove()
    {
        var lineup = Lineup();
        Assert.Throws<DomainException>(() => EditorialVoting.Validate(8, null, lineup));
        Assert.False(EditorialVoting.Passes([new("reader", [], 9, null)], lineup));
        Assert.False(EditorialVoting.Passes([new("reader", [], 9, new() { ["security"] = 7 })], lineup));
        Assert.True(EditorialVoting.Passes([new("reader", [], 9, new() { ["security"] = 8 })], lineup));
    }

    [Fact]
    public void VoteCountAndAverageAreBothRequired()
    {
        var lineup = Lineup() with { CriteriaTargets = null, MinimumReviewerVotes = 2 };
        Assert.False(EditorialVoting.Passes([new("a", [], 9), new("b", [], 5)], lineup));
        Assert.True(EditorialVoting.Passes([new("a", [], 8), new("b", [], 7)], lineup));
    }
}
