import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  inject,
  signal
} from '@angular/core';

import { AppLogoComponent } from '../app-logo/app-logo.component';

const SESSION_KEY = 'dms.splash.shown';
const HOLD_MS = 1150;
const FADE_MS = 420;

/**
 * Startup animation.
 *
 * Shown once per browser session — a splash on every route change would be an
 * obstacle, not a flourish. Users who prefer reduced motion skip it entirely
 * rather than sitting through a still image.
 */
@Component({
  selector: 'app-splash-screen',
  standalone: true,
  imports: [AppLogoComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (visible()) {
      <div
        class="splash"
        [class.splash--leaving]="leaving()"
        role="status"
        aria-live="polite"
      >
        <app-logo
          class="splash__logo"
          [size]="72"
          [showTagline]="true"
          [animated]="true"
        />
        <span class="dms-visually-hidden">Loading Depot Management System</span>
      </div>
    }
  `,
  styleUrl: './splash-screen.component.scss'
})
export class SplashScreenComponent {
  private readonly destroyRef = inject(DestroyRef);

  readonly visible = signal(false);
  readonly leaving = signal(false);

  constructor() {
    if (this.shouldSkip()) {
      return;
    }

    sessionStorage.setItem(SESSION_KEY, 'true');
    this.visible.set(true);

    const fadeTimer = setTimeout(() => this.leaving.set(true), HOLD_MS);
    const hideTimer = setTimeout(() => this.visible.set(false), HOLD_MS + FADE_MS);

    this.destroyRef.onDestroy(() => {
      clearTimeout(fadeTimer);
      clearTimeout(hideTimer);
    });
  }

  private shouldSkip(): boolean {
    return (
      sessionStorage.getItem(SESSION_KEY) === 'true' ||
      window.matchMedia('(prefers-reduced-motion: reduce)').matches
    );
  }
}
