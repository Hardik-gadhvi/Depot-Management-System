import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

export type BadgeTone = 'neutral' | 'success' | 'warning' | 'error' | 'info';

/**
 * Status pill. The tone is a semantic role, never a colour — so a status can
 * only ever render in one of the five defined appearances, and changing what
 * "warning" looks like is a single token edit.
 */
@Component({
  selector: 'app-status-badge',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<span class="dms-badge" [class]="cssClass()">{{ label() }}</span>`,
  styles: [':host { display: inline-flex; }']
})
export class StatusBadgeComponent {
  readonly label = input.required<string>();
  readonly tone = input<BadgeTone>('neutral');

  protected readonly cssClass = computed(() => `dms-badge--${this.tone()}`);
}
