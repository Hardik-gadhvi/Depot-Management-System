using Application.DTOs;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    public interface IStockIssueService
    {
        /// <summary>
        /// The issuing user is passed in from the authenticated principal, never
        /// read from the request body.
        /// </summary>
        Task IssueAsync(
            CreateStockIssueDto dto,
            Guid issuedByUserId,
            CancellationToken cancellationToken = default);
    }
}
