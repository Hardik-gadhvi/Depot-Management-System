/** Mirrors `Application.DTOs.SearchHitType`. */
export enum SearchHitType {
  Part = 1,
  PurchaseRequest = 2,
  PurchaseOrder = 3,
  GoodsReceipt = 4,
  Tyre = 5
}

export interface SearchHit {
  type: SearchHitType;
  typeName: string;
  id: string;
  title: string;
  subtitle: string | null;
}

export interface SearchGroup {
  type: SearchHitType;
  label: string;
  hits: SearchHit[];
  /** True when the group was cut short server-side. */
  hasMore: boolean;
}

export interface SearchResults {
  query: string;
  groups: SearchGroup[];
  totalHits: number;
}

/** Mirrors `ISearchService.MinimumTermLength`. */
export const MIN_SEARCH_LENGTH = 2;

/**
 * Where a hit lives.
 *
 * The server returns a type rather than a URL, so this is the one place that
 * knows how a document maps onto a route — the same table would otherwise be
 * spread across the server and the client and drift the first time a path moved.
 */
export function routeForHit(hit: SearchHit): unknown[] {
  switch (hit.type) {
    case SearchHitType.Part:
      // Parts have no detail screen; the list filters to the one that matched.
      return ['/inventory/parts'];
    case SearchHitType.PurchaseRequest:
      return ['/procurement/requests', hit.id];
    case SearchHitType.PurchaseOrder:
      return ['/procurement/orders', hit.id];
    case SearchHitType.GoodsReceipt:
      return ['/procurement/grn', hit.id];
    case SearchHitType.Tyre:
      return ['/tyres', hit.id];
    default:
      return ['/dashboard'];
  }
}

/** Query parameters that go with the route, where the hit needs them. */
export function queryParamsForHit(hit: SearchHit): Record<string, string> | undefined {
  return hit.type === SearchHitType.Part ? { search: hit.title } : undefined;
}

/** The icon each kind of hit carries, matching the sidebar's vocabulary. */
export function iconForHit(type: SearchHitType): string {
  switch (type) {
    case SearchHitType.Part:
      return 'settings_input_component';
    case SearchHitType.PurchaseRequest:
      return 'description';
    case SearchHitType.PurchaseOrder:
      return 'receipt_long';
    case SearchHitType.GoodsReceipt:
      return 'inventory';
    case SearchHitType.Tyre:
      return 'tire_repair';
    default:
      return 'search';
  }
}
