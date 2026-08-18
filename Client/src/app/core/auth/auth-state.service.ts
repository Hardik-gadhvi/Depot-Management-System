import { Injectable, computed, signal } from '@angular/core';

import { CurrentUser } from '../models/user-role';

/**
 * The single source of truth for who is signed in.
 *
 * The access token is held **in memory only**. It is deliberately not written to
 * localStorage or sessionStorage: anything readable by script is readable by an
 * XSS payload. The refresh token never reaches JavaScript at all — it lives in an
 * httpOnly cookie the browser attaches to /api/auth calls.
 *
 * The cost of this is that a page reload starts with no access token, which is
 * why the app performs a silent refresh during bootstrap.
 */
@Injectable({ providedIn: 'root' })
export class AuthStateService {
  private readonly accessToken = signal<string | null>(null);
  private readonly expiresAt = signal<number | null>(null);

  readonly user = signal<CurrentUser | null>(null);

  readonly roles = computed<string[]>(() => this.user()?.roles ?? []);

  readonly isAuthenticated = computed(() => this.user() !== null && !this.isExpired());

  readonly displayName = computed(() => {
    const user = this.user();
    return user?.userName || user?.email || 'Signed in';
  });

  readonly initials = computed(() => {
    const name = this.displayName();

    return (
      name
        .split(/[\s@._-]+/)
        .filter(Boolean)
        .slice(0, 2)
        .map(part => part[0]!.toUpperCase())
        .join('') || '?'
    );
  });

  getAccessToken(): string | null {
    return this.accessToken();
  }

  setSession(accessToken: string, expiresAtIso: string, user: CurrentUser): void {
    this.accessToken.set(accessToken);
    this.expiresAt.set(new Date(expiresAtIso).getTime());
    this.user.set(user);
  }

  clear(): void {
    this.accessToken.set(null);
    this.expiresAt.set(null);
    this.user.set(null);
  }

  /**
   * True once the access token is within 30 seconds of expiring. The margin stops
   * a request being sent with a token that expires in flight.
   */
  isExpired(skewMs = 30_000): boolean {
    const expiry = this.expiresAt();
    return expiry === null || expiry - skewMs <= Date.now();
  }

  /**
   * Menu visibility only. The API enforces authorization independently — hiding
   * a link is not a security control.
   */
  hasAnyRole(required: readonly string[]): boolean {
    if (required.length === 0) {
      return true;
    }

    const held = this.roles();
    return required.some(role => held.includes(role));
  }
}
