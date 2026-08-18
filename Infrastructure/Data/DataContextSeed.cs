using Core.Entities;
using Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Infrastructure.Data
{
    /// <summary>
    /// Creates the minimum data the application needs to be usable: the three
    /// operational roles and one administrator.
    ///
    /// This replaces the previous bootstrap, which allowed anonymous callers to POST
    /// to /api/auth/create-user. That endpoint now requires authentication, so the
    /// first account has to come from a trusted, server-side path.
    ///
    /// Idempotent — safe to run on every start.
    /// </summary>
    public static class DataContextSeed
    {
        public static readonly string[] RoleNames =
        {
            "Admin",
            "DivisionManager",
            "DepotManager"
        };

        public static async Task SeedAsync(
            DataContext context,
            IPasswordHasher passwordHasher,
            ILogger logger,
            string adminEmail,
            string adminPassword,
            CancellationToken cancellationToken = default)
        {
            var systemUserId = Guid.Empty;
            var now = DateTime.UtcNow;

            var existingRoles = await context.Roles
                .Select(r => r.Name)
                .ToListAsync(cancellationToken);

            foreach (var roleName in RoleNames.Except(existingRoles, StringComparer.Ordinal))
            {
                context.Roles.Add(new Role
                {
                    Id = Guid.NewGuid(),
                    Name = roleName,
                    CreatedAt = now,
                    CreatedBy = systemUserId,
                    IsActive = true
                });

                logger.LogInformation("Seeded role {RoleName}", roleName);
            }

            await context.SaveChangesAsync(cancellationToken);

            if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
            {
                logger.LogInformation(
                    "Seed:AdminEmail / Seed:AdminPassword not configured — skipping admin user.");
                return;
            }

            if (await context.Users.AnyAsync(u => u.Email == adminEmail, cancellationToken))
            {
                return;
            }

            var adminRole = await context.Roles
                .FirstAsync(r => r.Name == "Admin", cancellationToken);

            var admin = new User
            {
                Id = Guid.NewGuid(),
                UserName = "Administrator",
                Email = adminEmail,
                PasswordHash = passwordHasher.HashPassword(adminPassword),
                CreatedAt = now,
                CreatedBy = systemUserId,
                IsActive = true
            };

            context.Users.Add(admin);

            // An Admin is not scoped to a division or depot.
            context.UserOrganizationMappings.Add(new UserOrganizationMapping
            {
                Id = Guid.NewGuid(),
                UserId = admin.Id,
                RoleId = adminRole.Id,
                DivisionId = null,
                DepotId = null,
                CreatedAt = now,
                CreatedBy = systemUserId,
                IsActive = true
            });

            await context.SaveChangesAsync(cancellationToken);

            logger.LogInformation("Seeded administrator {UserId} ({Email})", admin.Id, adminEmail);
        }
    }
}
