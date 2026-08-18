import { Injectable, computed, effect, signal } from '@angular/core';

export type ThemePreference = 'light' | 'dark' | 'system';
export type ResolvedTheme = 'light' | 'dark';

const STORAGE_KEY = 'dms.theme';

/**
 * Owns the light/dark preference and reflects it onto <html data-theme>, which
 * is the single hook the entire token layer keys off.
 *
 * 'system' is a first-class option rather than an initial default: a user who
 * has not chosen keeps following their OS, including when it changes mid-session.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly systemPrefersDark = signal(false);

  readonly preference = signal<ThemePreference>(this.readStoredPreference());

  readonly resolved = computed<ResolvedTheme>(() => {
    const preference = this.preference();

    if (preference === 'system') {
      return this.systemPrefersDark() ? 'dark' : 'light';
    }

    return preference;
  });

  constructor() {
    const query = window.matchMedia('(prefers-color-scheme: dark)');
    this.systemPrefersDark.set(query.matches);
    query.addEventListener('change', event => this.systemPrefersDark.set(event.matches));

    effect(() => {
      document.documentElement.setAttribute('data-theme', this.resolved());
    });

    effect(() => {
      localStorage.setItem(STORAGE_KEY, this.preference());
    });
  }

  setPreference(preference: ThemePreference): void {
    this.preference.set(preference);
  }

  /** Flips to the opposite of what is currently shown, leaving 'system' behind. */
  toggle(): void {
    this.preference.set(this.resolved() === 'dark' ? 'light' : 'dark');
  }

  private readStoredPreference(): ThemePreference {
    const stored = localStorage.getItem(STORAGE_KEY);

    return stored === 'light' || stored === 'dark' || stored === 'system'
      ? stored
      : 'system';
  }
}
