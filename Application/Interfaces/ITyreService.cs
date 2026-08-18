using Application.Common;
using Application.DTOs;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    /// <summary>
    /// The tyre register and what happens to a tyre.
    ///
    /// Every state change goes through here rather than through a generic update,
    /// for the same reason the purchase-request transitions do: "set status to
    /// Fitted" is not a thing anyone should be able to ask for. Fitting a tyre is,
    /// and it carries consequences — a vehicle, a position, and possibly another
    /// tyre coming off.
    /// </summary>
    public interface ITyreService
    {
        Task<PagedResponse<TyreResponseDto>> SearchAsync(
            TyreQuery query,
            CancellationToken cancellationToken = default);

        Task<TyreDetailDto> GetByIdAsync(
            Guid tyreId,
            CancellationToken cancellationToken = default);

        Task<Guid> CreateAsync(
            CreateTyreDto dto,
            Guid userId,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Puts a tyre on a vehicle. If the position is occupied the tyre in the
        /// way comes off in the same transaction and is recorded as replaced.
        /// </summary>
        Task<Guid> FitAsync(
            Guid tyreId,
            FitTyreDto dto,
            Guid userId,
            CancellationToken cancellationToken = default);

        /// <summary>Takes a tyre off, back to stock or to the scrap heap.</summary>
        Task RemoveAsync(
            Guid tyreId,
            RemoveTyreDto dto,
            Guid userId,
            CancellationToken cancellationToken = default);

        /// <summary>Scraps a tyre that is in stock. Fitted tyres are scrapped by removing them.</summary>
        Task ScrapAsync(
            Guid tyreId,
            Guid userId,
            CancellationToken cancellationToken = default);

        Task<PagedResponse<TyreInstallationDto>> SearchInstallationsAsync(
            TyreInstallationQuery query,
            CancellationToken cancellationToken = default);
    }
}
