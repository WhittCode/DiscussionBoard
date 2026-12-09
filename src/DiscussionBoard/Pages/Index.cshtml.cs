using System.Threading.Tasks;
using DiscussionBoard.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DiscussionBoard.Pages;

// ==========================================
// FINAL PROJECT FEATURE D:
// HOMEPAGE APPLICATION STATISTICS
// ==========================================

/// <summary>
/// Displays the homepage and current application statistics.
/// </summary>
public class IndexModel : PageModel
{
    private readonly IApplicationStatisticsService _statisticsService;

    /// <summary>
    /// Initializes the homepage with the statistics service.
    /// </summary>
    public IndexModel(IApplicationStatisticsService statisticsService)
    {
        _statisticsService = statisticsService;
    }

    /// <summary>
    /// Contains the current application statistics.
    /// </summary>
    public ApplicationStatistics Statistics { get; private set; }
        = new ApplicationStatistics(0, 0, 0, 0);

    /// <summary>
    /// Retrieves current database statistics when the homepage loads.
    /// </summary>
    public async Task OnGetAsync()
    {
        Statistics = await _statisticsService.GetStatisticsAsync();
    }
}
