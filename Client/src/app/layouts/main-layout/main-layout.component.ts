import { ChangeDetectionStrategy, Component, effect, inject, signal } from '@angular/core';
import {
  NavigationCancel,
  NavigationEnd,
  NavigationError,
  NavigationStart,
  Router,
  RouterOutlet
} from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { filter } from 'rxjs';

import { LoadingService } from '../../core/services/loading.service';
import { NotificationFeedService } from '../../core/services/notification-feed.service';
import { ProfileService } from '../../core/services/profile.service';
import { ThemeService } from '../../core/services/theme.service';
import { HeaderComponent } from './header/header.component';
import { SidebarComponent } from './sidebar/sidebar.component';

const COLLAPSED_KEY = 'dms.sidebar.collapsed';

/**
 * The application shell: fixed header, persistent sidebar, scrolling content.
 *
 * Below 1024px the sidebar becomes an overlay drawer rather than shrinking the
 * content well — a depot application is desktop-first, but a supervisor opening
 * it on a tablet should still get the full navigation.
 */
@Component({
  selector: 'app-main-layout',
  standalone: true,
  imports: [RouterOutlet, HeaderComponent, SidebarComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './main-layout.component.html',
  styleUrl: './main-layout.component.scss'
})
export class MainLayoutComponent {
  private readonly router = inject(Router);
  private readonly profiles = inject(ProfileService);
  private readonly notificationFeed = inject(NotificationFeedService);
  private readonly theme = inject(ThemeService);

  readonly loading = inject(LoadingService);

  readonly collapsed = signal(localStorage.getItem(COLLAPSED_KEY) === 'true');
  readonly mobileNavOpen = signal(false);

  constructor() {
    effect(() => {
      localStorage.setItem(COLLAPSED_KEY, String(this.collapsed()));
    });

    // The shell is the right place for this: it exists exactly while somebody is
    // signed in, so the photo and the saved theme are fetched once per session
    // rather than once per screen that happens to show an avatar.
    this.profiles.get().subscribe({
      next: profile => {
        if (profile.hasPhoto) {
          this.profiles.loadPhoto(profile.id, profile.photoVersion);
        }
      },
      // The shell must render regardless. A missing avatar falls back to initials,
      // which is what an unauthenticated-looking failure would show anyway.
      error: () => undefined
    });

    // Primed once so the badge is right on the first screen, rather than only
    // after somebody thinks to open the bell.
    this.notificationFeed.refresh();

    // localStorage has already applied a theme before the first paint; this
    // corrects it to the user's stored preference, which is the one that follows
    // them between machines.
    this.profiles.getPreferences().subscribe({
      next: preferences => this.theme.setPreference(preferences.theme),
      error: () => undefined
    });

    // A route change now feeds the same indicator as an HTTP call, so a slow
    // chunk and a slow query look the same to the user instead of one of them
    // producing a silently half-drawn page.
    this.router.events
      .pipe(
        filter(
          event =>
            event instanceof NavigationStart ||
            event instanceof NavigationEnd ||
            event instanceof NavigationCancel ||
            event instanceof NavigationError
        ),
        takeUntilDestroyed()
      )
      .subscribe(event => {
        this.loading.setNavigating(event instanceof NavigationStart);

        // Close the drawer on navigation — leaving it open over the screen the
        // user just asked for is the classic mobile-nav annoyance.
        if (event instanceof NavigationEnd) {
          this.mobileNavOpen.set(false);
        }
      });
  }

  toggleCollapsed(): void {
    this.collapsed.update(value => !value);
  }

  openMobileNav(): void {
    this.mobileNavOpen.set(true);
  }

  closeMobileNav(): void {
    this.mobileNavOpen.set(false);
  }
}
