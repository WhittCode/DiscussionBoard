using System.ComponentModel.DataAnnotations;

namespace DiscussionBoard.Models;

public class ForumInput
{
    [Required]
    [StringLength(100, MinimumLength = 3)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(1000, MinimumLength = 1)]
    public string Description { get; set; } = string.Empty;
}
