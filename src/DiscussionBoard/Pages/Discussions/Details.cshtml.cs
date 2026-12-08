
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

namespace DiscussionBoard.Pages.Discussions;

/// <summary>
/// Handles displaying discussions, submitting replies,
/// and voting on discussions and posts.
/// </summary>
public class DetailsModel : PageModel
{
    // Services used to retrieve discussions, posts, and votes.
    private readonly IDiscussionThreadService _threadService;
    private readonly IPostService _postService;
    private readonly IVoteService _voteService;

    /// <summary>
    /// Receives the required services through dependency injection.
    /// </summary>
    public DetailsModel(
        IDiscussionThreadService threadService,
        IPostService postService,
        IVoteService voteService)
    {
        _threadService = threadService;
        _postService = postService;
        _voteService = voteService;
    }

    // The discussion currently being displayed.
    public DiscussionThread Thread { get; set; } = null!;

    // Contains the discussion's replies organized into a tree.
    public List<PostTreeBuilder.Node> PostTree { get; set; } = new();

    // Stores the discussion's voting totals and current user's vote.
    public VoteSummary DiscussionVoteSummary { get; set; } =
        new(0, 0, 0, null);

    // Stores each post's voting information using its post ID as the key.
    public Dictionary<int, VoteSummary> PostVoteSummaries { get; set; } = new();

    // Holds information submitted through the reply form.
    [BindProperty]
    public ReplyInputModel Input { get; set; } = new();

    /// <summary>
    /// Represents the information submitted when a user creates a reply.
    /// </summary>
    public class ReplyInputModel
    {
        // Identifies the post being replied to, if applicable.
        public int? ParentPostId { get; set; }

        // Requires reply content between 1 and 10,000 characters.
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
        // Start with an empty dictionary each time the page is loaded.
        PostVoteSummaries = new Dictionary<int, VoteSummary>();

        // Retrieve the vote totals and current user's vote for each post.
        foreach (var post in posts)
        {
            PostVoteSummaries[post.Id] =
                await _voteService.GetPostSummaryAsync(post.Id, userId);
        }
    }

    /// <summary>
    /// Loads the discussion, its replies, and all voting information.
    /// </summary>
    public async Task<IActionResult> OnGetAsync(int threadId)
    {
        // Retrieve the requested discussion.
        var thread = await _threadService.GetAsync(threadId);

        if (thread == null)
            return NotFound();

        Thread = thread;

        // Retrieve all posts belonging to this discussion.
        var posts = await _postService.GetForThreadAsync(threadId);

        // Organize the posts into their nested reply structure.
        PostTree = PostTreeBuilder.Build(posts);

        // Identify the currently signed-in user.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        // Load the discussion's vote totals.
        DiscussionVoteSummary =
            await _voteService.GetDiscussionSummaryAsync(threadId, userId);

        // Load voting information for every post.
        await LoadPostVoteSummariesAsync(posts, userId);

        return Page();
    }

    /// <summary>
    /// Validates and saves a reply to the current discussion.
    /// </summary>
    public async Task<IActionResult> OnPostReplyAsync(int threadId)
    {
        // Only authenticated users can submit replies.
        if (User.Identity?.IsAuthenticated != true)
            return Challenge();

        var thread = await _threadService.GetAsync(threadId);

        if (thread == null)
            return NotFound();

        var posts = await _postService.GetForThreadAsync(threadId);

        // Make sure a parent post belongs to this discussion.
        if (Input.ParentPostId.HasValue)
        {
            if (!posts.Any(p => p.Id == Input.ParentPostId.Value))
            {
                ModelState.AddModelError(
                    string.Empty,
                    "The parent post does not belong to this discussion thread.");
            }
        }

        // If validation fails, reload the information needed by the page.
        if (!ModelState.IsValid)
        {
            Thread = thread;
            PostTree = PostTreeBuilder.Build(posts);

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            DiscussionVoteSummary =
                await _voteService.GetDiscussionSummaryAsync(threadId, userId);

            await LoadPostVoteSummariesAsync(posts, userId);

            return Page();
        }

        // Get the user ID from the authenticated user's claims.
        var replyUserId =
            User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(replyUserId))
            return Challenge();

        // Create the new reply.
        var post = new Post
        {
            Title = "Reply",
            Content = Input.Content,
            DiscussionThreadId = threadId,
            ParentPostId = Input.ParentPostId,
            ApplicationUserId = replyUserId,
            CreatedAt = DateTimeOffset.UtcNow
        };

        // Save the reply through the post service.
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
        if (User.Identity?.IsAuthenticated != true)
            return Challenge();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
            return Challenge();

        // Only allow 1 (upvote) or -1 (downvote).
        if (value != 1 && value != -1)
            return BadRequest();

        try
        {
            await _voteService.SetDiscussionVoteAsync(
                threadId,
                userId,
                value);
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }

        return RedirectToPage(
            "/Discussions/Details",
            new { threadId });
    }

    /// <summary>
    /// Removes the current user's vote from the discussion.
    /// </summary>
    public async Task<IActionResult> OnPostRemoveDiscussionVoteAsync(
        int threadId)
    {
        if (User.Identity?.IsAuthenticated != true)
            return Challenge();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
            return Challenge();

        await _voteService.RemoveDiscussionVoteAsync(threadId, userId);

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
        if (User.Identity?.IsAuthenticated != true)
            return Challenge();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
            return Challenge();

        // Reject any value other than an upvote or downvote.
        if (value != 1 && value != -1)
            return BadRequest();

        // Make sure the post belongs to the discussion in the URL.
        var posts = await _postService.GetForThreadAsync(threadId);

        if (!posts.Any(p => p.Id == postId))
            return NotFound();

        try
        {
            // Save the vote using the authenticated user's ID.
            await _voteService.SetPostVoteAsync(
                postId,
                userId,
                value);
        }
        catch (InvalidOperationException)
        {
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
        if (User.Identity?.IsAuthenticated != true)
            return Challenge();

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userId))
            return Challenge();

        // Make sure the post belongs to the discussion in the URL.
        var posts = await _postService.GetForThreadAsync(threadId);

        if (!posts.Any(p => p.Id == postId))
            return NotFound();

        // Remove only this user's vote for the selected post.
        await _voteService.RemovePostVoteAsync(postId, userId);

        return RedirectToPage(
            "/Discussions/Details",
            new { threadId });
    }
}

