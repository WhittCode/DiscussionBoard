using System;
using System.Linq;
using System.Threading.Tasks;
using DiscussionBoard.Data;
using DiscussionBoard.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DiscussionBoard.Services;

// ==========================================
// FINAL PROJECT FEATURE C:
// DISCUSSION AND POST VOTING
// Difficulty: Medium
// ==========================================
/// <summary>
/// Provides operations for voting on discussions and posts.
/// </summary>
public interface IVoteService
{
    /// <summary>
    /// Retrieves vote totals and the current user's discussion vote.
    /// </summary>
    Task<VoteSummary> GetDiscussionSummaryAsync(
        int threadId, string? userId);

    /// <summary>
    /// Retrieves vote totals and the current user's post vote.
    /// </summary>
    Task<VoteSummary> GetPostSummaryAsync(
        int postId, string? userId);

    /// <summary>
    /// Creates or updates a user's discussion vote.
    /// </summary>
    Task SetDiscussionVoteAsync(
        int threadId, string userId, int value);

    /// <summary>
    /// Creates or updates a user's post vote.
    /// </summary>
    Task SetPostVoteAsync(
        int postId, string userId, int value);

    /// <summary>
    /// Removes the user's existing discussion vote.
    /// </summary>
    Task RemoveDiscussionVoteAsync(
        int threadId, string userId);

    /// <summary>
    /// Removes the user's existing post vote.
    /// </summary>
    Task RemovePostVoteAsync(
        int postId, string userId);
}

/// <summary>
/// Contains vote totals and the current user's vote.
/// </summary>
/// <param name="Upvotes">Total positive votes.</param>
/// <param name="Downvotes">Total negative votes.</param>
/// <param name="Score">Upvotes minus downvotes.</param>
/// <param name="CurrentUserVote">
/// The current user's vote, or null when no vote exists.
/// </param>
public sealed record VoteSummary(
    int Upvotes,
    int Downvotes,
    int Score,
    int? CurrentUserVote);

/// <summary>
/// Implements secure voting operations using Entity Framework Core.
/// </summary>
public class VoteService : IVoteService
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<VoteService>? _logger;

    /// <summary>
    /// Initializes the voting service and optional structured logger.
    /// </summary>
    /// <param name="context">Application database context.</param>
    /// <param name="logger">Logger for voting operations.</param>
    public VoteService(
        ApplicationDbContext context,
        ILogger<VoteService>? logger = null)
    {
        _context = context;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<VoteSummary> GetDiscussionSummaryAsync(
        int threadId, string? userId)
    {
        return await GetSummaryAsync(threadId, null, userId);
    }

    /// <inheritdoc />
    public async Task<VoteSummary> GetPostSummaryAsync(
        int postId, string? userId)
    {
        return await GetSummaryAsync(null, postId, userId);
    }

    /// <inheritdoc />
    public async Task SetDiscussionVoteAsync(
        int threadId, string userId, int value)
    {
        await SetVoteAsync(threadId, null, userId, value);
    }

    /// <inheritdoc />
    public async Task SetPostVoteAsync(
        int postId, string userId, int value)
    {
        await SetVoteAsync(null, postId, userId, value);
    }

    /// <inheritdoc />
    public async Task RemoveDiscussionVoteAsync(
        int threadId, string userId)
    {
        await RemoveVoteAsync(threadId, null, userId);
    }

    /// <inheritdoc />
    public async Task RemovePostVoteAsync(
        int postId, string userId)
    {
        await RemoveVoteAsync(null, postId, userId);
    }

    /// <summary>
    /// Calculates vote totals using database queries.
    /// </summary>
    private async Task<VoteSummary> GetSummaryAsync(
        int? threadId, int? postId, string? userId)
    {
        var votes = _context.Votes.AsNoTracking();

        if (threadId.HasValue)
        {
            votes = votes.Where(
                v => v.DiscussionThreadId == threadId);
        }
        else if (postId.HasValue)
        {
            votes = votes.Where(v => v.PostId == postId);
        }
        else
        {
            throw new ArgumentException(
                "A discussion or post ID is required.");
        }

        var upvotes = await votes.CountAsync(v => v.Value == 1);
        var downvotes = await votes.CountAsync(v => v.Value == -1);

        int? currentUserVote = null;

        if (!string.IsNullOrWhiteSpace(userId))
        {
            currentUserVote = await votes
                .Where(v => v.ApplicationUserId == userId)
                .Select(v => (int?)v.Value)
                .FirstOrDefaultAsync();
        }

        return new VoteSummary(
            upvotes,
            downvotes,
            upvotes - downvotes,
            currentUserVote);
    }

    /// <summary>
    /// Creates or updates a vote after validating the user,
    /// vote value, and voting target.
    /// </summary>
    private async Task SetVoteAsync(
        int? threadId,
        int? postId,
        string userId,
        int value)
    {
        ValidateVote(userId, value);

        await ValidateTargetAsync(threadId, postId);

        var existingVote = await _context.Votes
            .FirstOrDefaultAsync(v =>
                v.ApplicationUserId == userId &&
                v.DiscussionThreadId == threadId &&
                v.PostId == postId);

        bool isNewVote = existingVote == null;

        if (existingVote == null)
        {
            _context.Votes.Add(new Vote
            {
                ApplicationUserId = userId,
                DiscussionThreadId = threadId,
                PostId = postId,
                Value = value
            });
        }
        else
        {
            existingVote.Value = value;
            existingVote.CreatedAt = DateTimeOffset.UtcNow;
        }

        await _context.SaveChangesAsync();

        // Record successful operations without logging
        // passwords, email addresses, or discussion content.
        _logger?.LogInformation(
            "Vote saved successfully. Operation: {Operation}, " +
            "ThreadId: {ThreadId}, PostId: {PostId}, " +
            "UserId: {UserId}, Value: {Value}",
            isNewVote ? "Created" : "Updated",
            threadId,
            postId,
            userId,
            value);
    }

    /// <summary>
    /// Removes only the specified user's vote from a valid target.
    /// </summary>
    private async Task RemoveVoteAsync(
        int? threadId, int? postId, string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            _logger?.LogWarning(
                "Vote removal rejected: missing user ID");

            throw new ArgumentException(
                "A valid user ID is required.");
        }

        await ValidateTargetAsync(threadId, postId);

        var existingVote = await _context.Votes
            .FirstOrDefaultAsync(v =>
                v.ApplicationUserId == userId &&
                v.DiscussionThreadId == threadId &&
                v.PostId == postId);

        if (existingVote != null)
        {
            _context.Votes.Remove(existingVote);

            await _context.SaveChangesAsync();

            _logger?.LogInformation(
                "Vote removed successfully. " +
                "ThreadId: {ThreadId}, PostId: {PostId}, " +
                "UserId: {UserId}",
                threadId,
                postId,
                userId);
        }
    }

    /// <summary>
    /// Ensures that the voting target exists and is not deleted.
    /// Posts must also belong to a non-deleted discussion.
    /// </summary>
    private async Task ValidateTargetAsync(
        int? threadId, int? postId)
    {
        if (threadId.HasValue == postId.HasValue)
        {
            _logger?.LogWarning(
                "Vote rejected: invalid target combination. " +
                "ThreadId: {ThreadId}, PostId: {PostId}",
                threadId,
                postId);

            throw new ArgumentException(
                "A vote must target exactly one discussion or post.");
        }

        if (threadId.HasValue)
        {
            var exists = await _context.DiscussionThreads
                .AnyAsync(t =>
                    t.Id == threadId.Value &&
                    !t.IsDeleted);

            if (!exists)
            {
                _logger?.LogWarning(
                    "Vote rejected: discussion unavailable. " +
                    "ThreadId: {ThreadId}",
                    threadId);

                throw new InvalidOperationException(
                    "The discussion could not be found.");
            }
        }
        else
        {
            var exists = await _context.Posts
                .AnyAsync(p =>
                    p.Id == postId!.Value &&
                    !p.IsDeleted &&
                    p.DiscussionThread != null &&
                    !p.DiscussionThread.IsDeleted);

            if (!exists)
            {
                _logger?.LogWarning(
                    "Vote rejected: post or parent discussion " +
                    "unavailable. PostId: {PostId}",
                    postId);

                throw new InvalidOperationException(
                    "The post could not be found.");
            }
        }
    }

    /// <summary>
    /// Validates the user ID and permitted voting values.
    /// </summary>
    private void ValidateVote(string userId, int value)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            _logger?.LogWarning(
                "Vote rejected: missing user ID");

            throw new ArgumentException(
                "A valid user ID is required.");
        }

        if (value != 1 && value != -1)
        {
            _logger?.LogWarning(
                "Vote rejected: invalid value {Value}",
                value);

            throw new ArgumentOutOfRangeException(
                nameof(value),
                "A vote must be either 1 or -1.");
        }
    }
}
