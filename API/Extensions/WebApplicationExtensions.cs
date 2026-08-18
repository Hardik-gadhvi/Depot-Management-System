using Application.Interfaces;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace API.Extensions
{
    public static class WebApplicationExtensions
    {
        /// <summary>
        /// Brings the database schema up to date at startup.
        ///
        /// Added after a migration sat unapplied and the tyre screens failed with
        /// "column t.DepotId does not exist": the code knew about a column the
        /// database had never been told about, because nothing in the application
        /// had ever applied a migration — six of them had been run by hand, and the
        /// seventh was forgotten. Seeding already ran on startup, so the database
        /// was being written to on boot regardless; only the schema was left to
        /// memory.
        ///
        /// Enabled with <c>Database:AutoMigrate</c>, which defaults to true in
        /// Development and false everywhere else — the same shape as
        /// <c>Seed:Enabled</c>. It is deliberately off outside Development:
        /// unreviewed DDL on boot is fine on one developer's machine and is not
        /// something several instances should race to perform against a shared
        /// database.
        ///
        /// A failure here stops the host, unlike a seeding failure. An API serving
        /// requests against a schema it does not match produces errors that look
        /// like bugs in whatever screen happens to be open, which is exactly what
        /// happened.
        /// </summary>
        public static async Task MigrateDatabaseAsync(this WebApplication app)
        {
            var enabled = app.Configuration.GetValue(
                "Database:AutoMigrate",
                app.Environment.IsDevelopment());

            if (!enabled)
            {
                return;
            }

            using var scope = app.Services.CreateScope();
            var provider = scope.ServiceProvider;
            var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("Migrate");

            var context = provider.GetRequiredService<DataContext>();

            var pending = (await context.Database.GetPendingMigrationsAsync()).ToList();

            if (pending.Count == 0)
            {
                return;
            }

            logger.LogInformation(
                "Applying {Count} pending migration(s): {Migrations}",
                pending.Count, string.Join(", ", pending));

            await context.Database.MigrateAsync();

            logger.LogInformation("Database schema is up to date.");
        }

        /// <summary>
        /// Applies reference-data seeding at startup. Enabled with <c>Seed:Enabled</c>,
        /// which defaults to true in Development and false everywhere else.
        /// A seeding failure is logged but does not stop the host — the API is still
        /// useful against an already-populated database.
        /// </summary>
        public static async Task SeedDatabaseAsync(this WebApplication app)
        {
            var enabled = app.Configuration.GetValue(
                "Seed:Enabled",
                app.Environment.IsDevelopment());

            if (!enabled)
            {
                return;
            }

            using var scope = app.Services.CreateScope();
            var provider = scope.ServiceProvider;
            var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("Seed");

            try
            {
                await DataContextSeed.SeedAsync(
                    provider.GetRequiredService<DataContext>(),
                    provider.GetRequiredService<IPasswordHasher>(),
                    logger,
                    app.Configuration["Seed:AdminEmail"] ?? string.Empty,
                    app.Configuration["Seed:AdminPassword"] ?? string.Empty);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Database seeding failed.");
            }
        }
    }
}
