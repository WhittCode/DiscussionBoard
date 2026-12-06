using System.Threading.Tasks;
using DiscussionBoard.Authorization;
using DiscussionBoard.Models;
using DiscussionBoard.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DiscussionBoard.Pages.Forums;

[Authorize(Roles = ApplicationRoles.Admin)]
public class CreateModel : PageModel
{
    private readonly ForumService _forumService;

    public CreateModel(ForumService forumService)
    {
        _forumService = forumService;
    }

    [BindProperty]
    public ForumInput Input { get; set; } = new();

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var forum = new Forum
        {
            Name = Input.Name,
            Description = Input.Description
        };

        await _forumService.AddAsync(forum);

        return RedirectToPage(
            "/Forums/Details",
            new { id = forum.Id });
    }
}
