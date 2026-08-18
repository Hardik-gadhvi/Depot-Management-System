import { ChangeDetectionStrategy, Component, HostListener, inject, output } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatDialog, MatDialogModule } from '@angular/material/dialog';
import { MatMenuModule } from '@angular/material/menu';
import { MatTooltipModule } from '@angular/material/tooltip';

import { AuthStateService } from '../../../core/auth/auth-state.service';
import { AuthService } from '../../../core/services/auth.service';
import { NotificationKind, routeForNotification, iconForNotification } from '../../../core/models/notifications';
import { NotificationFeedService } from '../../../core/services/notification-feed.service';
import { ProfileService } from '../../../core/services/profile.service';
import { SearchPaletteComponent } from '../../../shared/components/search-palette/search-palette.component';
import { ThemeService } from '../../../core/services/theme.service';

@Component({
  selector: 'app-header',
  standalone: true,
  imports: [RouterLink, MatButtonModule, MatDialogModule, MatIconModule, MatMenuModule, MatTooltipModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './header.component.html',
  styleUrl: './header.component.scss'
})
export class HeaderComponent {
  private readonly router = inject(Router);
  private readonly authService = inject(AuthService);
  private readonly dialog = inject(MatDialog);

  readonly authState = inject(AuthStateService);
  readonly theme = inject(ThemeService);

  /**
   * Owned by ProfileService rather than fetched here: the profile screen replaces
   * the photo, and both places must show the same one without either having to
   * tell the other.
   */
  readonly photoUrl = inject(ProfileService).photoUrl;

  private readonly notificationFeed = inject(NotificationFeedService);

  readonly notifications = this.notificationFeed.feed;
  readonly notificationIcon = iconForNotification;

  /**
   * Refreshed when the menu opens rather than on a timer. Nothing in the list
   * changes without somebody acting, so polling five COUNT queries forever to
   * catch a change the user made themselves is a poor trade.
   */
  onNotificationsOpened(): void {
    this.notificationFeed.refresh();
  }

  openNotification(kind: NotificationKind): void {
    const { route, queryParams } = routeForNotification(kind);

    this.router.navigate(route, { queryParams });
  }

  readonly openMobileNav = output<void>();

  private paletteOpen = false;

  /**
   * Ctrl+K — or Cmd+K, since a Mac keyboard reports the command key as meta and
   * a shortcut that only works on one platform is a shortcut people stop using.
   *
   * Bound on the document rather than on the input: the point of the shortcut is
   * to reach search from anywhere, which means from a screen where the input does
   * not have focus.
   */
  @HostListener('document:keydown', ['$event'])
  onKeydown(event: KeyboardEvent): void {
    if (event.key !== 'k' || !(event.ctrlKey || event.metaKey)) {
      return;
    }

    // The browser's own Ctrl+K focuses its address bar in some browsers, so the
    // default has to go for the shortcut to be ours at all.
    event.preventDefault();
    this.openSearch();
  }

  openSearch(): void {
    // Guarded rather than relying on the dialog to stack: pressing the shortcut
    // twice should be a no-op, not two palettes with the focus trap fighting.
    if (this.paletteOpen) {
      return;
    }

    this.paletteOpen = true;

    this.dialog
      .open(SearchPaletteComponent, {
        width: '620px',
        maxWidth: '92vw',
        // Top-aligned: a palette anchored to the middle of a tall screen jumps
        // as results arrive and change its height.
        position: { top: '10vh' },
        panelClass: 'dms-palette-dialog',
        autoFocus: 'first-tabbable'
      })
      .afterClosed()
      .subscribe(() => (this.paletteOpen = false));
  }

  logout(): void {
    // Revokes the refresh token server-side and clears the cookie. The local
    // session is cleared either way, so a failed call still signs the user out.
    this.authService.logout().subscribe({
      next: () => this.router.navigate(['/auth/login']),
      error: () => this.router.navigate(['/auth/login'])
    });
  }
}
