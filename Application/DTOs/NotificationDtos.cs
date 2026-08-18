using System;
using System.Collections.Generic;

namespace Application.DTOs
{
    /// <summary>What a notification is about. The client turns this into a route.</summary>
    public enum NotificationKind
    {
        AwaitingYourApproval = 1,
        ReadyToOrder = 2,
        LowStock = 3,
        NegativeStock = 4,
        TyreWarrantyExpired = 5
    }

    public enum NotificationSeverity
    {
        Info = 1,
        Warning = 2,

        /// <summary>Something that should not be possible and needs looking at.</summary>
        Alert = 3
    }

    public class NotificationDto
    {
        public NotificationKind Kind { get; set; }
        public NotificationSeverity Severity { get; set; }

        public string Title { get; set; } = null!;

        /// <summary>One line saying what to do about it.</summary>
        public string Detail { get; set; } = null!;

        public int Count { get; set; }
    }

    public class NotificationsDto
    {
        public IReadOnlyList<NotificationDto> Items { get; set; } = Array.Empty<NotificationDto>();

        /// <summary>What the badge shows. The sum of the counts, not of the items.</summary>
        public int Total { get; set; }
    }
}
