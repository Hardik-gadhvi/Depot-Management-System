import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';

/**
 * Shown when a query legitimately returns nothing.
 *
 * Distinct from the error state on purpose: "no results" and "the request
 * failed" are different situations, and collapsing them leaves the user unable
 * to tell whether to change their filters or try again.
 */
@Component({
  selector: 'app-empty-state',
  standalone: true,
  imports: [MatIconModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="dms-empty-state">
      <mat-icon>{{ icon() }}</mat-icon>
      <p class="dms-empty-state__title">{{ title() }}</p>
      @if (message()) {
        <p class="dms-empty-state__message">{{ message() }}</p>
      }
      <ng-content />
    </div>
  `,
  styles: [':host { display: block; }']
})
export class EmptyStateComponent {
  readonly icon = input('inbox');
  readonly title = input.required<string>();
  readonly message = input<string>();
}
