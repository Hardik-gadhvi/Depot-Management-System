using Application.Common;
using Core.Enums;
using System;
using System.Collections.Generic;

namespace Application.DTOs
{
    /// <summary>Filters for the tyre register.</summary>
    public class TyreQuery : PageRequest
    {
        public Guid? DepotId { get; set; }
        public TyreStatus? Status { get; set; }

        /// <summary>Restricts to tyres whose warranty has already run out.</summary>
        public bool? WarrantyExpired { get; set; }
    }

    public class TyreResponseDto
    {
        public Guid Id { get; set; }
        public string TyreNumber { get; set; } = null!;
        public string Size { get; set; } = null!;
        public string Category { get; set; } = null!;

        public DateTime WarrantyTill { get; set; }

        public Guid DepotId { get; set; }
        public string DepotName { get; set; } = null!;

        public int StatusId { get; set; }
        public string StatusName { get; set; } = null!;

        /// <summary>The vehicle it is on, when it is on one.</summary>
        public string? FittedTo { get; set; }
        public string? FittedPosition { get; set; }
    }

    public class TyreDetailDto : TyreResponseDto
    {
        /// <summary>Newest first — where this tyre has been.</summary>
        public IReadOnlyList<TyreInstallationDto> History { get; set; } =
            Array.Empty<TyreInstallationDto>();
    }

    public class TyreInstallationDto
    {
        public Guid Id { get; set; }

        public Guid TyreId { get; set; }
        public string TyreNumber { get; set; } = null!;

        public string VehicleRegistration { get; set; } = null!;
        public string Position { get; set; } = null!;

        public DateTime InstalledAt { get; set; }
        public DateTime? RemovedAt { get; set; }

        /// <summary>The tyre this one displaced, when the fitting was a swap.</summary>
        public Guid? ReplacedTyreId { get; set; }
        public string? ReplacedTyreNumber { get; set; }
    }

    public class CreateTyreDto
    {
        private DateTime _warrantyTill;

        public string TyreNumber { get; set; } = null!;
        public string Size { get; set; } = null!;
        public string Category { get; set; } = null!;

        /// <summary>
        /// A warranty runs out on a day, so the time is discarded and the value is
        /// pinned to UTC — PostgreSQL refuses a timestamp whose Kind is Unspecified,
        /// and a date off a query string or a JSON body has no timezone.
        /// </summary>
        public DateTime WarrantyTill
        {
            get => _warrantyTill;
            set => _warrantyTill = UtcDate.StartOfDay(value);
        }

        public Guid DepotId { get; set; }
    }

    /// <summary>
    /// Fitting a tyre to a vehicle.
    ///
    /// If the position is already occupied the fitting is treated as a swap: the
    /// tyre in the way comes off and is recorded as the one replaced. That is what
    /// actually happens in a workshop, and making the caller remove it first would
    /// be two requests for one physical act.
    /// </summary>
    public class FitTyreDto
    {
        public string VehicleRegistration { get; set; } = null!;
        public string Position { get; set; } = null!;

        private DateTime? _installedAt;

        /// <summary>
        /// Defaults to now when unset. Pinned to UTC but not floored: this is the
        /// moment the work happened, not a day bound.
        /// </summary>
        public DateTime? InstalledAt
        {
            get => _installedAt;
            set => _installedAt = UtcDate.AsUtc(value);
        }
    }

    public class RemoveTyreDto
    {
        private DateTime? _removedAt;

        /// <summary>Defaults to now when unset. Pinned to UTC, time preserved.</summary>
        public DateTime? RemovedAt
        {
            get => _removedAt;
            set => _removedAt = UtcDate.AsUtc(value);
        }

        /// <summary>When true the tyre is scrapped rather than returned to stock.</summary>
        public bool Scrap { get; set; }
    }

    /// <summary>Filters for the installation history across all tyres.</summary>
    public class TyreInstallationQuery : PageRequest
    {
        public Guid? DepotId { get; set; }
        public Guid? TyreId { get; set; }

        /// <summary>Matched case-insensitively; search does the same.</summary>
        public string? VehicleRegistration { get; set; }

        /// <summary>True for tyres still on a vehicle, false for past fittings.</summary>
        public bool? Current { get; set; }
    }
}
