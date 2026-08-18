using Application.DTOs;
using System.Threading;
using System.Threading.Tasks;

namespace Application.Interfaces
{
    /// <summary>
    /// What is waiting for the caller's attention.
    ///
    /// **These are not stored notifications.** Nothing is written when a request
    /// is submitted and nothing is marked as read; the answer is computed from the
    /// state of the work each time it is asked for. That is a deliberate choice
    /// rather than a shortcut:
    ///
    ///   - There is no delivery mechanism here — no mail, no push, no background
    ///     worker — so a notifications table would only ever be written by the
    ///     same request that could compute this, and would then need reconciling
    ///     every time somebody acted through a different screen.
    ///   - A stored notification goes stale. "3 requests await approval" written
    ///     yesterday is wrong the moment somebody approves one; a computed answer
    ///     cannot be.
    ///
    /// The honest name for this is an attention list. It becomes a real
    /// notification store the day something needs to reach a user who is not
    /// looking at the application.
    /// </summary>
    public interface INotificationService
    {
        Task<NotificationsDto> GetAsync(CancellationToken cancellationToken = default);
    }
}
