using System;

namespace Core.Entities
{
    /// <summary>
    /// One period during which a tyre was on a vehicle.
    ///
    /// Reshaped from the original sketch, which paired an old tyre with a new one
    /// and required both. That shape could not record the first fitting of a
    /// tyre — only a replacement — and it read the event from the wrong side: what
    /// happens is that *a tyre goes on a vehicle*, and sometimes another comes off
    /// at the same time.
    ///
    /// An open row (<see cref="RemovedAt"/> null) is a tyre currently fitted. That
    /// is the same fact as <see cref="Core.Enums.TyreStatus.Fitted"/> on the tyre,
    /// and the two are written together in one transaction.
    /// </summary>
    public class TyreInstallation : BaseEntity
    {
        public Guid TyreId { get; set; }
        public Tyre Tyre { get; set; } = null!;

        /// <summary>
        /// The vehicle's registration, as text.
        ///
        /// Deliberately not a foreign key: this system has no vehicle master data,
        /// and the original <c>VehicleId</c> was a Guid pointing at a table that
        /// does not exist. Recording what is actually known is better than a
        /// reference that can never be resolved. When a vehicle module arrives this
        /// becomes the natural key to migrate from.
        /// </summary>
        public string VehicleRegistration { get; set; } = null!;

        /// <summary>Wheel position, e.g. FRONT-LEFT. Free text; fleets label differently.</summary>
        public string Position { get; set; } = null!;

        public DateTime InstalledAt { get; set; }

        /// <summary>Null while the tyre is still on the vehicle.</summary>
        public DateTime? RemovedAt { get; set; }

        /// <summary>
        /// The tyre this one displaced, when the fitting was a swap. Null for a
        /// fitting into an empty position.
        /// </summary>
        public Guid? ReplacedTyreId { get; set; }
        public Tyre? ReplacedTyre { get; set; }
    }
}
