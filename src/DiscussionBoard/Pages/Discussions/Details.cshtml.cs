using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using DiscussionBoard.Models;
using DiscussionBoard.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;

namespace DiscussionBoard.Pages.Discussions;

// ==========================================
// FINAL PROJECT FEATURE C:
// VOTING PROPERTIES
// ==========================================

/// <summary>
/// Handles displaying discussions, submitting replies,
/// and voting on discussions and posts.
/// </summary>
public class DetailsModel : PageModel
{
    private readonly IDiscussionThreadService _threadService;
    private readonly IPostService _postService;
    private readonly IVoteService _voteService;
    private readonly ILogger<DetailsModel>? _logger;

    /// <summary>
    /// Receives the required services through dependency injection.
    /// </summary>
    public DetailsModel(
        IDiscussionThreadService threadService,
        IPostService postService,
        IVoteService voteService,
        ILogger<DetailsModel>? logger = null)
    {
        _threadService = threadService;
        _postService = postService;
        _voteService = voteService;
        _logger = logger;
    }

    /// <summary>
    /// Gets or sets the discussion currently being displayed.
    /// </summary>
    public DiscussionThread Thread { get; set; } = null!;

    /// <summary>
    /// Contains the discussion's nested replies.
    /// </summary>
    public List<PostTreeBuilder.Node> PostTree { get; set; } = new();

    /// <summary>
    /// Contains the discussion's voting totals and current user's vote.
    /// </summary>
    public VoteSummary DiscussionVoteSummary { get; set; } =
        new(0, 0, 0, null);

    /// <summary>
    /// Contains voting information for each post.
    /// </summary>
    public Dictionary<int, VoteSummary> PostVoteSummaries { get; set; } =
        new();

    /// <summary>
    /// Contains information submitted through the reply form.
    /// </summary>
    [BindProperty]
    public ReplyInputModel Input { get; set; } = new();

    /// <summary>
    /// Represents information submitted when creating a reply.
    /// </summary>
    public class ReplyInputModel
    {
        /// <summary>
        /// Identifies the parent post, if applicable.
        /// </summary>
        public int? ParentPostId { get; set; }

        /// <summary>
        /// Contains the reply content.
        /// </summary>
        [Required, StringLength(10000, MinimumLength = 1)]
        public string Content { get; set; } = string.Empty;
    }


    /// <summary>
    /// Loads voting summaries for every post in the discussion.
    /// </summary>
    private async Task LoadPostVoteSummariesAsync(
        IEnumerable<Post> posts,
        string? userId)
    {
        PostVoteSummaries = new Dictionary<int, VoteSummary>();

        foreach (var post in posts)
        {
            PostVoteSummaries[post.Id] =
                await _voteService.GetPostSummaryAsync(
                    post.Id, userId);
        }
    }

    /// <summary>
    /// Loads the discussion, replies, and voting information.
    /// </summary>
    public async Task<IActionResult> OnGetAsync(int threadId)
    {
        var thread = await _threadService.GetAsync(threadId);

        if (thread == null)
            return NotFound();

        Thread = thread;

        var posts = await _postService.GetForThreadAsync(threadId);

        PostTree = PostTreeBuilder.Build(posts);

        var userId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        DiscussionVoteSummary =
            await _voteService.GetDiscussionSummaryAsync(
                threadId, userId);

        await LoadPostVoteSummariesAsync(posts, userId);

        return Page();
    }

    /// <summary>
    /// Validates and saves a reply to the current discussion.
    /// </summary>
    public async Task<IActionResult> OnPostReplyAsync(int threadId)
    {
        if (User.Identity?.IsAuthenticated != true)
            return Challenge();

        var thread = await _threadService.GetAsync(threadId);

        if (thread == null)
            return NotFound();

        var posts = await _postService.GetForThreadAsync(threadId);

        // Ensure the parent post belongs to this discussion.
        if (Input.ParentPostId.HasValue)
        {
            if (!posts.Any(p => p.Id == Input.ParentPostId.Value))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "The parent post does not belong to this discussion thread.");
            }
        }

        // Reload the page when reply validation fails.
        if (!ModelState.IsValid)
        {
            Thread = thread;
            PostTree = PostTreeBuilder.Build(posts);

            var userId = User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            DiscussionVoteSummary =
                await _voteService.GetDiscussionSummaryAsync(
                    threadId, userId);

            await LoadPostVoteSummariesAsync(posts, userId);

            return Page();
        }

        var replyUserId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(replyUserId))
            return Challenge();

        var post = new Post
        {
            Title = "Reply",
            Content = Input.Content,
            DiscussionThreadId = threadId,
            ParentPostId = Input.ParentPostId,
            ApplicationUserId = replyUserId,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await _postService.AddAsync(post);

        return RedirectToPage(
            "/Discussions/Details",
            new { threadId });
    }

    /// <summary>
    /// Saves an upvote or downvote for the current discussion.
    /// </summary>
    public async Task<IActionResult> OnPostVoteDiscussionAsync(
        int threadId,
        int value)
    {
        var userId = GetAuthenticatedUserId();

        if (userId == null)
        {
            LogVoteDenied(
                "VoteDiscussion",
                "Authentication required",
                threadId);

            return Challenge();
        }

        // Only allow valid voting values.
        if (value != 1 && value != -1)
        {
            LogVoteDenied(
                "VoteDiscussion",
                "Invalid vote value",
                threadId);

            return BadRequest();
        }

        try
        {
            await _voteService.SetDiscussionVoteAsync(
                threadId,
                userId,
                value);
        }
        catch (InvalidOperationException)
        {
            LogVoteDenied(
                "VoteDiscussion",
                "Discussion unavailable",
                threadId);

            return NotFound();
        }

        return RedirectToPage(
            "/Discussions/Details",
            new { threadId });
    }

    /// <summary>
    /// Removes the current user's vote from a discussion.
    /// </summary>
    public async Task<IActionResult> OnPostRemoveDiscussionVoteAsync(
        int threadId)
    {
        var userId = GetAuthenticatedUserId();

        if (userId == null)
        {
            LogVoteDenied(
                "RemoveDiscussionVote",
                "Authentication required",
                threadId);

            return Challenge();
        }

        try
        {
            await _voteService.RemoveDiscussionVoteAsync(
                threadId,
                userId);
        }
        catch (InvalidOperationException)
        {
            LogVoteDenied(
                "RemoveDiscussionVote",
                "Discussion unavailable",
                threadId);

            return NotFound();
        }

        return RedirectToPage(
            "/Discussions/Details",
            new { threadId });
    }

    /// <summary>
    /// Saves an upvote or downvote for an individual post.
    /// </summary>
    public async Task<IActionResult> OnPostVotePostAsync(
        int threadId,
        int postId,
        int value)
    {
        var userId = GetAuthenticatedUserId();

        if (userId == null)
        {
            LogVoteDenied(
                "VotePost",
                "Authentication required",
                threadId,
                postId);

            return Challenge();
        }

        if (value != 1 && value != -1)
        {
            LogVoteDenied(
                "VotePost",
                "Invalid vote value",
                threadId,
                postId);

            return BadRequest();
        }

        // Ensure the discussion exists and is not deleted.
        var thread = await _threadService.GetAsync(threadId);

        if (thread == null)
        {
            LogVoteDenied(
                "VotePost",
                "Discussion unavailable",
                threadId,
                postId);

            return NotFound();
        }

        // Prevent voting on posts belonging to another discussion.
        var posts = await _postService.GetForThreadAsync(threadId);

        if (!posts.Any(p => p.Id == postId))
        {
            LogVoteDenied(
                "VotePost",
                "Post unavailable or belongs to another discussion",
                threadId,
                postId);

            return NotFound();
        }

        try
        {
            await _voteService.SetPostVoteAsync(
                postId,
                userId,
                value);
        }
        catch (InvalidOperationException)
        {
            LogVoteDenied(
                "VotePost",
                "Post unavailable",
                threadId,
                postId);

            return NotFound();
        }

        return RedirectToPage(
            "/Discussions/Details",
            new { threadId });
    }

    /// <summary>
    /// Removes the current user's vote from an individual post.
    /// </summary>
    public async Task<IActionResult> OnPostRemovePostVoteAsync(
        int threadId,
        int postId)
    {
        var userId = GetAuthenticatedUserId();

        if (userId == null)
        {
            LogVoteDenied(
                "RemovePostVote",
                "Authentication required",
                threadId,
                postId);

            return Challenge();
        }

        var thread = await _threadService.GetAsync(threadId);

        if (thread == null)
        {
            LogVoteDenied(
                "RemovePostVote",
                "Discussion unavailable",
                threadId,
                postId);

            return NotFound();
        }

        // Ensure the post belongs to the requested discussion.
        var posts = await _postService.GetForThreadAsync(threadId);

        if (!posts.Any(p => p.Id == postId))
        {
            LogVoteDenied(
                "RemovePostVote",
                "Post unavailable or belongs to another discussion",
                threadId,
                postId);

            return NotFound();
        }

        try
        {
            await _voteService.RemovePostVoteAsync(
                postId,
                userId);
        }
        catch (InvalidOperationException)
        {
            LogVoteDenied(
                "RemovePostVote",
                "Post unavailable",
                threadId,
                postId);

            return NotFound();
        }

        return RedirectToPage(
            "/Discussions/Details",
            new { threadId });
    }

    /// <summary>
    /// Retrieves the user ID from authenticated identity claims.
    /// Never trusts a user ID submitted by the browser.
    /// </summary>
    private string? GetAuthenticatedUserId()
    {
        if (User.Identity?.IsAuthenticated != true)
            return null;

        var userId = User.FindFirstValue(
            ClaimTypes.NameIdentifier);

        return string.IsNullOrWhiteSpace(userId)
            ? null
            : userId;
    }

    /// <summary>
    /// Records rejected voting operations without exposing
    /// credentials, email addresses, or discussion content.
    /// </summary>
    private void LogVoteDenied(
        string operation,
        string reason,
        int threadId,
        int? postId = null)
    {
        _logger?.LogWarning(
            "Voting request denied. Operation: {Operation}, " +
            "Reason: {Reason}, ThreadId: {ThreadId}, " +
            "PostId: {PostId}, UserId: {UserId}",
            operation,
            reason,
            threadId,
            postId,
            GetAuthenticatedUserId() ?? "Unknown");
    }
}
