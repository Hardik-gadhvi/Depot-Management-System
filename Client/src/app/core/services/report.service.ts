import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../../../environments/environment';
import { toHttpParams } from '../http/query-params';
import {
  ProcurementReport,
  ProcurementSummaryQuery,
  StockSummary,
  StockSummaryQuery
} from '../models/reports';

/**
 * The aggregate reports.
 *
 * Kept apart from `InventoryService` for the same reason `IReportService` is kept
 * apart from `IStockService` on the server: these return figures to reason about,
 * not rows to act on, and mixing them makes it unclear which a call returns.
 *
 * Nothing here is cached. A report is a question about right now, and a stale
 * answer to it is worse than a slow one.
 */
@Injectable({ providedIn: 'root' })
export class ReportService {
  private readonly http = inject(HttpClient);
  private readonly api = environment.apiBaseUrl;

  getStockSummary(query: StockSummaryQuery): Observable<StockSummary> {
    return this.http.get<StockSummary>(`${this.api}/reports/stock`, {
      params: toHttpParams(query as Record<string, unknown>)
    });
  }

  exportStockSummary(query: StockSummaryQuery): Observable<Blob> {
    return this.http.get(`${this.api}/reports/stock/export`, {
      params: toHttpParams(query as Record<string, unknown>),
      responseType: 'blob'
    });
  }

  getProcurement(query: ProcurementSummaryQuery): Observable<ProcurementReport> {
    return this.http.get<ProcurementReport>(`${this.api}/reports/procurement`, {
      params: toHttpParams(query as Record<string, unknown>)
    });
  }

  exportProcurement(query: ProcurementSummaryQuery): Observable<Blob> {
    return this.http.get(`${this.api}/reports/procurement/export`, {
      params: toHttpParams(query as Record<string, unknown>),
      responseType: 'blob'
    });
  }
}
