import { PageRequest } from './paged-response';

/**
 * Mirrors `Core.Enums.PurchaseRequestStatus`.
 *
 * These numbers are persisted, so they must stay in lockstep with the C# enum —
 * the backend has a unit test pinning them for exactly this reason.
 */
export enum PurchaseRequestStatus {
  Draft = 1,
  Submitted = 2,
  Approved = 3,
  Rejected = 4,
  Cancelled = 5
}

/** Transitions the API exposes, one endpoint each under `/purchase-requests/{id}/`. */
export type PurchaseRequestAction = 'submit' | 'approve' | 'reject' | 'cancel';

/** Mirrors `Application.DTOs.StockStatusFilter`. */
export enum StockStatusFilter {
  All = 0,
  InStock = 1,
  Zero = 2,
  Negative = 3,
  /**
   * At or below the part's reorder level — what needs buying. Wider than the
   * dashboard's low-stock tile, which counts only the band above zero because it
   * sits beside separate Zero and Negative tiles.
   */
  BelowReorder = 4
}

export interface Part {
  id: string;
  partCode: string;
  partName: string;
  unit: string;
  /** Balance at or below which the part is reordered. Zero means not tracked. */
  reorderLevel: number;
  categoryId: string;
}

export interface PartQuery extends PageRequest {
  categoryId?: string;
}

export interface PurchaseRequestSummary {
  id: string;
  requestNumber: string;
  statusId: PurchaseRequestStatus;
  statusName: string;
  depotId: string;
  createdAt: string;
}

export interface PurchaseRequestQuery extends PageRequest {
  depotId?: string;
  status?: PurchaseRequestStatus;
  fromDate?: string;
  toDate?: string;
}

export interface PurchaseOrderSummary {
  id: string;
  orderNumber: string;
  subTotal: number;
  gstAmount: number;
  totalAmount: number;
  createdAt: string;
}

export interface PurchaseOrderQuery extends PageRequest {
  fromDate?: string;
  toDate?: string;
}

export interface StockBalance {
  id: string;
  depotId: string;
  depotName: string;
  partId: string;
  partCode: string;
  partName: string;
  unit: string;
  categoryId: string;
  categoryName: string;
  availableQuantity: number;
  /** The balance at which the part is reordered. Zero means not tracked. */
  reorderLevel: number;
}

/**
 * How much is needed to reach the reorder level. Never negative — a part at or
 * above its level is not short by a negative amount, it is simply not short.
 */
export function stockShortfall(row: StockBalance): number {
  return row.reorderLevel <= 0 ? 0 : Math.max(0, row.reorderLevel - row.availableQuantity);
}

export interface StockQuery extends PageRequest {
  depotId?: string;
  categoryId?: string;
  status?: StockStatusFilter;
}

/**
 * Mirrors `Application.DTOs.PartCategoryTreeDto`.
 *
 * `partCount` is direct only — parts filed under this category, not under its
 * descendants. The rolled-up figure is the client adding up a tree it already
 * holds, so it is computed there rather than asserted twice by the server.
 */
export interface PartCategory {
  id: string;
  name: string;
  partCount: number;
  children: PartCategory[];
}

export interface CreatePartCategory {
  name: string;
  parentCategoryId?: string;
}

export const CATEGORY_NAME_MAX_LENGTH = 100;

export interface Division {
  id: string;
  code: string;
  name: string;
}

export interface Depot {
  id: string;
  code: string;
  name: string;
  divisionId: string;
}

/**
 * Maps a request status onto the design system's badge modifier, so status
 * colour is decided in exactly one place.
 */
export function purchaseRequestStatusTone(
  status: PurchaseRequestStatus
): 'neutral' | 'warning' | 'success' | 'error' | 'info' {
  switch (status) {
    case PurchaseRequestStatus.Draft:
      return 'neutral';
    case PurchaseRequestStatus.Submitted:
      return 'warning';
    case PurchaseRequestStatus.Approved:
      return 'success';
    case PurchaseRequestStatus.Rejected:
      return 'error';
    case PurchaseRequestStatus.Cancelled:
      return 'neutral';
    default:
      return 'neutral';
  }
}

export interface GoodsReceiptQuery extends PageRequest {
  depotId?: string;
  purchaseOrderId?: string;
  fromDate?: string;
  toDate?: string;
}

/** Mirrors `Core.Enums.TransactionType`. Stored by name, sent by name. */
export enum TransactionType {
  GRN = 'GRN',
  ISSUE = 'ISSUE',
  ADJUSTMENT = 'ADJUSTMENT'
}

export interface StockMovement {
  id: string;
  depotId: string;
  depotName: string;
  partId: string;
  partCode: string;
  partName: string;
  unit: string;
  /** Signed: positive for receipts, negative for issues. */
  quantityChanged: number;
  /** The balance immediately after this movement. */
  balanceAfter: number;
  transactionType: string;
  reason: string | null;
  actionDate: string;
  actionByUserId: string;
  actionByUserName: string | null;
  sourceDocumentId: string | null;
  sourceDocumentNumber: string | null;
}

export interface StockLedgerQuery extends PageRequest {
  depotId?: string;
  partId?: string;
  transactionType?: TransactionType;
  fromDate?: string;
  toDate?: string;
}

export interface CreateStockIssue {
  depotId: string;
  reason: string;
  items: { partId: string; quantity: number }[];
}
