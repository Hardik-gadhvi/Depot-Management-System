import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { environment } from '../../../environments/environment';
import { toHttpParams } from '../http/query-params';
import { PagedResponse } from '../models/paged-response';
import {
  CreateTyre,
  FitTyre,
  RemoveTyre,
  Tyre,
  TyreDetail,
  TyreInstallation,
  TyreInstallationQuery,
  TyreQuery
} from '../models/tyres';

/**
 * The tyre register.
 *
 * Nothing is cached. A tyre's status changes as fitters work, and a stale answer
 * to "is this tyre available" is the one thing this screen must not give.
 */
@Injectable({ providedIn: 'root' })
export class TyreService {
  private readonly http = inject(HttpClient);
  private readonly api = environment.apiBaseUrl;

  search(query: TyreQuery): Observable<PagedResponse<Tyre>> {
    return this.http.get<PagedResponse<Tyre>>(`${this.api}/tyres`, {
      params: toHttpParams(query as Record<string, unknown>)
    });
  }

  getById(id: string): Observable<TyreDetail> {
    return this.http.get<TyreDetail>(`${this.api}/tyres/${id}`);
  }

  create(tyre: CreateTyre): Observable<{ tyreId: string }> {
    return this.http.post<{ tyreId: string }>(`${this.api}/tyres`, tyre);
  }

  /** Returns the installation id; a swap closes the previous one server-side. */
  fit(id: string, fitting: FitTyre): Observable<{ installationId: string }> {
    return this.http.post<{ installationId: string }>(`${this.api}/tyres/${id}/fit`, fitting);
  }

  remove(id: string, removal: RemoveTyre): Observable<void> {
    return this.http.post<void>(`${this.api}/tyres/${id}/remove`, removal);
  }

  scrap(id: string): Observable<void> {
    return this.http.post<void>(`${this.api}/tyres/${id}/scrap`, {});
  }

  searchInstallations(
    query: TyreInstallationQuery
  ): Observable<PagedResponse<TyreInstallation>> {
    return this.http.get<PagedResponse<TyreInstallation>>(`${this.api}/tyres/installations`, {
      params: toHttpParams(query as Record<string, unknown>)
    });
  }
}
