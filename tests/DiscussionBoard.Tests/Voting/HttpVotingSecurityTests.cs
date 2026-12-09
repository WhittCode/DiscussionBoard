
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using DiscussionBoard.Data;
using DiscussionBoard.Models;
using DiscussionBoard.Tests.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace DiscussionBoard.Tests.Voting;

/// <summary>
/// Verifies voting functionality and security through HTTP requests.
/// </summary>
public sealed class HttpVotingSecurityTests
{
    /// <summary>
    /// Creates two users, two discussions, and a post in each discussion.
    /// </summary>
    private static async Task<(int threadId, int postId, int otherPostId)>
        SeedAsync(AuthenticationWebTestFactory factory)
    {
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        // Create two users to test voter identity.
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

        var forum = new Forum
        {
            Name = "HTTP voting test forum"
        };

        // Create the first discussion.
        var thread = new DiscussionThread
        {
            Forum = forum,
            ApplicationUserId = "voter-one",
            Title = "First discussion",
            Content = "First discussion content"
        };

        // Create a second discussion to test invalid post targets.
        var otherThread = new DiscussionThread
        {
            Forum = forum,
            ApplicationUserId = "voter-two",
            Title = "Second discussion",
            Content = "Second discussion content"
        };

        var post = new Post
        {
            DiscussionThread = thread,
            ApplicationUserId = "voter-one",
            Title = "First post",
            Content = "First post content"
        };

        var otherPost = new Post
        {
            DiscussionThread = otherThread,
            ApplicationUserId = "voter-two",
            Title = "Second post",
            Content = "Second post content"
        };

        db.Posts.AddRange(post, otherPost);

        await db.SaveChangesAsync();

        return (thread.Id, post.Id, otherPost.Id);
    }

    /// <summary>
    /// Retrieves a valid antiforgery token from a Razor Page.
    /// </summary>
    private static async Task<string> TokenAsync(
        HttpClient client,
        string path)
    {
        using var response = await client.GetAsync(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var html = await response.Content.ReadAsStringAsync();

        // Locate the hidden antiforgery token in the HTML.
        var match = Regex.Match(
            html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"",
            RegexOptions.IgnoreCase);

        // Handle either ordering of the HTML attributes.
        if (!match.Success)
        {
            match = Regex.Match(
                html,
                "value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"",
                RegexOptions.IgnoreCase);
        }

        Assert.True(
            match.Success,
            $"Antiforgery token not found in {path}");

        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    /// <summary>
    /// Submits a POST request containing a valid antiforgery token.
    /// </summary>
    private static async Task<HttpResponseMessage> PostAsync(
        HttpClient client,
        string path,
        string token,
        params (string key, string value)[] fields)
    {
        var values = new List<KeyValuePair<string, string>>
        {
            new("__RequestVerificationToken", token)
        };

        values.AddRange(
            fields.Select(x =>
                new KeyValuePair<string, string>(x.key, x.value)));

        using var content = new FormUrlEncodedContent(values);

        return await client.PostAsync(path, content);
    }

    /// <summary>
    /// Confirms that no votes were saved in the database.
    /// </summary>
    private static async Task AssertNoVotesAsync(
        AuthenticationWebTestFactory factory)
    {
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        Assert.Empty(await db.Votes.ToListAsync());
    }

    /// <summary>
    /// Verifies that authenticated users can vote on discussions.
    /// </summary>
    [Fact]
    public async Task AuthenticatedUserCanVoteOnDiscussion()
    {
        using var factory =
            new AuthenticationWebTestFactory(enableTestUser: true);

        await factory.InitializeDatabaseAsync();

        var (threadId, _, _) = await SeedAsync(factory);

        using var client =
            factory.AuthenticatedClient("voter-one");

        var path = $"/Discussion/{threadId}";
        var token = await TokenAsync(client, path);

        using var response = await PostAsync(
            client,
            path + "?handler=VoteDiscussion",
            token,
            ("value", "1"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        // Confirm the correct vote was saved.
        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var vote = await db.Votes.SingleAsync();

        Assert.Equal("voter-one", vote.ApplicationUserId);
        Assert.Equal(threadId, vote.DiscussionThreadId);
        Assert.Equal(1, vote.Value);
        Assert.Null(vote.PostId);
    }

    /// <summary>
    /// Verifies that authenticated users can vote on posts.
    /// </summary>
    [Fact]
    public async Task AuthenticatedUserCanVoteOnPost()
    {
        using var factory =
            new AuthenticationWebTestFactory(enableTestUser: true);

        await factory.InitializeDatabaseAsync();

        var (threadId, postId, _) = await SeedAsync(factory);

        using var client =
            factory.AuthenticatedClient("voter-one");

        var path = $"/Discussion/{threadId}";
        var token = await TokenAsync(client, path);

        using var response = await PostAsync(
            client,
            path + "?handler=VotePost",
            token,
            ("postId", postId.ToString()),
            ("value", "-1"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var vote = await db.Votes.SingleAsync();

        Assert.Equal("voter-one", vote.ApplicationUserId);
        Assert.Equal(postId, vote.PostId);
        Assert.Equal(-1, vote.Value);
        Assert.Null(vote.DiscussionThreadId);
    }

    /// <summary>
    /// Verifies that anonymous requests cannot create votes.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnonymousUserCannotVote(bool post)
    {
        using var factory =
            new AuthenticationWebTestFactory(enableTestUser: true);

        await factory.InitializeDatabaseAsync();

        var (threadId, postId, _) = await SeedAsync(factory);

        using var client = factory.Client();

        var handler = post ? "VotePost" : "VoteDiscussion";

        var path = $"/Discussion/{threadId}?handler={handler}";

        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["postId"] = postId.ToString(),
                ["value"] = "1"
            });

        using var response = await client.PostAsync(path, content);

        // Authorization or antiforgery protection must reject the request.
        Assert.True(
            response.StatusCode is
                HttpStatusCode.BadRequest or
                HttpStatusCode.Unauthorized or
                HttpStatusCode.Forbidden or
                HttpStatusCode.Redirect);

        await AssertNoVotesAsync(factory);
    }

    /// <summary>
    /// Verifies that authenticated requests still require antiforgery tokens.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MissingAntiforgeryTokenIsRejected(bool post)
    {
        using var factory =
            new AuthenticationWebTestFactory(enableTestUser: true);

        await factory.InitializeDatabaseAsync();

        var (threadId, postId, _) = await SeedAsync(factory);

        using var client =
            factory.AuthenticatedClient("voter-one");

        var handler = post ? "VotePost" : "VoteDiscussion";

        var path = $"/Discussion/{threadId}?handler={handler}";

        // Deliberately omit the antiforgery token.
        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["postId"] = postId.ToString(),
                ["value"] = "1"
            });

        using var response = await client.PostAsync(path, content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await AssertNoVotesAsync(factory);
    }

    /// <summary>
    /// Verifies that submitted user IDs cannot override voter identity.
    /// </summary>
    [Fact]
    public async Task SubmittedUserIdCannotOverrideAuthenticatedUser()
    {
        using var factory =
            new AuthenticationWebTestFactory(enableTestUser: true);

        await factory.InitializeDatabaseAsync();

        var (threadId, _, _) = await SeedAsync(factory);

        using var client =
            factory.AuthenticatedClient("voter-one");

        var path = $"/Discussion/{threadId}";
        var token = await TokenAsync(client, path);

        // Attempt to submit a vote using another user's ID.
        using var response = await PostAsync(
            client,
            path + "?handler=VoteDiscussion",
            token,
            ("value", "1"),
            ("userId", "voter-two"),
            ("ApplicationUserId", "voter-two"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using var scope = factory.Services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var vote = await db.Votes.SingleAsync();

        // The vote must belong to the authenticated user.
        Assert.Equal("voter-one", vote.ApplicationUserId);
        Assert.NotEqual("voter-two", vote.ApplicationUserId);
    }

    /// <summary>
    /// Verifies that invalid voting values are rejected.
    /// </summary>
    [Theory]
    [InlineData("0")]
    [InlineData("2")]
    [InlineData("-2")]
    [InlineData("invalid")]
    public async Task InvalidVoteValueIsRejected(string value)
    {
        using var factory =
            new AuthenticationWebTestFactory(enableTestUser: true);

        await factory.InitializeDatabaseAsync();

        var (threadId, _, _) = await SeedAsync(factory);

        using var client =
            factory.AuthenticatedClient("voter-one");

        var path = $"/Discussion/{threadId}";
        var token = await TokenAsync(client, path);

        using var response = await PostAsync(
            client,
            path + "?handler=VoteDiscussion",
            token,
            ("value", value));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        await AssertNoVotesAsync(factory);
    }

    /// <summary>
    /// Verifies that users cannot vote on a post through
    /// an unrelated discussion.
    /// </summary>
    [Fact]
    public async Task PostFromAnotherDiscussionIsRejected()
    {
        using var factory =
            new AuthenticationWebTestFactory(enableTestUser: true);

        await factory.InitializeDatabaseAsync();

        var (threadId, _, otherPostId) = await SeedAsync(factory);

        using var client =
            factory.AuthenticatedClient("voter-one");

        var path = $"/Discussion/{threadId}";
        var token = await TokenAsync(client, path);

        // Submit a post ID belonging to a different discussion.
        using var response = await PostAsync(
            client,
            path + "?handler=VotePost",
            token,
            ("postId", otherPostId.ToString()),
            ("value", "1"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        await AssertNoVotesAsync(factory);
    }

    /// <summary>
    /// Verifies that nonexistent discussions cannot receive votes.
    /// </summary>
    [Fact]
    public async Task NonexistentDiscussionIsRejected()
    {
        using var factory =
            new AuthenticationWebTestFactory(enableTestUser: true);

        await factory.InitializeDatabaseAsync();

        var (threadId, _, _) = await SeedAsync(factory);

        using var client =
            factory.AuthenticatedClient("voter-one");

        // Obtain a valid token from an existing discussion.
        var token = await TokenAsync(
            client,
            $"/Discussion/{threadId}");

        using var response = await PostAsync(
            client,
            "/Discussion/999999?handler=VoteDiscussion",
            token,
            ("value", "1"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        await AssertNoVotesAsync(factory);
    }

        /// <summary>
    /// Verifies that removing a vote from a nonexistent
    /// discussion returns NotFound.
    /// </summary>
    [Fact]
    public async Task RemoveVoteFromNonexistentDiscussionIsRejected()
    {
        using var factory =
            new AuthenticationWebTestFactory(enableTestUser: true);

        await factory.InitializeDatabaseAsync();

        var (threadId, _, _) = await SeedAsync(factory);

        using var client =
            factory.AuthenticatedClient("voter-one");

        var token = await TokenAsync(
            client,
            $"/Discussion/{threadId}");

        using var response = await PostAsync(
            client,
            "/Discussion/999999?handler=RemoveDiscussionVote",
            token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        await AssertNoVotesAsync(factory);
    }

    /// <summary>
    /// Verifies that posts in deleted discussions cannot
    /// receive votes.
    /// </summary>
    [Fact]
    public async Task PostInDeletedDiscussionCannotReceiveVote()
    {
        using var factory =
            new AuthenticationWebTestFactory(enableTestUser: true);

        await factory.InitializeDatabaseAsync();

        var (threadId, postId, _) = await SeedAsync(factory);

        using var client =
            factory.AuthenticatedClient("voter-one");

        var path = $"/Discussion/{threadId}";
        var token = await TokenAsync(client, path);

        // Soft-delete the discussion.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var thread = await db.DiscussionThreads
                .SingleAsync(t => t.Id == threadId);

            thread.IsDeleted = true;

            await db.SaveChangesAsync();
        }

        using var response = await PostAsync(
            client,
            path + "?handler=VotePost",
            token,
            ("postId", postId.ToString()),
            ("value", "1"));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

        await AssertNoVotesAsync(factory);
    }

    /// <summary>
    /// Verifies that users cannot remove another user's vote
    /// by submitting a different user ID.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UserCannotRemoveAnotherUsersVote(bool post)
    {
        using var factory =
            new AuthenticationWebTestFactory(enableTestUser: true);

        await factory.InitializeDatabaseAsync();

        var (threadId, postId, _) = await SeedAsync(factory);

        // Create a vote belonging to the second user.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            db.Votes.Add(new Vote
            {
                ApplicationUserId = "voter-two",
                DiscussionThreadId = post ? null : threadId,
                PostId = post ? postId : null,
                Value = 1
            });

            await db.SaveChangesAsync();
        }

        using var client =
            factory.AuthenticatedClient("voter-one");

        var path = $"/Discussion/{threadId}";
        var token = await TokenAsync(client, path);

        var handler = post
            ? "RemovePostVote"
            : "RemoveDiscussionVote";

        using var response = await PostAsync(
            client,
            path + $"?handler={handler}",
            token,
            ("postId", postId.ToString()),
            ("userId", "voter-two"),
            ("ApplicationUserId", "voter-two"));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        // Confirm that the other user's vote still exists.
        using var verificationScope =
            factory.Services.CreateScope();

        var verificationDb = verificationScope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var vote = await verificationDb.Votes.SingleAsync();

        Assert.Equal("voter-two", vote.ApplicationUserId);
        Assert.Equal(1, vote.Value);
    }

    /// <summary>
    /// Verifies that removing votes requires an antiforgery token.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RemoveVoteWithoutAntiforgeryTokenIsRejected(
        bool post)
    {
        using var factory =
            new AuthenticationWebTestFactory(enableTestUser: true);

        await factory.InitializeDatabaseAsync();

        var (threadId, postId, _) = await SeedAsync(factory);

        // Create an existing vote.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            db.Votes.Add(new Vote
            {
                ApplicationUserId = "voter-one",
                DiscussionThreadId = post ? null : threadId,
                PostId = post ? postId : null,
                Value = 1
            });

            await db.SaveChangesAsync();
        }

        using var client =
            factory.AuthenticatedClient("voter-one");

        var handler = post
            ? "RemovePostVote"
            : "RemoveDiscussionVote";

        var path =
            $"/Discussion/{threadId}?handler={handler}";

        // Deliberately omit the antiforgery token.
        using var content = new FormUrlEncodedContent(
            new Dictionary<string, string>
            {
                ["postId"] = postId.ToString()
            });

        using var response =
            await client.PostAsync(path, content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        // Verify that the existing vote was not removed.
        using var verificationScope =
            factory.Services.CreateScope();

        var verificationDb = verificationScope.ServiceProvider
            .GetRequiredService<ApplicationDbContext>();

        var vote = await verificationDb.Votes.SingleAsync();

        Assert.Equal("voter-one", vote.ApplicationUserId);
        Assert.Equal(1, vote.Value);
    }
}
