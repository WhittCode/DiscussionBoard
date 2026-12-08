
using System;
using System.Threading.Tasks;
using DiscussionBoard.Data;
using DiscussionBoard.Models;
using DiscussionBoard.Services;
using DiscussionBoard.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace DiscussionBoard.Tests.Voting;

/// <summary>
/// Tests voting functionality using a temporary SQLite database.
/// </summary>
public sealed class VoteServiceTests
{
    /// <summary>
    /// Creates test users, a forum, a discussion, and a post.
    /// </summary>
    private static async Task<(int threadId, int postId)> SeedAsync(
        ApplicationDbContext db)
    {
        // Create two users to test independent voting.
        db.Users.AddRange(
            new ApplicationUser
            {
                Id = "voter-one",
                UserName = "voter-one",
                Email = "voter-one@example.test"
            },
            new ApplicationUser
            {
                Id = "voter-two",
                UserName = "voter-two",
                Email = "voter-two@example.test"
            });

        // Create a forum containing a discussion.
        var forum = new Forum
        {
            Name = "Voting test forum"
        };

        var thread = new DiscussionThread
        {
            Forum = forum,
            ApplicationUserId = "voter-one",
            Title = "Voting test discussion",
            Content = "Discussion used for voting tests."
        };

        // Create a post belonging to the discussion.
        var post = new Post
        {
            DiscussionThread = thread,
            ApplicationUserId = "voter-one",
            Title = "Test reply",
            Content = "Post used for voting tests."
        };

        db.Posts.Add(post);

        await db.SaveChangesAsync();

        return (thread.Id, post.Id);
    }

    /// <summary>
    /// Verifies that a discussion upvote is saved correctly.
    /// </summary>
    [Fact]
    public async Task DiscussionUpvoteIsSaved()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var (threadId, _) = await SeedAsync(db);
        var service = new VoteService(db);

        await service.SetDiscussionVoteAsync(
            threadId, "voter-one", 1);

        var summary = await service.GetDiscussionSummaryAsync(
            threadId, "voter-one");

        Assert.Equal(1, summary.Upvotes);
        Assert.Equal(0, summary.Downvotes);
        Assert.Equal(1, summary.Score);
        Assert.Equal(1, summary.CurrentUserVote);

        // Confirm that the vote was saved in the database.
        Assert.Equal(1, await db.Votes.CountAsync());
    }

    /// <summary>
    /// Verifies that a post downvote is saved correctly.
    /// </summary>
    [Fact]
    public async Task PostDownvoteIsSaved()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var (_, postId) = await SeedAsync(db);
        var service = new VoteService(db);

        await service.SetPostVoteAsync(
            postId, "voter-one", -1);

        var summary = await service.GetPostSummaryAsync(
            postId, "voter-one");

        Assert.Equal(0, summary.Upvotes);
        Assert.Equal(1, summary.Downvotes);
        Assert.Equal(-1, summary.Score);
        Assert.Equal(-1, summary.CurrentUserVote);
    }

    /// <summary>
    /// Verifies that repeated votes do not create duplicate records.
    /// </summary>
    [Fact]
    public async Task DuplicateVoteDoesNotIncreaseTotal()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var (threadId, _) = await SeedAsync(db);
        var service = new VoteService(db);

        // Submit the same vote twice.
        await service.SetDiscussionVoteAsync(
            threadId, "voter-one", 1);

        await service.SetDiscussionVoteAsync(
            threadId, "voter-one", 1);

        var summary = await service.GetDiscussionSummaryAsync(
            threadId, "voter-one");

        Assert.Equal(1, summary.Upvotes);
        Assert.Equal(1, summary.Score);
        Assert.Equal(1, await db.Votes.CountAsync());
    }

    /// <summary>
    /// Verifies that changing a vote updates the existing record.
    /// </summary>
    [Fact]
    public async Task UserCanChangeVote()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var (threadId, _) = await SeedAsync(db);
        var service = new VoteService(db);

        // Change an upvote into a downvote.
        await service.SetDiscussionVoteAsync(
            threadId, "voter-one", 1);

        await service.SetDiscussionVoteAsync(
            threadId, "voter-one", -1);

        var summary = await service.GetDiscussionSummaryAsync(
            threadId, "voter-one");

        Assert.Equal(0, summary.Upvotes);
        Assert.Equal(1, summary.Downvotes);
        Assert.Equal(-1, summary.Score);
        Assert.Equal(-1, summary.CurrentUserVote);
        Assert.Equal(1, await db.Votes.CountAsync());
    }

    /// <summary>
    /// Verifies that users can remove their existing votes.
    /// </summary>
    [Fact]
    public async Task UserCanRemoveVote()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var (threadId, _) = await SeedAsync(db);
        var service = new VoteService(db);

        await service.SetDiscussionVoteAsync(
            threadId, "voter-one", 1);

        await service.RemoveDiscussionVoteAsync(
            threadId, "voter-one");

        var summary = await service.GetDiscussionSummaryAsync(
            threadId, "voter-one");

        Assert.Equal(0, summary.Upvotes);
        Assert.Equal(0, summary.Downvotes);
        Assert.Equal(0, summary.Score);
        Assert.Null(summary.CurrentUserVote);
        Assert.Empty(await db.Votes.ToListAsync());
    }

    /// <summary>
    /// Verifies that different users can vote independently.
    /// </summary>
    [Fact]
    public async Task MultipleUsersCanVoteIndependently()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var (threadId, _) = await SeedAsync(db);
        var service = new VoteService(db);

        await service.SetDiscussionVoteAsync(
            threadId, "voter-one", 1);

        await service.SetDiscussionVoteAsync(
            threadId, "voter-two", -1);

        var first = await service.GetDiscussionSummaryAsync(
            threadId, "voter-one");

        var second = await service.GetDiscussionSummaryAsync(
            threadId, "voter-two");

        Assert.Equal(1, first.Upvotes);
        Assert.Equal(1, first.Downvotes);
        Assert.Equal(0, first.Score);

        Assert.Equal(1, first.CurrentUserVote);
        Assert.Equal(-1, second.CurrentUserVote);

        Assert.Equal(2, await db.Votes.CountAsync());
    }

    /// <summary>
    /// Verifies that invalid voting values are rejected.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(-2)]
    public async Task InvalidVoteValueIsRejected(int value)
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var (threadId, _) = await SeedAsync(db);
        var service = new VoteService(db);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => service.SetDiscussionVoteAsync(
                threadId, "voter-one", value));

        // Confirm that no invalid vote was saved.
        Assert.Empty(await db.Votes.ToListAsync());
    }

    /// <summary>
    /// Verifies that nonexistent discussions cannot receive votes.
    /// </summary>
    [Fact]
    public async Task NonexistentDiscussionIsRejected()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        await SeedAsync(db);
        var service = new VoteService(db);

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.SetDiscussionVoteAsync(
                -999, "voter-one", 1));

        Assert.Empty(await db.Votes.ToListAsync());
    }

    /// <summary>
    /// Verifies that deleted posts cannot receive votes.
    /// </summary>
    [Fact]
    public async Task DeletedPostIsRejected()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var (_, postId) = await SeedAsync(db);
        var service = new VoteService(db);

        // Mark the post as deleted.
        var post = await db.Posts.SingleAsync(
            p => p.Id == postId);

        post.IsDeleted = true;

        await db.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.SetPostVoteAsync(
                postId, "voter-one", 1));

        Assert.Empty(await db.Votes.ToListAsync());
    }

    /// <summary>
    /// Verifies that post voting does not affect discussion voting.
    /// </summary>
    [Fact]
    public async Task PostAndDiscussionVotesAreIndependent()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var (threadId, postId) = await SeedAsync(db);
        var service = new VoteService(db);

        await service.SetDiscussionVoteAsync(
            threadId, "voter-one", 1);

        await service.SetPostVoteAsync(
            postId, "voter-one", -1);

        var discussion = await service.GetDiscussionSummaryAsync(
            threadId, "voter-one");

        var post = await service.GetPostSummaryAsync(
            postId, "voter-one");

        Assert.Equal(1, discussion.Score);
        Assert.Equal(-1, post.Score);
        Assert.Equal(2, await db.Votes.CountAsync());
    }
}
