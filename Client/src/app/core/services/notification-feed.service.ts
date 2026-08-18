import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';

import { environment } from '../../../environments/environment';
import { Notifications } from '../models/notifications';

/**
 * The attention list behind the bell.
 *
 * Named "feed" to keep it distinct from `NotificationService`, which shows
 * snackbars — two different things that both want the word "notification".
 *
 * Refreshed on demand rather than polled: nothing here changes without somebody
 * acting, and a timer hitting five COUNT queries forever to catch a change the
 * user caused themselves is a poor trade. The shell refreshes it once, and the
 * bell refreshes it when opened.
 */
@Injectable({ providedIn: 'root' })
export class NotificationFeedService {
  private readonly http = inject(HttpClient);
  private readonly api = environment.apiBaseUrl;

  readonly feed = signal<Notifications>({ items: [], total: 0 });

  refresh(): void {
    this.http.get<Notifications>(`${this.api}/notifications`).subscribe({
      next: feed => this.feed.set(feed),
      // A failed refresh leaves the previous answer rather than emptying the
      // bell, which would read as "nothing needs attention".
      error: () => undefined
    });
  }
}
