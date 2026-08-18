import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, shareReplay, tap } from 'rxjs';

import { environment } from '../../../environments/environment';
import { toHttpParams } from '../http/query-params';
import {
  CreatePartCategory,
  CreateStockIssue,
  Depot,
  Division,
  Part,
  PartCategory,
  PartQuery,
  StockBalance,
  StockLedgerQuery,
  StockMovement,
  StockQuery
} from '../models/domain';
import { PagedResponse } from '../models/paged-response';
import { DashboardSummary } from '../models/procurement';

@Injectable({ providedIn: 'root' })
export class InventoryService {
  private readonly http = inject(HttpClient);
  private readonly api = environment.apiBaseUrl;

  /**
   * Reference data is small, changes rarely and is needed by several screens
   * at once, so the in-flight response is shared and the result replayed
   * rather than refetched per subscriber.
   */
  private depots$?: Observable<Depot[]>;
  private divisions$?: Observable<Division[]>;
  private categories$?: Observable<PartCategory[]>;

  searchParts(query: PartQuery): Observable<PagedResponse<Part>> {
    return this.http.get<PagedResponse<Part>>(`${this.api}/parts`, {
      params: toHttpParams(query as Record<string, unknown>)
    });
  }

  searchStock(query: StockQuery): Observable<PagedResponse<StockBalance>> {
    return this.http.get<PagedResponse<StockBalance>>(`${this.api}/stock`, {
      params: toHttpParams(query as Record<string, unknown>)
    });
  }

  /**
   * The same balances as a CSV file, unpaged.
   *
   * Fetched as a blob through HttpClient rather than linked to directly, so the
   * auth interceptor can attach the in-memory access token — see `saveBlob`.
   */
  exportStock(query: StockQuery): Observable<Blob> {
    return this.http.get(`${this.api}/stock/export`, {
      params: toHttpParams(query as Record<string, unknown>),
      responseType: 'blob'
    });
  }

  /** The movement history behind the balances. */
  searchMovements(query: StockLedgerQuery): Observable<PagedResponse<StockMovement>> {
    return this.http.get<PagedResponse<StockMovement>>(`${this.api}/stock/ledger`, {
      params: toHttpParams(query as Record<string, unknown>)
    });
  }

  /** Issues stock out of a depot. Returns 204 — the ledger is the record. */
  issueStock(issue: CreateStockIssue): Observable<void> {
    return this.http.post<void>(`${this.api}/stock-issue`, issue);
  }

  /** The category hierarchy, roots first, each node carrying its direct part count. */
  getCategoryTree(): Observable<PartCategory[]> {
    this.categories$ ??= this.http
      .get<PartCategory[]>(`${this.api}/part-categories/tree`)
      .pipe(shareReplay({ bufferSize: 1, refCount: false }));

    return this.categories$;
  }

  createCategory(category: CreatePartCategory): Observable<string> {
    return this.http
      .post<string>(`${this.api}/part-categories`, category)
      .pipe(tap(() => (this.categories$ = undefined)));
  }

  getDashboard(): Observable<DashboardSummary> {
    return this.http.get<DashboardSummary>(`${this.api}/dashboard/summary`);
  }

  getDepots(): Observable<Depot[]> {
    this.depots$ ??= this.http
      .get<Depot[]>(`${this.api}/depots`)
      .pipe(shareReplay({ bufferSize: 1, refCount: false }));

    return this.depots$;
  }

  getDivisions(): Observable<Division[]> {
    this.divisions$ ??= this.http
      .get<Division[]>(`${this.api}/divisions`)
      .pipe(shareReplay({ bufferSize: 1, refCount: false }));

    return this.divisions$;
  }

  /** Call after creating reference data so the cached lists are refetched. */
  invalidateReferenceData(): void {
    this.depots$ = undefined;
    this.divisions$ = undefined;
    this.categories$ = undefined;
  }
}
