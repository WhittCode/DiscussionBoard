
using System;
using System.Threading.Tasks;
using DiscussionBoard.Data;
using DiscussionBoard.Models;
using Microsoft.EntityFrameworkCore;

namespace DiscussionBoard.Services;

/// <summary>
/// Provides operations for voting on discussions and posts.
/// </summary>
public interface IVoteService
{
    Task<VoteSummary> GetDiscussionSummaryAsync(int threadId, string? userId);
    Task<VoteSummary> GetPostSummaryAsync(int postId, string? userId);
    Task SetDiscussionVoteAsync(int threadId, string userId, int value);
    Task SetPostVoteAsync(int postId, string userId, int value);
    Task RemoveDiscussionVoteAsync(int threadId, string userId);
    Task RemovePostVoteAsync(int postId, string userId);
}

/// <summary>
/// Contains vote totals and the current user's vote.
/// </summary>
public sealed record VoteSummary(
    int Upvotes,
    int Downvotes,
    int Score,
    int? CurrentUserVote);

/// <summary>
/// Implements voting operations using Entity Framework Core.
/// </summary>
public class VoteService : IVoteService
{
    private readonly ApplicationDbContext _context;

    /// <summary>
    /// Initializes the voting service.
    /// </summary>
    public VoteService(ApplicationDbContext context)
    {
        _context = context;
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

    private async Task<VoteSummary> GetSummaryAsync(
        int? threadId, int? postId, string? userId)
    {
        var votes = _context.Votes.AsNoTracking();

        if (threadId.HasValue)
        {
            votes = votes.Where(v => v.DiscussionThreadId == threadId);
        }
        else if (postId.HasValue)
        {
            votes = votes.Where(v => v.PostId == postId);
        }
        else
        {
            throw new ArgumentException("A discussion or post ID is required.");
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

    private async Task SetVoteAsync(
        int? threadId, int? postId, string userId, int value)
    {
        ValidateVote(userId, value);

        if (threadId.HasValue == postId.HasValue)
        {
            throw new ArgumentException(
                "A vote must target exactly one discussion or post.");
        }

        if (threadId.HasValue)
        {
            var exists = await _context.DiscussionThreads
                .AnyAsync(t => t.Id == threadId.Value && !t.IsDeleted);

            if (!exists)
            {
                throw new InvalidOperationException(
                    "The discussion could not be found.");
            }
        }
        else
        {
            var exists = await _context.Posts
                .AnyAsync(p => p.Id == postId!.Value && !p.IsDeleted);

            if (!exists)
            {
                throw new InvalidOperationException(
                    "The post could not be found.");
            }
        }

        var existingVote = await _context.Votes
            .FirstOrDefaultAsync(v =>
                v.ApplicationUserId == userId &&
                v.DiscussionThreadId == threadId &&
                v.PostId == postId);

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
    }

    private async Task RemoveVoteAsync(
        int? threadId, int? postId, string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("A valid user ID is required.");
        }

        if (threadId.HasValue == postId.HasValue)
        {
            throw new ArgumentException(
                "A vote must target exactly one discussion or post.");
        }

        var existingVote = await _context.Votes
            .FirstOrDefaultAsync(v =>
                v.ApplicationUserId == userId &&
                v.DiscussionThreadId == threadId &&
                v.PostId == postId);

        if (existingVote != null)
        {
            _context.Votes.Remove(existingVote);
            await _context.SaveChangesAsync();
        }
    }

    private static void ValidateVote(string userId, int value)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            throw new ArgumentException("A valid user ID is required.");
        }

        if (value != 1 && value != -1)
        {
            throw new ArgumentOutOfRangeException(
                nameof(value),
                "A vote must be either 1 or -1.");
        }
    }
}
