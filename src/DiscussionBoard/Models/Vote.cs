using System;
using System.ComponentModel.DataAnnotations;

namespace DiscussionBoard.Models;

/// <summary>
/// Represents an authenticated user's vote on a discussion or post.
/// </summary>
public class Vote
{
    /// <summary>
    /// Gets or sets the vote's primary key.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the ID of the user who cast the vote.
    /// </summary>
    [Required]
    public string ApplicationUserId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the user who cast the vote.
    /// </summary>
    public ApplicationUser? ApplicationUser { get; set; }

    /// <summary>
    /// Gets or sets the discussion ID, if this vote belongs to a discussion.
    /// </summary>
    public int? DiscussionThreadId { get; set; }

    /// <summary>
    /// Gets or sets the discussion being voted on.
    /// </summary>
    public DiscussionThread? DiscussionThread { get; set; }

    /// <summary>
    /// Gets or sets the post ID, if this vote belongs to a post.
    /// </summary>
    public int? PostId { get; set; }

    /// <summary>
    /// Gets or sets the post being voted on.
    /// </summary>
    public Post? Post { get; set; }

    /// <summary>
    /// Gets or sets the vote value: 1 for upvote or -1 for downvote.
    /// </summary>
    [Range(-1, 1)]
    public int Value { get; set; }

    /// <summary>
    /// Gets or sets when the vote was created or last changed.
    /// </summary>
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
