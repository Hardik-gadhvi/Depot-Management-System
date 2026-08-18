import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';

import { environment } from '../../../environments/environment';
import {
  ChangeEmail,
  ChangePassword,
  Preferences,
  Profile,
  UpdateProfile
} from '../models/profile';

/**
 * The caller's own account.
 *
 * Also owns the avatar object URL, because it is the one piece of state here
 * that needs cleaning up: an image fetched as a blob holds memory until its URL
 * is revoked, and revoking it at the wrong moment blanks whatever is showing it.
 * Keeping it in one place means one owner and one revoke.
 */
@Injectable({ providedIn: 'root' })
export class ProfileService {
  private readonly http = inject(HttpClient);
  private readonly api = environment.apiBaseUrl;

  /** Null when the user has no photo, so the header falls back to initials. */
  readonly photoUrl = signal<string | null>(null);

  get(): Observable<Profile> {
    return this.http.get<Profile>(`${this.api}/profile`);
  }

  update(profile: UpdateProfile): Observable<void> {
    return this.http.put<void>(`${this.api}/profile`, profile);
  }

  changeEmail(request: ChangeEmail): Observable<void> {
    return this.http.post<void>(`${this.api}/profile/email`, request);
  }

  changePassword(request: ChangePassword): Observable<void> {
    return this.http.post<void>(`${this.api}/profile/password`, request);
  }

  getPreferences(): Observable<Preferences> {
    return this.http.get<Preferences>(`${this.api}/profile/preferences`);
  }

  /** Returns what was stored, which may differ from what was sent — it is clamped. */
  savePreferences(preferences: Preferences): Observable<Preferences> {
    return this.http.put<Preferences>(`${this.api}/profile/preferences`, preferences);
  }

  uploadPhoto(file: File): Observable<void> {
    const form = new FormData();
    form.append('file', file);

    // No Content-Type header set by hand: the browser has to add the multipart
    // boundary, and setting it manually strips that and the request fails to parse.
    return this.http.post<void>(`${this.api}/profile/photo`, form);
  }

  removePhoto(): Observable<void> {
    return this.http
      .delete<void>(`${this.api}/profile/photo`)
      .pipe(tap(() => this.setPhotoUrl(null)));
  }

  /**
   * Loads a user's photo into an object URL.
   *
   * An `<img src>` cannot fetch it directly: the access token lives in memory and
   * is attached by the interceptor, and the browser's own image request carries
   * neither it nor the refresh cookie's CSRF header. So it comes down the normal
   * pipeline as a blob, exactly like a CSV export does.
   */
  loadPhoto(userId: string, version: string | null): void {
    const params = version ? { params: { v: version } } : {};

    this.http
      .get(`${this.api}/profile/photo/${userId}`, { ...params, responseType: 'blob' })
      .subscribe({
        next: blob => this.setPhotoUrl(URL.createObjectURL(blob)),
        // A missing photo is a 404 and not worth reporting — the caller already
        // renders initials when there is none.
        error: () => this.setPhotoUrl(null)
      });
  }

  /** Revokes the previous URL before replacing it, so the blob is not held forever. */
  private setPhotoUrl(url: string | null): void {
    const previous = this.photoUrl();

    if (previous) {
      URL.revokeObjectURL(previous);
    }

    this.photoUrl.set(url);
  }
}
