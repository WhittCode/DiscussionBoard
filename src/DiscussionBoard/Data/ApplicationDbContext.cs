
using DiscussionBoard.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DiscussionBoard.Data;

/// <summary>
/// Manages database access, entity relationships, and database constraints
/// for the DiscussionBoard application and ASP.NET Core Identity.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    /// <summary>
    /// Initializes the application database context using the configured
    /// Entity Framework Core database options.
    /// </summary>
    /// <param name="options">The database configuration options.</param>
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    /// <summary>
    /// Gets or sets the collection of application forums.
    /// </summary>
    public DbSet<Forum> Forums { get; set; } = null!;

    /// <summary>
    /// Gets or sets the collection of discussion threads.
    /// </summary>
    public DbSet<DiscussionThread> DiscussionThreads { get; set; } = null!;

    /// <summary>
    /// Gets or sets the collection of posts and nested replies.
    /// </summary>
    public DbSet<Post> Posts { get; set; } = null!;

    // FINAL PROJECT FEATURE C: Discussion and Post Voting

    /// <summary>
    /// Gets or sets the collection of votes submitted by registered users
    /// on discussions and posts.
    /// </summary>
    public DbSet<Vote> Votes { get; set; } = null!;

    /// <summary>
    /// Configures entity relationships, foreign keys, deletion behavior,
    /// unique indexes, and database-level validation constraints.
    /// </summary>
    /// <param name="builder">
    /// The model builder used to configure the database schema.
    /// </param>
    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Preserve the existing ASP.NET Core Identity configuration.
        base.OnModelCreating(builder);

        // ==========================================
        // EXISTING FORUM AND DISCUSSION RELATIONSHIPS
        // ==========================================

        // A forum can contain multiple discussion threads.
        builder.Entity<DiscussionThread>()
            .HasOne(t => t.Forum)
            .WithMany(f => f.DiscussionThreads)
            .HasForeignKey(t => t.ForumId)
            .OnDelete(DeleteBehavior.Cascade);

        // A discussion thread can contain multiple posts.
        builder.Entity<Post>()
            .HasOne(p => p.DiscussionThread)
            .WithMany(t => t.Posts)
            .HasForeignKey(p => p.DiscussionThreadId)
            .OnDelete(DeleteBehavior.Cascade);

        // A post can contain nested replies.
        // Restrict deletion when dependent replies exist.
        builder.Entity<Post>()
            .HasOne(p => p.ParentPost)
            .WithMany(p => p.Replies)
            .HasForeignKey(p => p.ParentPostId)
            .OnDelete(DeleteBehavior.Restrict);

        // Associate discussion threads with their authors.
        builder.Entity<DiscussionThread>()
            .HasOne(t => t.ApplicationUser)
            .WithMany(u => u.DiscussionThreads)
            .HasForeignKey(t => t.ApplicationUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // Associate posts with their authors.
        builder.Entity<Post>()
            .HasOne(p => p.ApplicationUser)
            .WithMany(u => u.Posts)
            .HasForeignKey(p => p.ApplicationUserId)
            .OnDelete(DeleteBehavior.Restrict);

        // ==========================================
        // FINAL PROJECT FEATURE C:
        // DISCUSSION AND POST VOTING
        // ==========================================

        builder.Entity<Vote>(entity =>
        {
            // Configure the Votes table and enforce database-level
            // validation independently of application validation.
            entity.ToTable("Votes", table =>
            {
                // A vote must target exactly one discussion or post.
                // Both targets cannot be null or populated together.
                table.HasCheckConstraint(
                    "CK_Votes_ExactlyOneTarget",
                    "(\"DiscussionThreadId\" IS NOT NULL AND \"PostId\" IS NULL) OR " +
                    "(\"DiscussionThreadId\" IS NULL AND \"PostId\" IS NOT NULL)");

                // Only upvotes (1) and downvotes (-1) are valid.
                // Removing a vote deletes its record rather than storing zero.
                table.HasCheckConstraint(
                    "CK_Votes_Value",
                    "\"Value\" IN (-1, 1)");
            });

            // Prevent a user from voting more than once
            // on the same discussion thread.
            entity.HasIndex(v => new
                {
                    v.ApplicationUserId,
                    v.DiscussionThreadId
                })
                .IsUnique();

            // Prevent a user from voting more than once
            // on the same post.
            entity.HasIndex(v => new
                {
                    v.ApplicationUserId,
                    v.PostId
                })
                .IsUnique();

            // Associate each vote with the registered user who cast it.
            // Restrict deletion of users with dependent vote records.
            entity.HasOne(v => v.ApplicationUser)
                .WithMany()
                .HasForeignKey(v => v.ApplicationUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // Associate discussion votes with their target discussion.
            // Physically deleting a discussion also deletes its votes.
            entity.HasOne(v => v.DiscussionThread)
                .WithMany()
                .HasForeignKey(v => v.DiscussionThreadId)
                .OnDelete(DeleteBehavior.Cascade);

            // Associate post votes with their target post.
            // Physically deleting a post also deletes its votes.
            entity.HasOne(v => v.Post)
                .WithMany()
                .HasForeignKey(v => v.PostId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
