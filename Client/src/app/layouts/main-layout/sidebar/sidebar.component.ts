import { ChangeDetectionStrategy, Component, computed, inject, input, output } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';

import { AuthStateService } from '../../../core/auth/auth-state.service';
import { NAVIGATION, NavSection } from '../../../core/navigation/navigation';
import { AppLogoComponent } from '../../../shared/components/app-logo/app-logo.component';

@Component({
  selector: 'app-sidebar',
  standalone: true,
  imports: [
    RouterLink,
    RouterLinkActive,
    MatIconModule,
    MatTooltipModule,
    AppLogoComponent
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './sidebar.component.html',
  styleUrl: './sidebar.component.scss'
})
export class SidebarComponent {
  private readonly authState = inject(AuthStateService);

  readonly collapsed = input(false);
  readonly toggleCollapsed = output<void>();

  /**
   * Sections are filtered by role, then any section left with no visible items
   * is dropped — otherwise a non-admin sees an "Administration" heading with
   * nothing under it.
   */
  readonly sections = computed<NavSection[]>(() =>
    NAVIGATION
      .map(section => ({
        label: section.label,
        items: section.items.filter(item =>
          this.authState.hasAnyRole(item.roles ?? [])
        )
      }))
      .filter(section => section.items.length > 0)
  );
}
