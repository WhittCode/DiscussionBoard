
using DiscussionBoard.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DiscussionBoard.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Forum> Forums { get; set; } = null!;
    public DbSet<DiscussionThread> DiscussionThreads { get; set; } = null!;
    public DbSet<Post> Posts { get; set; } = null!;
    public DbSet<Vote> Votes { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<DiscussionThread>()
            .HasOne(t => t.Forum)
            .WithMany(f => f.DiscussionThreads)
            .HasForeignKey(t => t.ForumId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Post>()
            .HasOne(p => p.DiscussionThread)
            .WithMany(t => t.Posts)
            .HasForeignKey(p => p.DiscussionThreadId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Post>()
            .HasOne(p => p.ParentPost)
            .WithMany(p => p.Replies)
            .HasForeignKey(p => p.ParentPostId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<DiscussionThread>()
            .HasOne(t => t.ApplicationUser)
            .WithMany(u => u.DiscussionThreads)
            .HasForeignKey(t => t.ApplicationUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Post>()
            .HasOne(p => p.ApplicationUser)
            .WithMany(u => u.Posts)
            .HasForeignKey(p => p.ApplicationUserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Vote>(entity =>
        {
            entity.ToTable("Votes", table =>
            {
                table.HasCheckConstraint(
                    "CK_Votes_ExactlyOneTarget",
                    "(\"DiscussionThreadId\" IS NOT NULL AND \"PostId\" IS NULL) OR " +
                    "(\"DiscussionThreadId\" IS NULL AND \"PostId\" IS NOT NULL)");

                table.HasCheckConstraint(
                    "CK_Votes_Value",
                    "\"Value\" IN (-1, 1)");
            });

            entity.HasIndex(v => new
                {
                    v.ApplicationUserId,
                    v.DiscussionThreadId
                })
                .IsUnique();

            entity.HasIndex(v => new
                {
                    v.ApplicationUserId,
                    v.PostId
                })
                .IsUnique();

            entity.HasOne(v => v.ApplicationUser)
                .WithMany()
                .HasForeignKey(v => v.ApplicationUserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(v => v.DiscussionThread)
                .WithMany()
                .HasForeignKey(v => v.DiscussionThreadId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(v => v.Post)
                .WithMany()
                .HasForeignKey(v => v.PostId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
