using System.Threading.Tasks;
using DiscussionBoard.Data;
using Microsoft.EntityFrameworkCore;

namespace DiscussionBoard.Services;

// ==========================================
// FINAL PROJECT FEATURE D:
// APPLICATION STATISTICS
// Difficulty: Low
// ==========================================


/// <summary>
/// Represents the current application statistics.
/// </summary>
/// <param name="UserCount">Number of registered users.</param>
/// <param name="ForumCount">Number of active forums.</param>
/// <param name="DiscussionCount">Number of active discussions.</param>
/// <param name="PostCount">Number of active posts.</param>
public sealed record ApplicationStatistics(
    int UserCount,
    int ForumCount,
    int DiscussionCount,
    int PostCount);

/// <summary>
/// Provides application-wide statistics.
/// </summary>
public interface IApplicationStatisticsService
{
    /// <summary>
    /// Retrieves current statistics from the database.
    /// </summary>
    Task<ApplicationStatistics> GetStatisticsAsync();
}

/// <summary>
/// Retrieves application statistics using database aggregation.
/// </summary>
public sealed class ApplicationStatisticsService
    : IApplicationStatisticsService
{
    private readonly ApplicationDbContext _context;

    /// <summary>
    /// Initializes the application statistics service.
    /// </summary>
    public ApplicationStatisticsService(ApplicationDbContext context)
    {
        _context = context;
    }

    /// <inheritdoc />
    public async Task<ApplicationStatistics> GetStatisticsAsync()
    {
        // Count all registered users.
        var userCount = await _context.Users.CountAsync();

        // Exclude soft-deleted forums.
        var forumCount = await _context.Forums
            .CountAsync(f => !f.IsDeleted);

        // Exclude deleted discussions and discussions in deleted forums.
        var discussionCount = await _context.DiscussionThreads
            .CountAsync(t =>
                !t.IsDeleted &&
                t.Forum != null &&
                !t.Forum.IsDeleted);

        // Exclude deleted posts and posts belonging to deleted
        // discussions or forums.
        var postCount = await _context.Posts
            .CountAsync(p =>
                !p.IsDeleted &&
                p.DiscussionThread != null &&
                !p.DiscussionThread.IsDeleted &&
                p.DiscussionThread.Forum != null &&
                !p.DiscussionThread.Forum.IsDeleted);

        return new ApplicationStatistics(
            userCount,
            forumCount,
            discussionCount,
            postCount);
    }
}
