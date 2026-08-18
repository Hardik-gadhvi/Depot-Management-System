using Core.Authorization;
using Core.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data
{
    /// <summary>
    /// Referential checks performed before a write.
    ///
    /// Without these, a bad foreign key surfaces as a PostgreSQL 23503 and the
    /// caller gets a 500 with no idea which id was wrong. These turn the same
    /// mistake into a 404 that names the offending entity.
    ///
    /// They are a usability layer, not the integrity guarantee — the database
    /// constraints remain the actual guarantee, and the exception middleware
    /// still maps a constraint violation should one slip past a race.
    /// </summary>
    internal static class EntityGuards
    {
        public static async Task EnsureDivisionExistsAsync(
            this DataContext context, Guid divisionId, CancellationToken ct)
        {
            if (!await context.Divisions.AnyAsync(x => x.Id == divisionId && x.IsActive, ct))
                throw new NotFoundException("Division", divisionId);
        }

        public static async Task EnsureDepotExistsAsync(
            this DataContext context, Guid depotId, CancellationToken ct)
        {
            if (!await context.Depots.AnyAsync(x => x.Id == depotId && x.IsActive, ct))
                throw new NotFoundException("Depot", depotId);
        }

        /// <summary>
        /// Verifies the depot exists *and* that the caller may act at it.
        ///
        /// Replaces the plain existence check on the write paths rather than
        /// sitting beside it: both questions are answered by the same single-column
        /// read, and two separate calls is how one of them ends up forgotten.
        ///
        /// Reading is filtered by specification, but a write names its depot
        /// outright — without this, a depot manager could raise a request, receive
        /// goods or issue stock at any depot in the country simply by sending a
        /// different id.
        /// </summary>
        public static async Task EnsureDepotIsInScopeAsync(
            this DataContext context, AccessScope scope, Guid depotId, CancellationToken ct)
        {
            var divisionId = await context.Depots
                .Where(x => x.Id == depotId && x.IsActive)
                .Select(x => (Guid?)x.DivisionId)
                .FirstOrDefaultAsync(ct);

            if (divisionId is null)
                throw new NotFoundException("Depot", depotId);

            if (!scope.Allows(depotId, divisionId.Value))
            {
                throw new ForbiddenException(
                    "You do not work at that depot, so you cannot raise documents for it.");
            }
        }

        public static async Task EnsureCategoryExistsAsync(
            this DataContext context, Guid categoryId, CancellationToken ct)
        {
            if (!await context.PartCategories.AnyAsync(x => x.Id == categoryId && x.IsActive, ct))
                throw new NotFoundException("Part category", categoryId);
        }

        /// <summary>
        /// Verifies every part in one round trip and reports all the missing ids
        /// together, so a caller with a bad payload does not have to fix it one
        /// line per request.
        /// </summary>
        public static async Task EnsurePartsExistAsync(
            this DataContext context, IEnumerable<Guid> partIds, CancellationToken ct)
        {
            var requested = partIds.Distinct().ToList();

            if (requested.Count == 0)
                return;

            var found = await context.Parts
                .Where(x => requested.Contains(x.Id) && x.IsActive)
                .Select(x => x.Id)
                .ToListAsync(ct);

            var missing = requested.Except(found).ToList();

            if (missing.Count > 0)
            {
                throw new NotFoundException(
                    missing.Count == 1
                        ? $"Part '{missing[0]}' was not found."
                        : $"{missing.Count} parts were not found: {string.Join(", ", missing)}.");
            }
        }
    }
}
