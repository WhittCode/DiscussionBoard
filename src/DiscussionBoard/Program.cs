using System;
using System.IO;
using System.Linq;
using System.Net;
using System.ComponentModel.DataAnnotations;
using DiscussionBoard.Authorization;
using DiscussionBoard.Data;
using DiscussionBoard.Models;
using DiscussionBoard.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;

namespace DiscussionBoard
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            string logPath = Path.Combine(
                builder.Environment.ContentRootPath,
                "Logs",
                "discussionboard-.json");

            builder.Configuration[
                "Serilog:WriteTo:1:Args:configure:0:Args:path"] = logPath;

            builder.Host.UseSerilog((context, services, configuration) =>
                configuration
                    .ReadFrom.Configuration(context.Configuration)
                    .ReadFrom.Services(services)
            );

            // Configure the trusted Nginx proxy.
            string knownProxy =
                builder.Configuration.GetValue<string?>("KnownProxy")
                ?? "172.30.50.10";

            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders =
                    ForwardedHeaders.XForwardedFor |
                    ForwardedHeaders.XForwardedProto;

                options.KnownProxies.Add(IPAddress.Parse(knownProxy));
                options.ForwardLimit = 1;
            });

            var connectionString =
                builder.Configuration.GetConnectionString("DefaultConnection") ??
                throw new InvalidOperationException(
                    "Connection string 'DefaultConnection' not found.");

            builder.Services.AddDbContext<ApplicationDbContext>(
                options => options.UseSqlite(connectionString));

            builder.Services.AddDatabaseDeveloperPageExceptionFilter();

            // Configure Identity for the local classroom deployment.
            // Email confirmation is not required because an email
            // verification service has not been implemented.
            // Password authentication and authorization remain enabled.
            builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
                {
                    options.SignIn.RequireConfirmedAccount = false;
                })
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>();

            builder.Services.AddAuthorization(options =>
            {
                options.AddPolicy(
                    ApplicationAuthorizationPolicies.IsOwnerOrAdmin,
                    policy =>
                    {
                        policy.RequireAuthenticatedUser();
                        policy.AddRequirements(
                            new IsOwnerOrAdminRequirement());
                    });
            });

            builder.Services.AddScoped<
                Microsoft.AspNetCore.Authorization.IAuthorizationHandler,
                IsOwnerOrAdminHandler>();

            builder.Services.AddRazorPages(options =>
            {
                options.Conventions.AuthorizeFolder("/Forum");
                options.Conventions.AuthorizeFolder("/Forums");
                options.Conventions.AuthorizeFolder("/Discussion");
                options.Conventions.AuthorizeFolder("/Discussions");
                options.Conventions.AuthorizePage("/MyProfile");

                options.Conventions.AllowAnonymousToPage("/Index");
                options.Conventions.AllowAnonymousToPage("/Privacy");
            });

            builder.Services.AddSingleton<ILogReader, JsonLogReader>();
            builder.Services.AddScoped<IUserProfileService, UserProfileService>();
            builder.Services.AddScoped<ForumService>();
            builder.Services.AddScoped<DiscussionThreadService>();

            builder.Services.AddScoped<IDiscussionThreadService>(
                services => services.GetRequiredService<DiscussionThreadService>());

            builder.Services.AddScoped<PostService>();

            builder.Services.AddScoped<IPostService>(
                services => services.GetRequiredService<PostService>());

            builder.Services.AddScoped<IVoteService, VoteService>();

            // Register the application statistics service.
            builder.Services.AddScoped<
                IApplicationStatisticsService,
                ApplicationStatisticsService>();

            builder.Services.AddScoped<
                IApplicationAuthorizationService,
                ApplicationAuthorizationService>();

            var app = builder.Build();

            // Skip startup initialization when running automated tests.
            // It remains enabled by default for normal application startup.
            if (!string.Equals(
                app.Configuration["StartupInitialization:Enabled"],
                "false",
                StringComparison.OrdinalIgnoreCase))
            {
                using (var scope = app.Services.CreateScope())
                {
                    try
                    {
                        var db = scope.ServiceProvider
                            .GetRequiredService<ApplicationDbContext>();

                        db.Database.Migrate();

                        app.Logger.LogInformation(
                            "Database migrations applied");
                    }
                    catch (Exception ex)
                    {
                        app.Logger.LogCritical(
                            ex,
                            "Database migration failed");

                        throw;
                    }

                    try
                    {
                        var roles = scope.ServiceProvider
                            .GetRequiredService<RoleManager<IdentityRole>>();

                        if (!roles.RoleExistsAsync(ApplicationRoles.Admin)
                            .GetAwaiter().GetResult())
                        {
                            var result = roles.CreateAsync(
                                new IdentityRole(ApplicationRoles.Admin))
                                .GetAwaiter().GetResult();

                            if (!result.Succeeded)
                            {
                                throw new InvalidOperationException(
                                    "Unable to create Admin role");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        app.Logger.LogCritical(
                            ex,
                            "Role initialization failed");

                        throw;
                    }

                    // Create or update the configured administrator.
                    try
                    {
                        var email = app.Configuration["AdminAccount:Email"];
                        var password = app.Configuration["AdminAccount:Password"];

                        if (email is not null || password is not null)
                        {
                            if (string.IsNullOrWhiteSpace(email) ||
                                string.IsNullOrWhiteSpace(password) ||
                                !new EmailAddressAttribute().IsValid(email))
                            {
                                throw new InvalidOperationException(
                                    "Invalid administrator configuration");
                            }

                            var users = scope.ServiceProvider
                                .GetRequiredService<UserManager<ApplicationUser>>();

                            var admin = users.FindByEmailAsync(email)
                                .GetAwaiter().GetResult();

                            if (admin is null)
                            {
                                admin = new ApplicationUser
                                {
                                    UserName = email,
                                    Email = email,
                                    EmailConfirmed = true
                                };

                                var created = users.CreateAsync(admin, password)
                                    .GetAwaiter().GetResult();

                                if (!created.Succeeded)
                                {
                                    throw new InvalidOperationException(
                                        "Administrator creation failed: " +
                                        string.Join("; ", created.Errors.Select(
                                            error => error.Code)));
                                }

                                app.Logger.LogInformation(
                                    "Administrator account created");
                            }
                            else
                            {
                                // Confirm the existing account's email.
                                admin.EmailConfirmed = true;

                                var updated = users.UpdateAsync(admin)
                                    .GetAwaiter().GetResult();

                                if (!updated.Succeeded)
                                {
                                    throw new InvalidOperationException(
                                        "Administrator account update failed");
                                }

                                // Apply the configured password to the existing account.
                                if (users.HasPasswordAsync(admin)
                                    .GetAwaiter().GetResult())
                                {
                                    var token = users.GeneratePasswordResetTokenAsync(admin)
                                        .GetAwaiter().GetResult();

                                    var reset = users.ResetPasswordAsync(
                                        admin,
                                        token,
                                        password).GetAwaiter().GetResult();

                                    if (!reset.Succeeded)
                                    {
                                        throw new InvalidOperationException(
                                            "Administrator password reset failed: " +
                                            string.Join("; ", reset.Errors.Select(
                                                error => error.Code)));
                                    }
                                }
                                else
                                {
                                    var added = users.AddPasswordAsync(admin, password)
                                        .GetAwaiter().GetResult();

                                    if (!added.Succeeded)
                                    {
                                        throw new InvalidOperationException(
                                            "Administrator password setup failed");
                                    }
                                }

                                app.Logger.LogInformation(
                                    "Existing administrator account updated");
                            }

                            // Ensure the configured account has the Admin role.
                            if (!users.IsInRoleAsync(
                                admin,
                                ApplicationRoles.Admin)
                                .GetAwaiter().GetResult())
                            {
                                var assigned = users.AddToRoleAsync(
                                    admin,
                                    ApplicationRoles.Admin)
                                    .GetAwaiter().GetResult();

                                if (!assigned.Succeeded)
                                {
                                    throw new InvalidOperationException(
                                        "Administrator role assignment failed");
                                }
                            }

                            app.Logger.LogInformation(
                                "Administrator role verified");
                        }
                    }
                    catch (Exception ex)
                    {
                        app.Logger.LogCritical(
                            ex,
                            "Administrator seeding failed");

                        throw;
                    }
                }
            }

            // Process trusted forwarded headers before other middleware.
            app.UseForwardedHeaders();

            if (app.Environment.IsDevelopment())
            {
                app.UseMigrationsEndPoint();
            }
            else
            {
                app.UseExceptionHandler("/Error");
            }

            // HTTP-only local Docker lab:
            // HSTS and HTTPS redirection are disabled.
            app.UseRouting();

            // Security remediation based on the initial OWASP ZAP assessment.
            app.Use(async (context, next) =>
            {
                // Restrict scripts and styles to locally hosted resources.
                // Inline scripts and styles are no longer permitted.
                context.Response.Headers["Content-Security-Policy"] =
                    "default-src 'self'; " +
                    "script-src 'self'; " +
                    "style-src 'self'; " +
                    "img-src 'self' data:; " +
                    "font-src 'self' data:; " +
                    "connect-src 'self'; " +
                    "object-src 'none'; " +
                    "base-uri 'self'; " +
                    "form-action 'self'; " +
                    "frame-ancestors 'none'";

                // Prevent browsers from interpreting resources as
                // a different MIME type than the declared content type.
                context.Response.Headers["X-Content-Type-Options"] =
                    "nosniff";

                // Disable browser capabilities that DiscussionBoard
                // does not require.
                context.Response.Headers["Permissions-Policy"] =
                    "camera=(), microphone=(), geolocation=()";

                await next();
            });

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapStaticAssets();

            app.MapRazorPages()
                .WithStaticAssets();

            app.Run();
        }
    }
}
