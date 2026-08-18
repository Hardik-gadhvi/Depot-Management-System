import { PurchaseRequestStatus } from './domain';

export interface PurchaseRequestItem {
  id: string;
  partId: string;
  partCode: string;
  partName: string;
  unit: string;
  quantity: number;
}

export interface WorkflowEvent {
  label: string;
  occurredAt: string;
  byUserName: string | null;
  note: string | null;
}

export interface PurchaseRequestDetail {
  id: string;
  requestNumber: string;
  statusId: PurchaseRequestStatus;
  statusName: string;
  depotId: string;
  depotName: string;
  requestedByUserId: string;
  requestedByUserName: string;
  rejectionReason: string | null;
  timeline: WorkflowEvent[];
  items: PurchaseRequestItem[];
  /**
   * Which moves the domain says are legal right now. The UI enables buttons
   * from this rather than reimplementing the state machine in TypeScript.
   */
  allowedTransitions: string[];
}

export interface CreatePurchaseRequest {
  depotId: string;
  submitImmediately: boolean;
  items: { partId: string; quantity: number }[];
}

export interface DashboardSummary {
  procurement: {
    draft: number;
    awaitingApproval: number;
    approved: number;
    readyToOrder: number;
    purchaseOrders: number;
    receiptsThisWeek: number;
  };
  inventory: {
    totalParts: number;
    stockedLines: number;
    lowStock: number;
    zeroStock: number;
    negativeStock: number;
  };
  recentRequests: {
    id: string;
    requestNumber: string;
    statusId: PurchaseRequestStatus;
    statusName: string;
    depotId: string;
    createdAt: string;
  }[];
  stockAlerts: {
    id: string;
    depotName: string;
    partCode: string;
    partName: string;
    unit: string;
    availableQuantity: number;
  }[];
}

// --- Purchase orders --------------------------------------------------------

export interface PurchaseOrderLine {
  id: string;
  partId: string;
  partCode: string;
  partName: string;
  unit: string;
  quantity: number;
  unitPrice: number;
  gstPercent: number;
  lineTotal: number;
  /** Cumulative across every receipt against this order. */
  receivedQuantity: number;
  /** What may still be received. Never negative. */
  outstandingQuantity: number;
}

export interface GoodsReceiptSummary {
  id: string;
  grnNumber: string;
  receivedDate: string;
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  depotId: string;
  depotName: string;
  lineCount: number;
  totalQuantity: number;
}

export interface PurchaseOrderDetail {
  id: string;
  orderNumber: string;
  createdAt: string;
  purchaseRequestId: string;
  purchaseRequestNumber: string;
  depotId: string;
  depotName: string;
  subTotal: number;
  gstAmount: number;
  totalAmount: number;
  /** True once every line is received in full; hides the receive action. */
  isFullyReceived: boolean;
  items: PurchaseOrderLine[];
  receipts: GoodsReceiptSummary[];
}

export interface CreatePurchaseOrder {
  purchaseRequestId: string;
  items: {
    partId: string;
    quantity: number;
    unitPrice: number;
    gstPercent: number;
  }[];
}

// --- Goods receipts ---------------------------------------------------------

export interface GoodsReceiptLine {
  id: string;
  partId: string;
  partCode: string;
  partName: string;
  unit: string;
  receivedQuantity: number;
}

export interface GoodsReceiptDetail {
  id: string;
  grnNumber: string;
  receivedDate: string;
  purchaseOrderId: string;
  purchaseOrderNumber: string;
  depotId: string;
  depotName: string;
  receivedByUserName: string;
  items: GoodsReceiptLine[];
}

export interface CreateGoodsReceipt {
  purchaseOrderId: string;
  depotId: string;
  /** Makes a retry safe — the server returns the original receipt for a repeat. */
  idempotencyKey?: string;
  items: { partId: string; receivedQuantity: number }[];
}
