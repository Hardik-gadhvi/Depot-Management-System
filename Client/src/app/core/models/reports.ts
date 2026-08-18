/** Mirrors `Application.DTOs.StockGrouping`. */
export enum StockGrouping {
  Depot = 0,
  Category = 1
}

/**
 * One depot's, or one category's, stock in five numbers.
 *
 * Counts of lines, never a sum of quantities: parts are held in different units,
 * so a single total across NOS, KG and litres would be a number with no meaning.
 * There is no value column either — a part carries no price, only purchase order
 * lines do.
 */
export interface StockSummaryRow {
  groupId: string;
  groupName: string;
  stockedLines: number;
  inStock: number;
  belowReorder: number;
  zeroStock: number;
  /** Should always be nil. Anything else is a posting error. */
  negativeStock: number;
}

export interface StockSummary {
  groupBy: StockGrouping;
  rows: StockSummaryRow[];
  /** Totalled by the server, so it cannot disagree with the rows above it. */
  totals: StockSummaryRow;
}

export interface StockSummaryQuery {
  groupBy?: StockGrouping;
  depotId?: string;
  categoryId?: string;
}

export interface StatusCount {
  statusId: number;
  statusName: string;
  count: number;
}

export interface DepotProcurementRow {
  depotId: string;
  depotName: string;
  requests: number;
  orders: number;
  receipts: number;
  /** Money, so unlike quantities this does sum. */
  orderValue: number;
}

export interface ProcurementReport {
  fromDate: string | null;
  toDate: string | null;
  /** Every status, including the ones with no requests in them. */
  requestsByStatus: StatusCount[];
  requests: number;
  orders: number;
  receipts: number;
  orderValue: number;
  byDepot: DepotProcurementRow[];
}

export interface ProcurementSummaryQuery {
  fromDate?: string;
  toDate?: string;
  depotId?: string;
}
