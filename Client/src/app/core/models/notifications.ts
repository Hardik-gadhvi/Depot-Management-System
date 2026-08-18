/** Mirrors `Application.DTOs.NotificationKind`. */
export enum NotificationKind {
  AwaitingYourApproval = 1,
  ReadyToOrder = 2,
  LowStock = 3,
  NegativeStock = 4,
  TyreWarrantyExpired = 5
}

/** Mirrors `Application.DTOs.NotificationSeverity`. */
export enum NotificationSeverity {
  Info = 1,
  Warning = 2,
  /** Something that should not be possible and needs looking at. */
  Alert = 3
}

export interface Notification {
  kind: NotificationKind;
  severity: NotificationSeverity;
  title: string;
  detail: string;
  count: number;
}

export interface Notifications {
  items: Notification[];
  /** What the badge shows — the sum of the counts, not of the items. */
  total: number;
}

/**
 * Where each item sends you.
 *
 * The server returns a kind rather than a URL for the same reason search does:
 * it would otherwise be asserting the shape of a client it knows nothing about.
 */
export function routeForNotification(kind: NotificationKind): {
  route: unknown[];
  queryParams?: Record<string, string | number>;
} {
  switch (kind) {
    case NotificationKind.AwaitingYourApproval:
      // Status 2 is Submitted — the queue of things to decide.
      return { route: ['/procurement/requests'], queryParams: { status: 2 } };
    case NotificationKind.ReadyToOrder:
      return { route: ['/procurement/requests'], queryParams: { status: 3 } };
    case NotificationKind.LowStock:
      return { route: ['/reports/low-stock'] };
    case NotificationKind.NegativeStock:
      // Status 3 on the stock overview is the negative filter.
      return { route: ['/inventory/stock'], queryParams: { status: 3 } };
    case NotificationKind.TyreWarrantyExpired:
      return { route: ['/tyres'], queryParams: { status: 2, warranty: 'expired' } };
    default:
      return { route: ['/dashboard'] };
  }
}

export function iconForNotification(kind: NotificationKind): string {
  switch (kind) {
    case NotificationKind.AwaitingYourApproval:
      return 'how_to_reg';
    case NotificationKind.ReadyToOrder:
      return 'receipt_long';
    case NotificationKind.LowStock:
      return 'warning';
    case NotificationKind.NegativeStock:
      return 'error_outline';
    case NotificationKind.TyreWarrantyExpired:
      return 'tire_repair';
    default:
      return 'notifications';
  }
}
