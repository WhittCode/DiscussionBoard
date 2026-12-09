using DiscussionBoard.Models;
using DiscussionBoard.Services;
using DiscussionBoard.Tests.Infrastructure;
using Xunit;

namespace DiscussionBoard.Tests.Statistics;

/// <summary>
/// Tests the accuracy of application statistics and verifies
/// that soft-deleted content is excluded from public counts.
/// </summary>
public class ApplicationStatisticsServiceTests
{
    /// <summary>
    /// Verifies that an empty database returns zero statistics.
    /// </summary>
    [Fact]
    public async Task EmptyDatabaseReturnsZeroCounts()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var service = new ApplicationStatisticsService(db);

        var statistics = await service.GetStatisticsAsync();

        Assert.Equal(0, statistics.UserCount);
        Assert.Equal(0, statistics.ForumCount);
        Assert.Equal(0, statistics.DiscussionCount);
        Assert.Equal(0, statistics.PostCount);
    }

    /// <summary>
    /// Verifies that existing database records are counted correctly.
    /// </summary>
    [Fact]
    public async Task StatisticsCountExistingRecords()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var user = new ApplicationUser
        {
            Id = "statistics-user",
            UserName = "statistics@example.test",
            Email = "statistics@example.test",
            DisplayName = "Statistics User"
        };

        var forum = new Forum
        {
            Name = "Statistics Forum"
        };

        db.Users.Add(user);
        db.Forums.Add(forum);

        await db.SaveChangesAsync();

        var discussion = new DiscussionThread
        {
            ForumId = forum.Id,
            ApplicationUserId = user.Id,
            Title = "Statistics Discussion",
            Content = "Test discussion content."
        };

        db.DiscussionThreads.Add(discussion);

        await db.SaveChangesAsync();

        var post = new Post
        {
            DiscussionThreadId = discussion.Id,
            ApplicationUserId = user.Id,
            Title = "Statistics Post",
            Content = "Test post content."
        };

        db.Posts.Add(post);

        await db.SaveChangesAsync();

        var service = new ApplicationStatisticsService(db);

        var statistics = await service.GetStatisticsAsync();

        Assert.Equal(1, statistics.UserCount);
        Assert.Equal(1, statistics.ForumCount);
        Assert.Equal(1, statistics.DiscussionCount);
        Assert.Equal(1, statistics.PostCount);
    }

    /// <summary>
    /// Verifies that statistics update when new records are created.
    /// </summary>
    [Fact]
    public async Task StatisticsUpdateWhenRecordsAreCreated()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var service = new ApplicationStatisticsService(db);

        var before = await service.GetStatisticsAsync();

        var user = new ApplicationUser
        {
            Id = "new-statistics-user",
            UserName = "newuser@example.test",
            Email = "newuser@example.test",
            DisplayName = "New Statistics User"
        };

        var forum = new Forum
        {
            Name = "New Forum"
        };

        db.Users.Add(user);
        db.Forums.Add(forum);

        await db.SaveChangesAsync();

        var discussion = new DiscussionThread
        {
            ForumId = forum.Id,
            ApplicationUserId = user.Id,
            Title = "New Discussion",
            Content = "New discussion content."
        };

        db.DiscussionThreads.Add(discussion);

        await db.SaveChangesAsync();

        var post = new Post
        {
            DiscussionThreadId = discussion.Id,
            ApplicationUserId = user.Id,
            Title = "New Post",
            Content = "New post content."
        };

        db.Posts.Add(post);

        await db.SaveChangesAsync();

        var after = await service.GetStatisticsAsync();

        Assert.Equal(before.UserCount + 1, after.UserCount);
        Assert.Equal(before.ForumCount + 1, after.ForumCount);
        Assert.Equal(before.DiscussionCount + 1, after.DiscussionCount);
        Assert.Equal(before.PostCount + 1, after.PostCount);
    }

    /// <summary>
    /// Verifies that deleted posts are excluded from statistics.
    /// </summary>
    [Fact]
    public async Task DeletedPostsAreExcluded()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var user = new ApplicationUser
        {
            Id = "deleted-post-user",
            UserName = "deletedpost@example.test",
            Email = "deletedpost@example.test",
            DisplayName = "Test User"
        };

        var forum = new Forum
        {
            Name = "Active Forum"
        };

        db.Users.Add(user);
        db.Forums.Add(forum);

        await db.SaveChangesAsync();

        var discussion = new DiscussionThread
        {
            ForumId = forum.Id,
            ApplicationUserId = user.Id,
            Title = "Active Discussion",
            Content = "Discussion content."
        };

        db.DiscussionThreads.Add(discussion);

        await db.SaveChangesAsync();

        db.Posts.Add(new Post
        {
            DiscussionThreadId = discussion.Id,
            ApplicationUserId = user.Id,
            Title = "Active Post",
            Content = "Visible post."
        });

        db.Posts.Add(new Post
        {
            DiscussionThreadId = discussion.Id,
            ApplicationUserId = user.Id,
            Title = "Deleted Post",
            Content = "Deleted post content.",
            IsDeleted = true
        });

        await db.SaveChangesAsync();

        var service = new ApplicationStatisticsService(db);

        var statistics = await service.GetStatisticsAsync();

        Assert.Equal(1, statistics.PostCount);
    }

    /// <summary>
    /// Verifies that deleted discussions and their posts
    /// are excluded from public statistics.
    /// </summary>
    [Fact]
    public async Task DeletedDiscussionsAndTheirPostsAreExcluded()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var user = new ApplicationUser
        {
            Id = "deleted-discussion-user",
            UserName = "deleteddiscussion@example.test",
            Email = "deleteddiscussion@example.test",
            DisplayName = "Test User"
        };

        var forum = new Forum
        {
            Name = "Active Forum"
        };

        db.Users.Add(user);
        db.Forums.Add(forum);

        await db.SaveChangesAsync();

        var discussion = new DiscussionThread
        {
            ForumId = forum.Id,
            ApplicationUserId = user.Id,
            Title = "Deleted Discussion",
            Content = "Deleted discussion content.",
            IsDeleted = true
        };

        db.DiscussionThreads.Add(discussion);

        await db.SaveChangesAsync();

        db.Posts.Add(new Post
        {
            DiscussionThreadId = discussion.Id,
            ApplicationUserId = user.Id,
            Title = "Post in Deleted Discussion",
            Content = "Post content."
        });

        await db.SaveChangesAsync();

        var service = new ApplicationStatisticsService(db);

        var statistics = await service.GetStatisticsAsync();

        Assert.Equal(1, statistics.UserCount);
        Assert.Equal(1, statistics.ForumCount);
        Assert.Equal(0, statistics.DiscussionCount);
        Assert.Equal(0, statistics.PostCount);
    }

    /// <summary>
    /// Verifies that deleted forums and their associated
    /// discussions and posts are excluded.
    /// </summary>
    [Fact]
    public async Task DeletedForumsAndTheirContentAreExcluded()
    {
        await using var fixture = await DatabaseFixture.CreateAsync();
        await using var db = fixture.CreateContext();

        var user = new ApplicationUser
        {
            Id = "deleted-forum-user",
            UserName = "deletedforum@example.test",
            Email = "deletedforum@example.test",
            DisplayName = "Test User"
        };

        var forum = new Forum
        {
            Name = "Deleted Forum",
            IsDeleted = true
        };

        db.Users.Add(user);
        db.Forums.Add(forum);

        await db.SaveChangesAsync();

        var discussion = new DiscussionThread
        {
            ForumId = forum.Id,
            ApplicationUserId = user.Id,
            Title = "Discussion in Deleted Forum",
            Content = "Discussion content."
        };

        db.DiscussionThreads.Add(discussion);

        await db.SaveChangesAsync();

        db.Posts.Add(new Post
        {
            DiscussionThreadId = discussion.Id,
            ApplicationUserId = user.Id,
            Title = "Post in Deleted Forum",
            Content = "Post content."
        });

        await db.SaveChangesAsync();

        var service = new ApplicationStatisticsService(db);

        var statistics = await service.GetStatisticsAsync();

        Assert.Equal(1, statistics.UserCount);
        Assert.Equal(0, statistics.ForumCount);
        Assert.Equal(0, statistics.DiscussionCount);
        Assert.Equal(0, statistics.PostCount);
    }
}
