import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';

/**
 * Placeholder rows sized to match the real table.
 *
 * The row height is the same 44px the design system gives a data row, so the
 * content does not jump when the response arrives — a spinner of arbitrary
 * height causes exactly that reflow.
 */
@Component({
  selector: 'app-table-skeleton',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="skeleton-table" aria-hidden="true">
      @for (row of rowRange(); track row) {
        <div class="skeleton-table__row">
          @for (col of colRange(); track col) {
            <div class="dms-skeleton skeleton-table__cell"></div>
          }
        </div>
      }
    </div>
    <span class="dms-visually-hidden">Loading</span>
  `,
  styles: [`
    :host { display: block; }

    .skeleton-table__row {
      display: flex;
      align-items: center;
      gap: var(--dms-space-4);
      height: 44px;
      padding: 0 var(--dms-space-4);
      border-bottom: 1px solid var(--dms-divider);
    }

    .skeleton-table__cell {
      height: 10px;
      flex: 1;
    }

    /* Staggered widths read as text rather than as a block of bars. */
    .skeleton-table__cell:nth-child(3n + 1) { flex: 0 0 22%; }
    .skeleton-table__cell:nth-child(3n + 2) { flex: 0 0 34%; }
  `]
})
export class TableSkeletonComponent {
  readonly rows = input(6);
  readonly columns = input(4);

  protected readonly rowRange = computed(() =>
    Array.from({ length: this.rows() }, (_, i) => i)
  );

  protected readonly colRange = computed(() =>
    Array.from({ length: this.columns() }, (_, i) => i)
  );
}
