import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, catchError, firstValueFrom, of, tap } from 'rxjs';

import { environment } from '../../../environments/environment';
import { AuthStateService } from '../auth/auth-state.service';
import { AuthResponse } from '../models/auth';
import { Login } from '../models/login';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly authState = inject(AuthStateService);

  private readonly baseUrl = `${environment.apiBaseUrl}/auth`;

  login(request: Login): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>(`${this.baseUrl}/login`, request)
      .pipe(tap(response => this.applySession(response)));
  }

  /**
   * Exchanges the refresh cookie for a new access token. The server rotates the
   * cookie on every call, so a stolen refresh token is usable at most once
   * before the reuse is detected and every session for that user is revoked.
   */
  refresh(): Observable<AuthResponse> {
    return this.http
      .post<AuthResponse>(`${this.baseUrl}/refresh`, {})
      .pipe(tap(response => this.applySession(response)));
  }

  logout(): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/logout`, {}).pipe(
      // Whether or not the server accepted it, the local session is over.
      tap({
        next: () => this.authState.clear(),
        error: () => this.authState.clear()
      })
    );
  }

  /**
   * Called once during bootstrap. The access token lives in memory, so a reload
   * always starts signed out; if the refresh cookie is still valid this quietly
   * restores the session before the first route is resolved.
   *
   * Never rejects — a failure here just means "not signed in", and throwing
   * would abort application startup.
   */
  restoreSession(): Promise<void> {
    return firstValueFrom(
      this.refresh().pipe(
        catchError(() => {
          this.authState.clear();
          return of(null);
        })
      )
    ).then(() => undefined);
  }

  private applySession(response: AuthResponse): void {
    this.authState.setSession(
      response.accessToken,
      response.accessTokenExpiresAt,
      response.user
    );
  }
}
