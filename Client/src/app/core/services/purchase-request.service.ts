import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../../../environments/environment';
import { toHttpParams } from '../http/query-params';
import { PurchaseRequestQuery, PurchaseRequestSummary } from '../models/domain';
import { PagedResponse } from '../models/paged-response';
import {
  CreatePurchaseRequest,
  PurchaseRequestDetail
} from '../models/procurement';

@Injectable({ providedIn: 'root' })
export class PurchaseRequestService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/purchase-requests`;

  search(query: PurchaseRequestQuery): Observable<PagedResponse<PurchaseRequestSummary>> {
    return this.http.get<PagedResponse<PurchaseRequestSummary>>(this.baseUrl, {
      params: toHttpParams(query as Record<string, unknown>)
    });
  }

  getById(id: string): Observable<PurchaseRequestDetail> {
    return this.http.get<PurchaseRequestDetail>(`${this.baseUrl}/${id}`);
  }

  create(request: CreatePurchaseRequest): Observable<{ purchaseRequestId: string }> {
    return this.http.post<{ purchaseRequestId: string }>(this.baseUrl, request);
  }

  // One method per transition, mirroring the API. There is no generic
  // "setStatus" because the server does not offer one — the legal moves are
  // decided by the domain, not by a value the client picks.
  submit(id: string): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${id}/submit`, {});
  }

  approve(id: string): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${id}/approve`, {});
  }

  reject(id: string, reason: string): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${id}/reject`, { reason });
  }

  cancel(id: string): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/${id}/cancel`, {});
  }
}
