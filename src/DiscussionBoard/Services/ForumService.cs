using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DiscussionBoard.Data;
using DiscussionBoard.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DiscussionBoard.Services;

public class ForumService
{
    private readonly ApplicationDbContext _context;
    private readonly ILogger<ForumService>? _logger;

    public ForumService(
        ApplicationDbContext context,
        ILogger<ForumService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public ForumService(ApplicationDbContext context)
    {
        _context = context;
        _logger = null;
    }

    public async Task<IEnumerable<Forum>> GetAllAsync()
    {
        return await _context.Forums
            .Where(f => !f.IsDeleted)
            .ToListAsync();
    }

    public async Task AddAsync(Forum forum)
    {
        try
        {
            _context.Forums.Add(forum);
            await _context.SaveChangesAsync();

            _logger?.LogInformation(
                "Forum created successfully. ForumId: {ForumId}, Name: {ForumName}",
                forum.Id,
                forum.Name);
        }
        catch (Exception ex)
        {
            _logger?.LogError(
                ex,
                "Failed to create forum. ForumName: {ForumName}",
                forum.Name);

            throw;
        }
    }
}
