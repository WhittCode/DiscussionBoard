
using System.Security.Claims;
using DiscussionBoard.Authorization;
using DiscussionBoard.Models;
using DiscussionBoard.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;

namespace DiscussionBoard.Pages;

[Authorize]
public class EditPostModel : PageModel
{
    private readonly IPostService _postService;
    private readonly IApplicationAuthorizationService _authorizationService;
    private readonly ILogger<EditPostModel>? _logger;

    public EditPostModel(
        IPostService postService,
        IApplicationAuthorizationService authorizationService,
        ILogger<EditPostModel>? logger = null)
    {
        _postService = postService;
        _authorizationService = authorizationService;
        _logger = logger;
    }

    [BindProperty]
    public DiscussionEditViewModel Input { get; set; } = new();

    public async Task<IActionResult> OnGetAsync(int threadId, int postId)
    {
        var post = await _postService.GetAsync(postId);

        if (post == null || post.DiscussionThreadId != threadId)
            return NotFound();

        if (!await _authorizationService.CanEditAsync(User, post))
        {
            LogEditDenied(threadId, postId);
            return Forbid();
        }

        Input = new DiscussionEditViewModel
        {
            Title = post.Title,
            Content = post.Content
        };

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(int threadId, int postId)
    {
        var post = await _postService.GetAsync(postId);

        if (post == null || post.DiscussionThreadId != threadId)
            return NotFound();

        if (!await _authorizationService.CanEditAsync(User, post))
        {
            LogEditDenied(threadId, postId);
            return Forbid();
        }

        if (!ModelState.IsValid)
            return Page();

        post.Title = Input.Title;
        post.Content = Input.Content;

        await _postService.UpdateAsync(post);

        return RedirectToPage(
            "/Discussions/Details",
            new { threadId });
    }

    private void LogEditDenied(int threadId, int postId)
    {
        string userId =
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "Unknown";

        _logger?.LogWarning(
            "Post edit denied. UserId: {UserId}, PostId: {PostId}, ThreadId: {ThreadId}",
            userId,
            postId,
            threadId);
    }
}

