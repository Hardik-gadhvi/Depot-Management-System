using Application.Common;
using Application.DTOs;
using Application.Interfaces;
using Application.Specifications;
using Core.Entities;
using Core.Enums;
using Core.Exceptions;
using Core.Workflow;
using Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Infrastructure.Services
{
    /// <summary>
    /// The tyre register.
    ///
    /// Two facts say the same thing and are always written together: a tyre's
    /// status, and whether it has an installation row with no removal date. They
    /// are kept in one transaction so they cannot come apart, and the database
    /// carries a filtered unique index so a race between two fitters cannot put
    /// one tyre on two vehicles even if this code were wrong.
    /// </summary>
    public class TyreService : ITyreService
    {
        private readonly DataContext _context;
        private readonly IRepository<Tyre> _tyres;
        private readonly IRepository<TyreInstallation> _installations;
        private readonly IUnitOfWork _unitOfWork;
        private readonly ICurrentUserService _currentUser;
        private readonly ILogger<TyreService> _logger;

        public TyreService(
            DataContext context,
            IRepository<Tyre> tyres,
            IRepository<TyreInstallation> installations,
            IUnitOfWork unitOfWork,
            ICurrentUserService currentUser,
            ILogger<TyreService> logger)
        {
            _context = context;
            _tyres = tyres;
            _installations = installations;
            _unitOfWork = unitOfWork;
            _currentUser = currentUser;
            _logger = logger;
        }

        public Task<PagedResponse<TyreResponseDto>> SearchAsync(
            TyreQuery query,
            CancellationToken cancellationToken = default)
        {
            return _tyres.PagedListAsync(
                new TyresWithFilterSpecification(query, _currentUser.Scope, DateTime.UtcNow),
                query.PageNumber,
                query.PageSize,
                cancellationToken);
        }

        public Task<PagedResponse<TyreInstallationDto>> SearchInstallationsAsync(
            TyreInstallationQuery query,
            CancellationToken cancellationToken = default)
        {
            return _installations.PagedListAsync(
                new TyreInstallationsWithFilterSpecification(query, _currentUser.Scope),
                query.PageNumber,
                query.PageSize,
                cancellationToken);
        }

        public async Task<TyreDetailDto> GetByIdAsync(
            Guid tyreId,
            CancellationToken cancellationToken = default)
        {
            var tyre = await LoadAsync(tyreId, cancellationToken);

            var history = await _installations.ListAsync(
                new TyreInstallationsWithFilterSpecification(
                    new TyreInstallationQuery { TyreId = tyreId, PageSize = PageRequest.MaxPageSize },
                    _currentUser.Scope),
                cancellationToken);

            var current = history.FirstOrDefault(x => x.RemovedAt is null);

            return new TyreDetailDto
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
                FittedTo = current?.VehicleRegistration,
                FittedPosition = current?.Position,
                History = history
            };
        }

        public async Task<Guid> CreateAsync(
            CreateTyreDto dto,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            // A tyre is added at a depot, so the caller must work there. Same guard
            // the procurement write paths use.
            await _context.EnsureDepotIsInScopeAsync(
                _currentUser.Scope, dto.DepotId, cancellationToken);

            var tyreNumber = dto.TyreNumber.Trim().ToUpperInvariant();

            // Checked explicitly so the caller gets "that number is taken" rather
            // than a unique-index violation.
            if (await _context.Tyres.AnyAsync(x => x.TyreNumber == tyreNumber, cancellationToken))
                throw new ConflictException($"A tyre numbered '{tyreNumber}' already exists.");

            var tyre = new Tyre
            {
                Id = Guid.NewGuid(),
                TyreNumber = tyreNumber,
                Size = dto.Size.Trim(),
                Category = dto.Category.Trim(),
                WarrantyTill = dto.WarrantyTill,
                DepotId = dto.DepotId,
                // A new tyre is on the shelf. Nothing else is reachable from here.
                Status = TyreStatus.InStock,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
                IsActive = true
            };

            await _tyres.AddAsync(tyre, cancellationToken);
            await _tyres.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Tyre {TyreNumber} added at depot {DepotId} by {UserId}",
                tyre.TyreNumber, tyre.DepotId, userId);

            return tyre.Id;
        }

        public async Task<Guid> FitAsync(
            Guid tyreId,
            FitTyreDto dto,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            var tyre = await LoadForUpdateAsync(tyreId, cancellationToken);

            TyreLifecycle.EnsureCanFit(tyre.Status, tyre.TyreNumber);

            var registration = NormalizeRegistration(dto.VehicleRegistration);
            var position = NormalizePosition(dto.Position);
            var installedAt = dto.InstalledAt ?? DateTime.UtcNow;

            // Whatever is on that wheel now. Fitting over it is a swap, which is
            // one physical act — making the caller remove first would be two
            // requests for something a fitter does in one motion.
            var displaced = await _context.TyreInstallations
                .Include(x => x.Tyre)
                .FirstOrDefaultAsync(
                    x => x.VehicleRegistration == registration
                         && x.Position == position
                         && x.RemovedAt == null
                         && x.IsActive,
                    cancellationToken);

            if (displaced is not null && displaced.TyreId == tyre.Id)
            {
                throw new BusinessRuleException(
                    $"Tyre {tyre.TyreNumber} is already on {registration} at {position}.");
            }

            // Both writes in one transaction: a tyre removed without its
            // replacement recorded, or fitted without the old one coming off,
            // would leave the register describing a vehicle that cannot exist.
            await using var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

            if (displaced is not null)
            {
                displaced.RemovedAt = installedAt;
                displaced.Tyre.Status = TyreStatus.InStock;
            }

            var installation = new TyreInstallation
            {
                Id = Guid.NewGuid(),
                TyreId = tyre.Id,
                VehicleRegistration = registration,
                Position = position,
                InstalledAt = installedAt,
                ReplacedTyreId = displaced?.TyreId,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = userId,
                IsActive = true
            };

            tyre.Status = TyreStatus.Fitted;

            await _context.TyreInstallations.AddAsync(installation, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            _logger.LogInformation(
                "Tyre {TyreNumber} fitted to {Vehicle} at {Position} by {UserId}, replacing {Replaced}",
                tyre.TyreNumber, registration, position, userId,
                displaced?.Tyre.TyreNumber ?? "nothing");

            return installation.Id;
        }

        public async Task RemoveAsync(
            Guid tyreId,
            RemoveTyreDto dto,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            var tyre = await LoadForUpdateAsync(tyreId, cancellationToken);

            TyreLifecycle.EnsureCanRemove(tyre.Status, tyre.TyreNumber);

            var installation = await _context.TyreInstallations
                .FirstOrDefaultAsync(
                    x => x.TyreId == tyre.Id && x.RemovedAt == null && x.IsActive,
                    cancellationToken);

            if (installation is null)
            {
                // The status said Fitted and no open installation exists. That is
                // the two facts having come apart, which this design is meant to
                // prevent — so it is reported rather than quietly repaired.
                throw new BusinessRuleException(
                    $"Tyre {tyre.TyreNumber} is marked as fitted but no vehicle holds it.",
                    new[] { "The tyre register is inconsistent for this tyre; it needs investigating." });
            }

            installation.RemovedAt = dto.RemovedAt ?? DateTime.UtcNow;
            tyre.Status = dto.Scrap ? TyreStatus.Scrapped : TyreStatus.InStock;

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Tyre {TyreNumber} removed from {Vehicle} by {UserId} and {Outcome}",
                tyre.TyreNumber, installation.VehicleRegistration, userId,
                dto.Scrap ? "scrapped" : "returned to stock");
        }

        public async Task ScrapAsync(
            Guid tyreId,
            Guid userId,
            CancellationToken cancellationToken = default)
        {
            var tyre = await LoadForUpdateAsync(tyreId, cancellationToken);

            TyreLifecycle.EnsureCanScrap(tyre.Status, tyre.TyreNumber);

            if (tyre.Status == TyreStatus.Fitted)
            {
                // Scrapping a fitted tyre without taking it off would leave a
                // vehicle holding a scrapped tyre in the register.
                throw new BusinessRuleException(
                    $"Tyre {tyre.TyreNumber} is on a vehicle.",
                    new[] { "Remove it first, choosing to scrap it as it comes off." });
            }

            tyre.Status = TyreStatus.Scrapped;

            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation(
                "Tyre {TyreNumber} scrapped by {UserId}", tyre.TyreNumber, userId);
        }

        /// <summary>Read-only load, scoped, for the detail projection.</summary>
        private async Task<Tyre> LoadAsync(Guid tyreId, CancellationToken cancellationToken)
        {
            return await _tyres.FirstOrDefaultAsync(
                       new TyreByIdSpecification(tyreId, _currentUser.Scope), cancellationToken)
                   ?? throw new NotFoundException("Tyre", tyreId);
        }

        /// <summary>
        /// Tracked load for a state change, scoped like every read.
        ///
        /// Reports NotFound rather than Forbidden for a tyre outside the caller's
        /// depots: someone who cannot see a tyre should not learn that it exists.
        /// </summary>
        private async Task<Tyre> LoadForUpdateAsync(Guid tyreId, CancellationToken cancellationToken)
        {
            return await _tyres.FirstOrDefaultAsync(
                       new TyreByIdSpecification(tyreId, _currentUser.Scope, track: true),
                       cancellationToken)
                   ?? throw new NotFoundException("Tyre", tyreId);
        }

        // Registrations and positions are matched exactly by the unique index, so
        // they are normalised on the way in — otherwise "MH12AB1234" and
        // "mh12ab1234" would be two different wheels on two different vehicles.
        private static string NormalizeRegistration(string value) =>
            value.Trim().ToUpperInvariant().Replace(" ", string.Empty);

        private static string NormalizePosition(string value) =>
            value.Trim().ToUpperInvariant();
    }
}
