import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, shareReplay, tap } from 'rxjs';

import { environment } from '../../../environments/environment';
import { toHttpParams } from '../http/query-params';
import {
  AssignRole,
  CreateDepot,
  CreateDivision,
  CreateUser,
  CreateRole,
  Role,
  UserDetail,
  UserListItem,
  UserQuery
} from '../models/admin';
import { PagedResponse } from '../models/paged-response';
import { InventoryService } from './inventory.service';

/**
 * Everything under `/api/users` and `/api/roles`.
 *
 * Kept apart from `InventoryService` rather than folded into it: administration
 * is Admin-only, and a service that mixes it with reference data every screen
 * loads makes it easy to lose track of which calls need which role.
 */
@Injectable({ providedIn: 'root' })
export class AdminService {
  private readonly http = inject(HttpClient);
  private readonly inventory = inject(InventoryService);
  private readonly api = environment.apiBaseUrl;

  /** Small, changes rarely, wanted by two screens at once. */
  private roles$?: Observable<Role[]>;

  searchUsers(query: UserQuery): Observable<PagedResponse<UserListItem>> {
    return this.http.get<PagedResponse<UserListItem>>(`${this.api}/users`, {
      params: toHttpParams(query as Record<string, unknown>)
    });
  }

  getUser(id: string): Observable<UserDetail> {
    return this.http.get<UserDetail>(`${this.api}/users/${id}`);
  }

  createUser(user: CreateUser): Observable<{ userId: string }> {
    return this.http.post<{ userId: string }>(`${this.api}/users`, user);
  }

  assignRole(userId: string, assignment: AssignRole): Observable<{ assignmentId: string }> {
    return this.http.post<{ assignmentId: string }>(
      `${this.api}/users/${userId}/assignments`,
      assignment
    );
  }

  removeAssignment(userId: string, assignmentId: string): Observable<void> {
    return this.http.delete<void>(`${this.api}/users/${userId}/assignments/${assignmentId}`);
  }

  setActive(userId: string, isActive: boolean): Observable<void> {
    const action = isActive ? 'activate' : 'deactivate';
    return this.http.post<void>(`${this.api}/users/${userId}/${action}`, {});
  }

  resetPassword(userId: string, newPassword: string): Observable<void> {
    return this.http.post<void>(`${this.api}/users/${userId}/reset-password`, { newPassword });
  }

  /**
   * Creates a division, then drops the cached reference lists.
   *
   * The eviction lives on the write path rather than in the screen that happens
   * to have just created something: every other screen reads divisions from the
   * same shared, replayed observable, and one of them forgetting to refresh
   * would show a stale list with no clue why.
   *
   * Both endpoints answer with the new id alone, not the created row — the list
   * is reloaded from the server rather than patched from the response.
   */
  createDivision(division: CreateDivision): Observable<string> {
    return this.http
      .post<string>(`${this.api}/divisions`, division)
      .pipe(tap(() => this.inventory.invalidateReferenceData()));
  }

  createDepot(depot: CreateDepot): Observable<string> {
    return this.http
      .post<string>(`${this.api}/depots`, depot)
      .pipe(tap(() => this.inventory.invalidateReferenceData()));
  }

  /** Creating a role drops the cached list, for the same reason the others do. */
  createRole(role: CreateRole): Observable<string> {
    return this.http
      .post<string>(`${this.api}/roles`, role)
      .pipe(tap(() => (this.roles$ = undefined)));
  }

  getRoles(): Observable<Role[]> {
    this.roles$ ??= this.http
      .get<Role[]>(`${this.api}/roles`)
      .pipe(shareReplay({ bufferSize: 1, refCount: false }));

    return this.roles$;
  }
}
