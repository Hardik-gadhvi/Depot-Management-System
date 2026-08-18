import { Injectable, computed, signal } from '@angular/core';

/**
 * Tracks whether anything is in flight — HTTP requests or a route transition —
 * so the shell can show one consistent indicator instead of each screen
 * inventing its own.
 *
 * A counter rather than a boolean: several requests overlap constantly (a list
 * plus its reference data), and a boolean would be switched off by whichever
 * finished first while the others were still running.
 */
@Injectable({ providedIn: 'root' })
export class LoadingService {
  private readonly pending = signal(0);
  private readonly navigating = signal(false);

  readonly isLoading = computed(() => this.pending() > 0 || this.navigating());

  start(): void {
    this.pending.update(count => count + 1);
  }

  stop(): void {
    // Clamped at zero: a duplicated completion must never drive the counter
    // negative, which would leave the indicator stuck off.
    this.pending.update(count => (count > 0 ? count - 1 : 0));
  }

  setNavigating(value: boolean): void {
    this.navigating.set(value);
  }
}
