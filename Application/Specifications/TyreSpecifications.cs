using Application.DTOs;
using Core.Authorization;
using Core.Entities;

namespace Application.Specifications
{
    /// <summary>
    /// The tyre register, filtered and projected for a list screen.
    ///
    /// "Fitted to" comes from the tyre's open installation — the row with no
    /// removal date. There is at most one, guaranteed by a filtered unique index,
    /// so <c>FirstOrDefault</c> here is a projection convenience rather than a
    /// choice between candidates.
    /// </summary>
    public sealed class TyresWithFilterSpecification
        : BaseSpecification<Tyre, TyreResponseDto>
    {
        public TyresWithFilterSpecification(TyreQuery query, AccessScope scope, DateTime asAt)
            : base(tyre => new TyreResponseDto
            {
                Id = tyre.Id,
                TyreNumber = tyre.TyreNumber,
                Size = tyre.Size,
                Category = tyre.Category,
                WarrantyTill = tyre.WarrantyTill,
                DepotId = tyre.DepotId,
                DepotName = tyre.Depot.Name,
                StatusId = (int)tyre.Status,
                StatusName = tyre.Status.ToString(),
                FittedTo = tyre.Installations
                    .Where(i => i.RemovedAt == null)
                    .Select(i => i.VehicleRegistration)
                    .FirstOrDefault(),
                FittedPosition = tyre.Installations
                    .Where(i => i.RemovedAt == null)
                    .Select(i => i.Position)
                    .FirstOrDefault()
            })
        {
            AddCriteria(tyre => tyre.IsActive);

            // Narrowed to what the caller may see. Written as a positive test
            // rather than "unless restricted": a bug that leaves the scope empty
            // then hides rows instead of exposing them.
            if (!scope.IsUnrestricted)
            {
                var depots = scope.DepotIds;
                var divisions = scope.DivisionIds;

                AddCriteria(x =>
                    depots.Contains(x.DepotId) ||
                    divisions.Contains(x.Depot.DivisionId));
            }

            if (query.DepotId.HasValue)
            {
                AddCriteria(tyre => tyre.DepotId == query.DepotId.Value);
            }

            if (query.Status.HasValue)
            {
                AddCriteria(tyre => tyre.Status == query.Status.Value);
            }

            if (query.WarrantyExpired.HasValue)
            {
                // The comparison date is passed in rather than read from the clock
                // here: a specification that consults DateTime.UtcNow cannot be
                // tested, and two calls in one request could straddle midnight.
                var expiry = asAt;

                if (query.WarrantyExpired.Value)
                {
                    AddCriteria(tyre => tyre.WarrantyTill < expiry);
                }
                else
                {
                    AddCriteria(tyre => tyre.WarrantyTill >= expiry);
                }
            }

            var search = query.NormalizedSearch;
            if (search is not null)
            {
                // Both sides lowered rather than ILike, which is PostgreSQL-only
                // and would break the SQLite tests.
                var lowered = search.ToLower();
                AddCriteria(tyre =>
                    tyre.TyreNumber.ToLower().Contains(lowered) ||
                    tyre.Size.ToLower().Contains(lowered) ||
                    tyre.Category.ToLower().Contains(lowered));
            }

            ApplySort(query);
            ApplyPaging(query.Skip, query.PageSize);
        }

        /// <summary>
        /// Whitelisted rather than reflected from the caller's string — an
        /// arbitrary property name is both a translation failure and an
        /// information-disclosure vector.
        /// </summary>
        private void ApplySort(TyreQuery query)
        {
            switch (query.SortBy?.ToLowerInvariant())
            {
                case "warranty":
                    if (query.SortDescending) ApplyOrderByDescending(t => t.WarrantyTill);
                    else ApplyOrderBy(t => t.WarrantyTill);
                    break;

                case "size":
                    if (query.SortDescending) ApplyOrderByDescending(t => t.Size);
                    else ApplyOrderBy(t => t.Size);
                    break;

                case "number":
                default:
                    if (query.SortDescending) ApplyOrderByDescending(t => t.TyreNumber);
                    else ApplyOrderBy(t => t.TyreNumber);
                    break;
            }
        }
    }

    /// <summary>One tyre with everything the detail page shows, scoped like the list.</summary>
    public sealed class TyreByIdSpecification : BaseSpecification<Tyre>
    {
        public TyreByIdSpecification(Guid id, AccessScope scope, bool track = false)
            : base(tyre => tyre.Id == id)
        {
            if (!scope.IsUnrestricted)
            {
                var depots = scope.DepotIds;
                var divisions = scope.DivisionIds;

                AddCriteria(x =>
                    depots.Contains(x.DepotId) ||
                    divisions.Contains(x.Depot.DivisionId));
            }

            AddInclude(tyre => tyre.Depot);

            if (track)
            {
                EnableTracking();
            }
        }
    }

    /// <summary>
    /// Installation history across tyres — which tyres are on which vehicles, and
    /// which came off when.
    /// </summary>
    public sealed class TyreInstallationsWithFilterSpecification
        : BaseSpecification<TyreInstallation, TyreInstallationDto>
    {
        public TyreInstallationsWithFilterSpecification(
            TyreInstallationQuery query, AccessScope scope)
            : base(i => new TyreInstallationDto
            {
                Id = i.Id,
                TyreId = i.TyreId,
                TyreNumber = i.Tyre.TyreNumber,
                VehicleRegistration = i.VehicleRegistration,
                Position = i.Position,
                InstalledAt = i.InstalledAt,
                RemovedAt = i.RemovedAt,
                ReplacedTyreId = i.ReplacedTyreId,
                ReplacedTyreNumber = i.ReplacedTyre!.TyreNumber
            })
        {
            AddCriteria(i => i.IsActive);

            // Scoped through the tyre's depot: an installation has no depot of its
            // own, it belongs wherever the tyre is held.
            if (!scope.IsUnrestricted)
            {
                var depots = scope.DepotIds;
                var divisions = scope.DivisionIds;

                AddCriteria(x =>
                    depots.Contains(x.Tyre.DepotId) ||
                    divisions.Contains(x.Tyre.Depot.DivisionId));
            }

            if (query.DepotId.HasValue)
            {
                AddCriteria(i => i.Tyre.DepotId == query.DepotId.Value);
            }

            if (query.TyreId.HasValue)
            {
                AddCriteria(i => i.TyreId == query.TyreId.Value);
            }

            if (query.Current.HasValue)
            {
                if (query.Current.Value) AddCriteria(i => i.RemovedAt == null);
                else AddCriteria(i => i.RemovedAt != null);
            }

            if (!string.IsNullOrWhiteSpace(query.VehicleRegistration))
            {
                var registration = query.VehicleRegistration.Trim().ToLower();
                AddCriteria(i => i.VehicleRegistration.ToLower() == registration);
            }

            var search = query.NormalizedSearch;
            if (search is not null)
            {
                var lowered = search.ToLower();
                AddCriteria(i =>
                    i.VehicleRegistration.ToLower().Contains(lowered) ||
                    i.Tyre.TyreNumber.ToLower().Contains(lowered));
            }

            // A history is read newest first.
            if (query.SortDescending) ApplyOrderBy(i => i.InstalledAt);
            else ApplyOrderByDescending(i => i.InstalledAt);

            ApplyPaging(query.Skip, query.PageSize);
        }
    }
}
