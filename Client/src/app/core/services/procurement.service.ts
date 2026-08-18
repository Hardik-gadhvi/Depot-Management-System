import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../../../environments/environment';
import { toHttpParams } from '../http/query-params';
import {
  GoodsReceiptQuery,
  PurchaseOrderQuery,
  PurchaseOrderSummary
} from '../models/domain';
import { PagedResponse } from '../models/paged-response';
import {
  CreateGoodsReceipt,
  CreatePurchaseOrder,
  GoodsReceiptDetail,
  GoodsReceiptSummary,
  PurchaseOrderDetail
} from '../models/procurement';

@Injectable({ providedIn: 'root' })
export class PurchaseOrderService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/purchase-orders`;

  search(query: PurchaseOrderQuery): Observable<PagedResponse<PurchaseOrderSummary>> {
    return this.http.get<PagedResponse<PurchaseOrderSummary>>(this.baseUrl, {
      params: toHttpParams(query as Record<string, unknown>)
    });
  }

  getById(id: string): Observable<PurchaseOrderDetail> {
    return this.http.get<PurchaseOrderDetail>(`${this.baseUrl}/${id}`);
  }

  create(order: CreatePurchaseOrder): Observable<{ purchaseOrderId: string }> {
    return this.http.post<{ purchaseOrderId: string }>(this.baseUrl, order);
  }
}

@Injectable({ providedIn: 'root' })
export class GoodsReceiptService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/grn`;

  search(query: GoodsReceiptQuery): Observable<PagedResponse<GoodsReceiptSummary>> {
    return this.http.get<PagedResponse<GoodsReceiptSummary>>(this.baseUrl, {
      params: toHttpParams(query as Record<string, unknown>)
    });
  }

  getById(id: string): Observable<GoodsReceiptDetail> {
    return this.http.get<GoodsReceiptDetail>(`${this.baseUrl}/${id}`);
  }

  /**
   * Posts a receipt. The idempotency key is generated once per form instance,
   * not per submit, so a retry after a timeout reaches the server with the same
   * key and returns the original receipt instead of posting stock twice.
   */
  create(receipt: CreateGoodsReceipt): Observable<{ grnId: string }> {
    return this.http.post<{ grnId: string }>(this.baseUrl, receipt);
  }
}
